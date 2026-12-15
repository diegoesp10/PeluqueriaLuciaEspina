using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;

namespace PeluqueriaLucia.Application.Agenda;

public sealed class AgendaService(IRepositorioAgenda datos, IProtectorSecretos secretos, TimeProvider reloj, IDatosSalon? salon = null) : IAgendaService
{
    /// <summary>Servicio de una solicitud sin servicio del catálogo ni texto del cliente.</summary>
    public const string ConsultaGeneral = "Consulta en la peluquería";
    /// <summary>Días por delante en los que la web deja pedir cita (hoy incluido como día 0).</summary>
    public const int DiasReservables = 90;
    /// <summary>Antelación mínima de una cita pedida en la web.</summary>
    private const int MargenWebMinutos = 30;
    /// <summary>Tiempo que la web guarda el hueco mientras el cliente confirma su cita; después se libera.</summary>
    public const int MinutosParaConfirmar = 10;
    /// <summary>Tiempo que guarda el hueco una solicitud que revisa el salón (consultas y horas pasado el cierre).</summary>
    private const int HorasParaRevisar = 24;
    private MensajeCita Aviso(ReservaCita r, CanalConfirmacion canal, string texto) => AvisosCita.Crear(r, canal, texto, Utc);

    /// <summary>
    /// Preferencia de aviso de la ficha del cliente de la cita: la vinculada o, en las solicitudes de la web aún sin vincular,
    /// la que se reconoce sin dudas (ver <see cref="ClientesAgendaService.FichaDeAsync"/>). null si no hay ficha o no tiene preferencia.
    /// </summary>
    private async Task<CanalConfirmacion?> CanalPreferidoAsync(ReservaCita r, CancellationToken ct) =>
        r.ClienteId is { } id
            ? (await datos.BuscarAsync<PeluqueriaLucia.Domain.Clientes.Cliente>(x => x.Id == id, ct))?.CanalPreferido
            // Las reservas antiguas pueden tener contactos sin normalizar: entonces no se reconoce ninguna ficha
            : r.Origen == OrigenCita.Web && NormalizarTelefono(r.Telefono) == r.Telefono
                ? (await ClientesAgendaService.FichaDeAsync(datos, r.Telefono, r.Correo, r.Apellido, ct)).Ficha?.CanalPreferido : null;
    internal static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
    private DateTime Utc => reloj.GetUtcNow().UtcDateTime;
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Zona).DateTime;
    public DateOnly Hoy => DateOnly.FromDateTime(Ahora);
    /// <summary>Lo que el cliente puede escribir cuando su servicio no está en la lista (otro servicio o una consulta).</summary>
    public const int LongitudServicioOtro = 80;
    public async Task<IReadOnlyList<ServicioAgenda>> ServiciosAsync(CancellationToken ct) =>
        (await datos.ListarAsync<Servicio>(x => x.Activo && x.Publicado, ct)).OrderBy(x => x.Nombre)
            .Select(x => new ServicioAgenda(x.Id, x.Nombre, x.DuracionMinutos, x.NombreEn, x.Sexo)).ToList();

    /// <summary>
    /// Citas vivas que impiden dar otra entre <paramref name="inicio"/> y <paramref name="fin"/>. Dualidad de servicio: una
    /// cita dual (la que se da o una ya dada) puede coincidir con las demás, salvo con el tiempo bloqueado, que ocupa siempre.
    /// Con <paramref name="todas"/> (al bloquear tiempo o cerrar un día) cuentan todas, también las duales.
    /// </summary>
    private async Task<List<ReservaCita>> OcupadasAsync(DateTime inicio, DateTime fin, CancellationToken ct, bool dual = false, bool todas = false)
    {
        var vivas = await datos.ListarAsync<ReservaCita>(x => x.Inicio < fin && x.Fin > inicio &&
            (x.Estado == EstadoCita.Confirmada || ((x.Estado == EstadoCita.Pendiente || x.Estado == EstadoCita.PendienteAceptacion) && x.CaducaUtc > Utc)), ct);
        return todas ? vivas : vivas.Where(x => x.Origen == OrigenCita.Bloqueo || (!dual && !x.Dualidad)).ToList();
    }

    /// <summary>Duración de una cita de la web (la del servicio o la de una consulta, 30 min) y si el servicio tiene dualidad. 0 si el servicio no se ofrece.</summary>
    private async Task<(int Minutos, bool Dual)> DuracionWebAsync(int? servicioId, CancellationToken ct)
    {
        if (servicioId is null) return (30, false);
        var servicio = await datos.BuscarAsync<Servicio>(x => x.Id == servicioId && x.Activo && x.Publicado, ct);
        return (servicio?.DuracionMinutos ?? 0, servicio?.Dualidad == true);
    }

    private bool Reservable(DateOnly dia, int minutos) => dia >= Hoy && dia <= Hoy.AddDays(DiasReservables) && minutos is >= 5 and <= 600;

    public async Task<DisponibilidadAgenda> DisponibilidadAsync(DateOnly dia, int? servicioId, CancellationToken ct)
    {
        var (minutos, dual) = await DuracionWebAsync(servicioId, ct);
        if (!Reservable(dia, minutos)) return new(dia, minutos, []);
        // La web deja media hora de margen para que el salón pueda preparar la cita
        return await HuecosAsync(dia, minutos, Ahora.AddMinutes(MargenWebMinutos), ct, dual);
    }

    public async Task<IReadOnlySet<DateOnly>> DiasConHuecoAsync(int? servicioId, CancellationToken ct)
    {
        var (minutos, dual) = await DuracionWebAsync(servicioId, ct);
        var desde = Hoy; var hasta = Hoy.AddDays(DiasReservables);
        var dias = new HashSet<DateOnly>();
        if (!Reservable(desde, minutos)) return dias;
        // Tres consultas para toda la ventana; los huecos de cada día se calculan en memoria con la misma regla que DisponibilidadAsync
        var cerrados = (await datos.ListarAsync<CierreAgenda>(x => x.Dia >= desde && x.Dia <= hasta, ct)).Select(x => x.Dia).ToHashSet();
        var tramos = await datos.ListarAsync<TramoAgenda>(x => true, ct);
        var ocupadas = await OcupadasAsync(desde.ToDateTime(TimeOnly.MinValue), hasta.AddDays(1).ToDateTime(TimeOnly.MinValue), ct, dual);
        var margen = Ahora.AddMinutes(MargenWebMinutos);
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            if (cerrados.Contains(dia)) continue;
            var inicio = dia.ToDateTime(TimeOnly.MinValue); var fin = inicio.AddDays(1);
            var delDia = ocupadas.Where(x => x.Inicio < fin && x.Fin > inicio).ToList();
            if (Huecos(dia, minutos, margen, tramos.Where(t => t.Dia == dia.DayOfWeek), delDia).Horas.Count > 0) dias.Add(dia);
        }
        return dias;
    }

    public async Task<DisponibilidadAgenda> HuecosPanelAsync(DateOnly dia, int minutos, CancellationToken ct, int? servicioId = null)
    {
        if (dia < Hoy || dia > Hoy.AddDays(365) || minutos is < 5 or > 600) return new(dia, minutos, []);
        var dual = servicioId is not null && (await datos.BuscarAsync<Servicio>(x => x.Id == servicioId && x.Activo, ct))?.Dualidad == true;
        return await HuecosAsync(dia, minutos, Ahora, ct, dual);
    }

    /// <summary>
    /// Horas de inicio dentro del horario de apertura (cada tramo con su intervalo) en las que cabe la duración sin solaparse
    /// con otra cita (ver <see cref="OcupadasAsync"/>); Ocupadas son las que se pisan con alguna. Un servicio más largo que el
    /// tramo entero (no cabe ni empezando a su hora de apertura) puede empezar a cualquier hora del tramo y alargarse pasado
    /// el cierre, sin pisar otra cita ni pasar del día: son las horas Alargadas, que el salón acepta o no al revisar la cita.
    /// </summary>
    private async Task<DisponibilidadAgenda> HuecosAsync(DateOnly dia, int minutos, DateTime desde, CancellationToken ct, bool dual = false)
    {
        if (await datos.ExisteAsync<CierreAgenda>(x => x.Dia == dia, ct)) return new(dia, minutos, []);
        var tramos = await datos.ListarAsync<TramoAgenda>(x => x.Dia == dia.DayOfWeek, ct);
        var inicio = dia.ToDateTime(TimeOnly.MinValue);
        return Huecos(dia, minutos, desde, tramos, await OcupadasAsync(inicio, inicio.AddDays(1), ct, dual));
    }

    /// <summary>El cálculo de <see cref="HuecosAsync"/> con los tramos de ese día de la semana y las citas que lo ocupan ya leídos.</summary>
    private static DisponibilidadAgenda Huecos(DateOnly dia, int minutos, DateTime desde, IEnumerable<TramoAgenda> tramos, IReadOnlyCollection<ReservaCita> ocupadas)
    {
        var horas = new HashSet<TimeOnly>();
        var bloqueadas = new HashSet<TimeOnly>();
        var alargadas = new Dictionary<TimeOnly, TimeOnly>();
        var dentro = new HashSet<TimeOnly>();
        foreach (var tramo in tramos)
        {
            var apertura = dia.ToDateTime(tramo.Desde); var cierre = dia.ToDateTime(tramo.Hasta);
            var alarga = apertura.AddMinutes(minutos) > cierre;
            for (var t = apertura; alarga ? t < cierre : t.AddMinutes(minutos) <= cierre; t = t.AddMinutes(tramo.IntervaloMinutos))
            {
                var fin = t.AddMinutes(minutos);
                if (t < desde || DateOnly.FromDateTime(fin) != dia || Zona.IsInvalidTime(t) || Zona.IsAmbiguousTime(t) ||
                    Zona.IsInvalidTime(fin) || Zona.IsAmbiguousTime(fin)) continue;
                var hora = TimeOnly.FromDateTime(t);
                if (ocupadas.Any(x => x.Inicio < fin && x.Fin > t)) { bloqueadas.Add(hora); continue; }
                horas.Add(hora);
                if (alarga) alargadas.TryAdd(hora, tramo.Hasta);
                else dentro.Add(hora);
            }
        }
        return new(dia, minutos, horas.Order().ToList(), bloqueadas.Except(horas).Order().ToList(),
            alargadas.Where(a => !dentro.Contains(a.Key)).OrderBy(a => a.Key).Select(a => new HoraAlargada(a.Key, a.Value)).ToList());
    }

    /// <summary>
    /// La hora de cierre que pasa una cita: la del tramo del horario en el que empieza. Null si acaba dentro del horario o si no
    /// empieza en ningún tramo (horas extra que da el salón, tiempo bloqueado).
    /// </summary>
    public static TimeOnly? CierreSuperado(IEnumerable<TramoAgenda> tramos, DateTime inicio, DateTime fin)
    {
        var hora = TimeOnly.FromDateTime(inicio);
        var tramo = tramos.Where(t => t.Dia == inicio.DayOfWeek && t.Desde <= hora && t.Hasta > hora).OrderByDescending(t => t.Hasta).FirstOrDefault();
        return tramo is not null && fin > DateOnly.FromDateTime(inicio).ToDateTime(tramo.Hasta) ? tramo.Hasta : null;
    }

    public static string? NormalizarTelefono(string? valor)
    {
        if (valor is null || valor.Length > 30 || valor.Any(c => !char.IsAsciiDigit(c) && c is not ('+' or ' ' or '-' or '(' or ')'))) return null;
        var numero = Regex.Replace(valor, "[ ()-]", "");
        if (numero.StartsWith("0034")) numero = "+34" + numero[4..];
        if (Regex.IsMatch(numero, "^[67][0-9]{8}$")) numero = "+34" + numero;
        return Regex.IsMatch(numero, @"^\+34[67][0-9]{8}$") ? numero : null;
    }
    public static string? NormalizarCorreo(string? valor)
    {
        var correo = valor?.Trim();
        return correo is { Length: > 3 and <= 254 } && !correo.Any(char.IsWhiteSpace) &&
            MailAddress.TryCreate(correo, out var m) && m.Address == correo && correo.Contains('@') &&
            correo[(correo.LastIndexOf('@') + 1)..].Contains('.') ? correo : null;
    }

    /// <summary>
    /// Guarda la cita pedida en la web. Con un servicio del catálogo dentro del horario, el cliente la confirma en el
    /// momento en la propia web: queda pendiente de aceptación, con el hueco guardado <see cref="MinutosParaConfirmar"/>
    /// minutos, y devuelve el token de su página de confirmación. Las consultas y las horas que pasan del cierre las revisa
    /// antes el salón (solicitud pendiente durante 24 horas, sin token). El correo es opcional: sin él, los avisos van por WhatsApp.
    /// </summary>
    public Task<Resultado<SolicitudRegistrada>> SolicitarAsync(SolicitarCita d, CancellationToken ct) => datos.ExclusivoAsync<Resultado<SolicitudRegistrada>>(async () =>
    {
        var telefono = NormalizarTelefono(d.Telefono); var correo = NormalizarCorreo(d.Correo);
        if (telefono is null) return new Error("Introduce un móvil español válido: nueve cifras, empezando por 6 o 7.", "Telefono");
        if (correo is null && !string.IsNullOrWhiteSpace(d.Correo)) return new Error("Revisa el correo electrónico o déjalo en blanco.", "Correo");
        if (d.SolicitudId == Guid.Empty || string.IsNullOrWhiteSpace(d.Nombre) || d.Nombre.Length > 100) return new Error("Revisa los datos de la solicitud.");
        if (string.IsNullOrWhiteSpace(d.Apellido) || d.Apellido.Length > 100 || d.Sexo is null || !Enum.IsDefined(d.Sexo.Value)) return new Error("Revisa los apellidos y el sexo.");
        correo ??= "";
        var previa = await datos.BuscarAsync<ReservaCita>(x => x.SolicitudId == d.SolicitudId, ct);
        if (previa is not null)
        {
            // El mismo formulario enviado dos veces (doble clic, recarga): la misma cita, con un enlace nuevo si aún se puede confirmar.
            // Si ha cambiado algo (se volvió atrás y se cambió la hora o los datos), que recargue y pida otra
            if (previa.Telefono != telefono || previa.Correo != correo || previa.Inicio != d.Dia.ToDateTime(d.Hora))
                return new Error("La solicitud no es válida. Recarga el formulario.");
            return Resultado.Ok(new SolicitudRegistrada(previa.Id,
                previa.Estado == EstadoCita.PendienteAceptacion && previa.CaducaUtc > Utc && previa.AdministradorId is null ? NuevoToken(previa) : null));
        }
        var ip = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(d.Ip)));
        if (await datos.ContarAsync<ReservaCita>(x => x.IpHash == ip && x.CreadaUtc > Utc.AddHours(-1), ct) >= 5 ||
            await datos.ContarAsync<ReservaCita>(x => x.Telefono == telefono && x.Fin > Ahora && (x.Estado == EstadoCita.Confirmada ||
                ((x.Estado == EstadoCita.Pendiente || x.Estado == EstadoCita.PendienteAceptacion) && x.CaducaUtc > Utc)), ct) >= 2)
            return new Error("Ya hay varias solicitudes desde tus datos. Contacta con el salón para revisarlas.");
        var disponibles = await DisponibilidadAsync(d.Dia, d.ServicioId, ct);
        if (!disponibles.Horas.Contains(d.Hora)) return new Error("Ese horario acaba de ocuparse o no está disponible. Elige otro.", "Hora");
        var servicio = d.ServicioId is null ? null : await datos.BuscarAsync<Servicio>(x => x.Id == d.ServicioId, ct);
        var otro = d.ServicioId is null ? TextoDeUnaLinea(d.ServicioOtro) : null;
        if (otro?.Length > LongitudServicioOtro) return new Error($"Escribe el servicio o la consulta en {LongitudServicioOtro} caracteres como máximo.", "ServicioOtro");
        // Si quien pide la cita es una ficha con canal preferido, los avisos irán por ese canal; si no, por correo si lo ha dejado
        var preferido = (await ClientesAgendaService.FichaDeAsync(datos, telefono, correo, d.Apellido, ct)).Ficha?.CanalPreferido;
        var cita = new ReservaCita { Id = Guid.NewGuid(), SolicitudId = d.SolicitudId, Inicio = d.Dia.ToDateTime(d.Hora),
            Fin = d.Dia.ToDateTime(d.Hora).AddMinutes(disponibles.Minutos), Telefono = telefono, Correo = correo,
            Canal = preferido ?? (correo.Length > 0 ? CanalConfirmacion.Correo : CanalConfirmacion.WhatsApp),
            Nombre = d.Nombre?.Trim() ?? "", Apellido = d.Apellido?.Trim() ?? "", Sexo = d.Sexo, ServicioId = d.ServicioId, ServicioNombre = servicio?.Nombre ?? (otro is { Length: > 0 } ? "Consulta: " + otro : ConsultaGeneral),
            Dualidad = servicio?.Dualidad == true,
            Estado = EstadoCita.Pendiente, CreadaUtc = Utc, ActualizadaUtc = Utc, CaducaUtc = Utc.AddHours(HorasParaRevisar), IpHash = ip };
        datos.Agregar(cita);
        // Una consulta (sin servicio del catálogo) o una hora que acaba pasado el cierre las revisa antes el salón
        if (servicio is null || disponibles.Cierre(d.Hora) is not null) return Resultado.Ok(new SolicitudRegistrada(cita.Id, null));
        cita.Estado = EstadoCita.PendienteAceptacion;
        cita.CaducaUtc = Utc.AddMinutes(MinutosParaConfirmar);
        return Resultado.Ok(new SolicitudRegistrada(cita.Id, NuevoToken(cita)));
    }, ct);

    public Task<Resultado> DescartarSinConfirmarAsync(string token, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var fallo = new Error("Esta cita ya no se puede cambiar desde aquí. Pide otra o contacta con el equipo.");
        if (!ComunicacionesCitas.TokenValido(token)) return fallo;
        var hash = ComunicacionesCitas.Hash(token);
        var r = await datos.BuscarAsync<ReservaCita>(x => x.ConfirmacionHash == hash && x.Estado == EstadoCita.PendienteAceptacion &&
            x.Origen == OrigenCita.Web && x.AdministradorId == null, ct);
        if (r is null || await datos.ExisteAsync<MensajeCita>(x => x.ReservaId == r.Id, ct)) return fallo;
        // Se cancela, no se borra: sigue contando en el límite de solicitudes por IP
        r.Estado = EstadoCita.Cancelada; r.ConfirmacionHash = null; r.CaducaUtc = Utc; r.ActualizadaUtc = Utc;
        r.NotaInterna = "Retirada por el cliente en la web antes de confirmarla, para cambiar sus datos.";
        return Resultado.Ok();
    }, ct);

    /// <summary>Token de la página de confirmación: la cita guarda solo su hash; uno nuevo invalida el anterior.</summary>
    private static string NuevoToken(ReservaCita cita)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cita.ConfirmacionHash = ComunicacionesCitas.Hash(token);
        return token;
    }

    public async Task<Resultado> GestionarAsync(GestionarCita d, CancellationToken ct)
    {
        // Quién firma los avisos (nombre y teléfonos): se lee una vez, fuera del bloqueo de la agenda
        var s = salon is null ? null : await salon.ObtenerAsync(ct);
        return await datos.ExclusivoAsync<Resultado>(async () =>
    {
        var r = await datos.BuscarAsync<ReservaCita>(x => x.Id == d.Id, ct);
        if (r is null) return new Error("La reserva no existe.");
        if (Convert.ToBase64String(r.Version) != d.Version) return new Error("La reserva ha cambiado en otra pestaña. Actualiza la agenda.");
        // Completar es cobrar: la cita queda completada cuando se cobra su visita (VisitasService), nunca sin cobrarla
        if (d.Estado == EstadoCita.Completada) return new Error("Una cita se completa al cobrarla: pulsa «Completar y cobrar» y cobra su visita.");
        if (d.Nota?.Length > 500 || !Enum.IsDefined(d.Estado) || d.Estado is EstadoCita.Pendiente or EstadoCita.PendienteAceptacion or EstadoCita.NoPresentada) return new Error("Revisa los datos de la gestión.");
        if (r.Estado is EstadoCita.Rechazada or EstadoCita.Cancelada or EstadoCita.Completada or EstadoCita.NoPresentada) return new Error("Esta reserva ya está cerrada.");
        if (await datos.ExisteAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Estado == EstadoNotificacion.Enviando, ct)) return new Error("Se está enviando el aviso. Espera unos segundos antes de cambiar la cita.");
        // La visita abierta para cobrarla no se borra sola: si la cita no se hace, se elimina la visita a propósito
        if (d.Estado is EstadoCita.Cancelada or EstadoCita.Rechazada && await datos.ExisteAsync<PeluqueriaLucia.Domain.Visitas.Visita>(x => x.ReservaId == r.Id, ct))
            return new Error("Esta cita ya tiene su visita abierta para cobrarla. Si no se va a hacer, elimina antes la visita.");
        var fin = r.Fin;
        var web = r.Origen == OrigenCita.Web;
        if (d.Estado == EstadoCita.Confirmada)
        {
            if (web)
            {
                if (!d.TelefonoValidado) return new Error("Confirma que has contactado con el teléfono y validado la solicitud.");
                if (!d.ConfirmarDirecto && NormalizarCorreo(r.Correo) is null && AvisosCita.TelefonoWhatsApp(r.Telefono) is null)
                    return new Error("Esta reserva antigua no tiene correo ni móvil para enviarle la propuesta. Confírmala directamente si ya la has acordado por teléfono.");
                if (r.Inicio <= Ahora || (r.Estado != EstadoCita.Confirmada && r.CaducaUtc <= Utc)) return new Error("La solicitud ha caducado. Acuerda otra hora con el cliente.");
            }
            if (d.Minutos is < 5 or > 600) return new Error("La duración debe ser de 5 a 600 minutos.");
            fin = r.Inicio.AddMinutes(d.Minutos); var dia = DateOnly.FromDateTime(r.Inicio);
            if (Zona.IsInvalidTime(r.Inicio) || Zona.IsAmbiguousTime(r.Inicio) || Zona.IsInvalidTime(fin) || Zona.IsAmbiguousTime(fin)) return new Error("El intervalo coincide con un cambio de hora. Acuerda otro horario.");
            // Las citas que da el salón pueden salirse del horario público (horas extra), pero nunca del día. Las de la web
            // empiezan dentro del horario; si acaban pasado el cierre (un servicio más largo que el tramo, o la duración que
            // fija el salón), confirmarlas es aceptar alargar ese día.
            if (DateOnly.FromDateTime(fin) != dia || (web && (await datos.ExisteAsync<CierreAgenda>(x => x.Dia == dia, ct) ||
                !await datos.ExisteAsync<TramoAgenda>(x => x.Dia == dia.DayOfWeek && x.Desde <= TimeOnly.FromDateTime(r.Inicio) && x.Hasta > TimeOnly.FromDateTime(r.Inicio), ct)))) return new Error("La cita queda fuera del horario de apertura o termina otro día.");
            if ((await OcupadasAsync(r.Inicio, fin, ct, r.Dualidad, r.Origen == OrigenCita.Bloqueo)).Any(x => x.Id != r.Id)) return new Error("La duración se solapa con otra reserva. Ajusta el tiempo o rechaza la solicitud.");
        }
        else if (d.Estado == EstadoCita.Rechazada && r.Estado != EstadoCita.Pendiente) return new Error("Una cita propuesta o confirmada se cancela, no se rechaza.");

        if (!web)
        {
            // Citas del salón y bloqueos: sin propuestas ni avisos automáticos; se hablan directamente con el cliente.
            if (d.Estado == EstadoCita.Rechazada) return new Error("Una cita del salón se cancela, no se rechaza.");
            // Si al darla se avisó al cliente, también se le avisa de la cancelación (por su canal preferido, si lo tiene)
            if (d.Estado == EstadoCita.Cancelada && r.Estado != EstadoCita.Cancelada && r.Origen == OrigenCita.Panel)
            {
                var avisos = await datos.ListarAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Estado != EstadoNotificacion.Obsoleto, ct);
                if (avisos.Count > 0)
                {
                    // El de confirmación que aún no ha salido ya no tiene sentido
                    avisos.Where(a => a.Estado == EstadoNotificacion.Pendiente).ToList().ForEach(a => a.Estado = EstadoNotificacion.Obsoleto);
                    var canal = await CanalPreferidoAsync(r, ct) ?? avisos[^1].Canal;
                    if (canal == CanalConfirmacion.Correo ? NormalizarCorreo(r.Correo) is not null : AvisosCita.TelefonoWhatsApp(r.Telefono) is not null)
                        datos.Agregar(Aviso(r, canal, $"Tu cita {AvisosCita.Cuando(r.Inicio)} en {AvisosCita.NombreSalon(s)} se ha cancelado. {AvisosCita.Llamar(s, "Para buscar otro momento,")}"));
                }
            }
            r.Fin = fin; r.Estado = d.Estado; r.NotaInterna = d.Nota?.Trim() ?? ""; r.AdministradorId = d.AdministradorId; r.ActualizadaUtc = Utc;
            return Resultado.Ok();
        }
        var directo = d.Estado == EstadoCita.Confirmada && d.ConfirmarDirecto && r.Estado != EstadoCita.Confirmada;
        var cambio = directo || fin != r.Fin || (d.Estado == EstadoCita.Confirmada ? r.Estado == EstadoCita.Pendiente : r.Estado != d.Estado);
        r.Fin = fin; r.TelefonoValidado = d.TelefonoValidado;
        r.NotaInterna = d.Nota?.Trim() ?? ""; r.AdministradorId = d.AdministradorId; r.ActualizadaUtc = Utc;
        if (cambio)
        {
            foreach (var anterior in await datos.ListarAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Estado != EstadoNotificacion.Obsoleto, ct)) anterior.Estado = EstadoNotificacion.Obsoleto;
            r.ConfirmacionHash = null;
            // Los avisos van por el canal preferido de la ficha del cliente, si lo tiene; si no, por el de la solicitud (correo si
            // lo dejó). Sin correo válido, por WhatsApp.
            if (await CanalPreferidoAsync(r, ct) is { } preferido) r.Canal = preferido;
            if (r.Canal == CanalConfirmacion.Correo && NormalizarCorreo(r.Correo) is null) r.Canal = CanalConfirmacion.WhatsApp;
            if (directo)
            {
                await ClientesAgendaService.VincularAsync(datos, r, Utc, ct);
                r.Estado = EstadoCita.Confirmada;
                if (SePuedeAvisar(r)) datos.Agregar(Aviso(r, r.Canal, AvisosCita.Confirmada(r, s)));
            }
            else if (d.Estado == EstadoCita.Confirmada)
            {
                var token = NuevoToken(r);
                r.AceptadaUtc = null;
                r.Estado = EstadoCita.PendienteAceptacion;
                var inicioUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(r.Inicio, DateTimeKind.Unspecified), Zona);
                r.CaducaUtc = inicioUtc < Utc.AddHours(24) ? inicioUtc : Utc.AddHours(24);
                datos.Agregar(new MensajeCita { Id = Guid.NewGuid(), ReservaId = r.Id, Canal = r.Canal,
                    Destinatario = r.Canal == CanalConfirmacion.Correo ? r.Correo : r.Telefono, CreadoUtc = Utc,
                    Texto = $"{AvisosCita.QuienPropone(s)} te propone una cita {AvisosCita.Cuando(r.Inicio)}, para {r.ServicioNombre}, con una duración de {(int)(r.Fin-r.Inicio).TotalMinutes} minutos. Para confirmarla, acéptala en el enlace antes del {TimeZoneInfo.ConvertTimeFromUtc(r.CaducaUtc, Zona):dd/MM/yyyy} a las {TimeZoneInfo.ConvertTimeFromUtc(r.CaducaUtc, Zona):HH:mm}. {AvisosCita.Llamar(s, "Si prefieres otro momento,")}",
                    TokenProtegido = secretos.Proteger(token, "confirmacion-cita"), Estado = EstadoNotificacion.Pendiente });
            }
            else
            {
                r.Estado = d.Estado;
                if (d.Estado is EstadoCita.Rechazada or EstadoCita.Cancelada && SePuedeAvisar(r))
                    datos.Agregar(Aviso(r, r.Canal, AvisosCita.Cancelada(r, s)));
            }
        }
        return Resultado.Ok();
    }, ct);
    }

    /// <summary>La cita tiene a dónde enviar el aviso por su canal: un correo válido o un móvil para WhatsApp.</summary>
    private static bool SePuedeAvisar(ReservaCita r) =>
        r.Canal == CanalConfirmacion.Correo ? NormalizarCorreo(r.Correo) is not null : AvisosCita.TelefonoWhatsApp(r.Telefono) is not null;

    public async Task<IReadOnlyList<ServicioAgenda>> ServiciosPanelAsync(CancellationToken ct) =>
        (await datos.ListarAsync<Servicio>(x => x.Activo && !x.EsBono, ct)).OrderBy(x => x.Nombre)
            .Select(x => new ServicioAgenda(x.Id, x.Nombre, x.DuracionMinutos, x.NombreEn, x.Sexo, x.Dualidad)).ToList();

    /// <summary>Texto libre del cliente en una sola línea: sin caracteres de control y con los espacios juntos.</summary>
    private static string? TextoDeUnaLinea(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var limpio = string.Join(' ', new string(texto.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return limpio.Length == 0 ? null : limpio;
    }

    public async Task<Resultado<Guid>> CrearCitaAsync(CitaManual d, CancellationToken ct)
    {
        // Quién firma el aviso (nombre y teléfonos): se lee una vez, fuera del bloqueo de la agenda
        var s = salon is null ? null : await salon.ObtenerAsync(ct);
        return await datos.ExclusivoAsync<Resultado<Guid>>(async () =>
    {
        if (d.Dia < Hoy.AddDays(-30) || d.Dia > Hoy.AddDays(365)) return new Error("Elige un día entre el último mes y el próximo año.", "Dia");
        if (d.Nota?.Length > 500) return new Error("La nota admite hasta 500 caracteres.", "Nota");
        var servicio = d.Bloqueo || d.ServicioId is null ? null : await datos.BuscarAsync<Servicio>(x => x.Id == d.ServicioId && x.Activo, ct);
        if (!d.Bloqueo && d.ServicioId is not null && servicio is null) return new Error("El servicio ya no está disponible.", "ServicioId");
        var minutos = d.Minutos ?? (servicio is { DuracionMinutos: > 0 } ? servicio.DuracionMinutos : 30);
        if (minutos is < 5 or > 600) return new Error("La duración debe ser de 5 a 600 minutos.", "Minutos");
        var inicio = d.Dia.ToDateTime(d.Hora); var fin = inicio.AddMinutes(minutos);
        if (DateOnly.FromDateTime(fin) != d.Dia) return new Error("La cita debe terminar el mismo día.", "Minutos");
        if (Zona.IsInvalidTime(inicio) || Zona.IsAmbiguousTime(inicio) || Zona.IsInvalidTime(fin) || Zona.IsAmbiguousTime(fin)) return new Error("El intervalo coincide con un cambio de hora. Elige otra hora.", "Hora");
        if (await datos.ExisteAsync<CierreAgenda>(x => x.Dia == d.Dia, ct)) return new Error("Ese día está cerrado. Reábrelo en Horarios si vas a trabajar.", "Dia");
        // Un servicio con dualidad puede coincidir con otras citas; el tiempo bloqueado choca con todo
        var dual = !d.Bloqueo && servicio?.Dualidad == true;
        var solape = (await OcupadasAsync(inicio, fin, ct, dual, todas: d.Bloqueo)).OrderBy(x => x.Inicio).FirstOrDefault();
        if (solape is not null) return new Error($"Se solapa con «{(solape.Nombre + " " + solape.Apellido).Trim()}» de {solape.Inicio:HH:mm} a {solape.Fin:HH:mm}.", "Hora");
        // Las citas se dan solo en las horas libres del horario de apertura; el tiempo bloqueado puede ir a cualquier hora del día
        if (!d.Bloqueo)
        {
            if (d.Dia < Hoy) return new Error("Las citas se dan de hoy en adelante.", "Dia");
            if (!(await HuecosAsync(d.Dia, minutos, Ahora, ct, dual)).Horas.Contains(d.Hora)) return new Error("Elige una de las horas libres de ese día.", "Hora");
        }

        var cita = new ReservaCita { Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = inicio, Fin = fin, Estado = EstadoCita.Confirmada,
            Origen = d.Bloqueo ? OrigenCita.Bloqueo : OrigenCita.Panel, TelefonoValidado = true, AdministradorId = d.AdministradorId,
            NotaInterna = d.Nota?.Trim() ?? "", CreadaUtc = Utc, ActualizadaUtc = Utc, CaducaUtc = Utc, IpHash = "" };
        if (d.Bloqueo)
        {
            cita.Nombre = string.IsNullOrWhiteSpace(d.Nombre) ? "Tiempo reservado" : d.Nombre.Trim();
            if (cita.Nombre.Length > 100) return new Error("El motivo admite hasta 100 caracteres.", "Nombre");
            cita.ServicioNombre = "Bloqueo";
        }
        else if (d.ClienteId is not null)
        {
            var cliente = await datos.BuscarAsync<PeluqueriaLucia.Domain.Clientes.Cliente>(x => x.Id == d.ClienteId, ct);
            if (cliente is null) return new Error("El cliente no existe.", "ClienteId");
            cita.ClienteId = cliente.Id; cita.Nombre = cliente.Nombre; cita.Apellido = cliente.Apellido; cita.Sexo = cliente.Sexo;
            cita.Telefono = TelefonoDeContacto(cliente.Telefono) ?? ""; cita.Correo = NormalizarCorreo(cliente.Email) ?? "";
        }
        else
        {
            if (string.IsNullOrWhiteSpace(d.Nombre) || d.Nombre.Trim().Length > 100) return new Error("Escribe el nombre del cliente o elige su ficha.", "Nombre");
            var telefono = TelefonoDeContacto(d.Telefono);
            if (!string.IsNullOrWhiteSpace(d.Telefono) && telefono is null) return new Error("Revisa el teléfono.", "Telefono");
            cita.Nombre = d.Nombre.Trim(); cita.Telefono = telefono ?? "";
        }
        if (!d.Bloqueo) cita.ServicioNombre = servicio?.Nombre ?? "Sin servicio indicado";
        cita.ServicioId = servicio?.Id;
        cita.Dualidad = dual;

        // Aviso al cliente: si su ficha tiene canal preferido, siempre por ese; si no, el elegido en el formulario (o ninguno)
        if (!d.Bloqueo)
        {
            var preferido = cita.ClienteId is { } clienteId ? (await datos.BuscarAsync<PeluqueriaLucia.Domain.Clientes.Cliente>(x => x.Id == clienteId, ct))?.CanalPreferido : null;
            if (d.Aviso is { } manual && !Enum.IsDefined(manual)) return new Error("Elige cómo avisar al cliente.", "Aviso");
            if ((preferido ?? d.Aviso) is { } canal)
            {
                if (canal == CanalConfirmacion.Correo && NormalizarCorreo(cita.Correo) is null)
                    return new Error(preferido is null ? "Esta cita no tiene un correo válido: elige WhatsApp o sin aviso." : "Su ficha pide los avisos por correo, pero no tiene un email válido. Corrige la ficha.", "Aviso");
                if (canal == CanalConfirmacion.WhatsApp && AvisosCita.TelefonoWhatsApp(cita.Telefono) is not { } movil)
                    return new Error(preferido is null ? "Para avisar por WhatsApp hace falta un móvil (+34 6… o 7…)." : "Su ficha pide los avisos por WhatsApp, pero no tiene un móvil válido. Corrige la ficha.", "Aviso");
                if (canal == CanalConfirmacion.WhatsApp) cita.Telefono = AvisosCita.TelefonoWhatsApp(cita.Telefono)!;
                cita.Canal = canal;
                datos.Agregar(Aviso(cita, canal, AvisosCita.Confirmada(cita, s)));
            }
        }
        datos.Agregar(cita);
        return Resultado.Ok(cita.Id);
    }, ct);
    }

    /// <summary>Móviles en formato +34; fijos y extranjeros tal cual si son solo cifras (hasta 16).</summary>
    private static string? TelefonoDeContacto(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return null;
        if (NormalizarTelefono(valor) is { } movil) return movil;
        var limpio = Regex.Replace(valor, "[ ()-]", "");
        return Regex.IsMatch(limpio, @"^\+?[0-9]{6,15}$") ? limpio : null;
    }

    public async Task<IReadOnlyList<ReservaCita>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        if (hasta < desde || hasta > desde.AddDays(31)) hasta = desde.AddDays(31);
        var a = desde.ToDateTime(TimeOnly.MinValue); var b = hasta.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return (await datos.CitasConClientesAsync(x => x.Inicio >= a && x.Inicio < b, ct)).OrderBy(x => x.Inicio).Take(500).ToList();
    }
    public Task<Resultado> EliminarCitaAsync(Guid id, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var r = await datos.BuscarAsync<ReservaCita>(x => x.Id == id, ct);
        if (r is null) return new Error("La cita no existe.");
        var caducada = r.Estado is EstadoCita.Pendiente or EstadoCita.PendienteAceptacion && r.CaducaUtc <= Utc;
        if (!(r.Estado is EstadoCita.Cancelada or EstadoCita.Rechazada or EstadoCita.NoPresentada || caducada))
            return new Error("Solo se eliminan citas canceladas, rechazadas, no presentadas o caducadas. Cancela antes esta cita.");
        if (await datos.ExisteAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Estado == EstadoNotificacion.Enviando, ct))
            return new Error("Se está enviando un aviso de esta cita. Espera unos segundos.");
        if (await datos.ExisteAsync<PeluqueriaLucia.Domain.Clientes.FaltaAsistencia>(x => x.ReservaId == r.Id, ct))
            return new Error("Esta cita tiene una falta registrada en la ficha del cliente y se conserva como historial.");
        QuitarCita(datos, r, await datos.ListarAsync<MensajeCita>(x => x.ReservaId == r.Id, ct));
        return Resultado.Ok();
    }, ct);

    /// <summary>
    /// Borra la cita con sus avisos al cliente (todos los de <paramref name="avisos"/>). Sus avisos al salón se van con ella y
    /// la visita con la que se cobró, si la hay, se conserva sin ella.
    /// </summary>
    internal static void QuitarCita(IRepositorioAgenda datos, ReservaCita r, IEnumerable<MensajeCita> avisos)
    {
        foreach (var m in avisos) datos.Quitar(m);
        datos.Quitar(r);
    }
    public Task<IReadOnlyList<MensajeCita>> MensajesAsync(CancellationToken ct) => datos.UltimosMensajesAsync(ct);
    public async Task<AvisoAgenda> AvisosAsync(CancellationToken ct) => new(
        await datos.ContarAsync<ReservaCita>(x => x.Estado == EstadoCita.Pendiente && x.CaducaUtc > Utc && x.Inicio > Ahora, ct),
        await datos.UltimaSolicitudAsync(ct),
        await datos.ContarAsync<MensajeCita>(x => ComunicacionesCitas.EstadosPorEnviar.Contains(x.Estado), ct));
    public async Task<IReadOnlyList<ReservaCita>> PendientesAsync(CancellationToken ct) => (await datos.CitasConClientesAsync(x => (x.Estado == EstadoCita.Pendiente || x.Estado == EstadoCita.PendienteAceptacion) && x.CaducaUtc > Utc && x.Inicio > Ahora, ct)).OrderBy(x => x.Inicio).Take(500).ToList();
    public async Task<IReadOnlyList<TramoAgenda>> HorariosAsync(CancellationToken ct) => (await datos.ListarAsync<TramoAgenda>(x => true, ct)).OrderBy(x => x.Dia).ThenBy(x => x.Desde).ToList();
    public async Task<IReadOnlyList<CierreAgenda>> CierresAsync(CancellationToken ct) => (await datos.ListarAsync<CierreAgenda>(x => x.Dia >= Hoy, ct)).OrderBy(x => x.Dia).ToList();
    public Task<Resultado> GuardarHorarioAsync(int id, DayOfWeek dia, TimeOnly desde, TimeOnly hasta, CancellationToken ct, int intervaloMinutos = 15) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        if (intervaloMinutos is < 1 or > 600) return new Error("El intervalo debe ser de 1 a 600 minutos.");
        if (!Enum.IsDefined(dia) || desde >= hasta || desde.Second != 0 || hasta.Second != 0) return new Error("Revisa el día y las horas.");
        if (await datos.ExisteAsync<TramoAgenda>(x => x.Id != id && x.Dia == dia && x.Desde < hasta && x.Hasta > desde, ct)) return new Error("Este tramo se solapa con otro horario.");
        var tramo = id == 0 ? new TramoAgenda() : await datos.BuscarAsync<TramoAgenda>(x => x.Id == id, ct);
        if (tramo is null) return new Error("El tramo no existe.");
        tramo.IntervaloMinutos = intervaloMinutos; tramo.Dia = dia; tramo.Desde = desde; tramo.Hasta = hasta; if (id == 0) datos.Agregar(tramo);
        return Resultado.Ok();
    }, ct);
    public Task<Resultado> EliminarHorarioAsync(int id, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    { var tramo = await datos.BuscarAsync<TramoAgenda>(x => x.Id == id, ct); if (tramo is not null) datos.Quitar(tramo); return Resultado.Ok(); }, ct);
    public Task<Resultado> CerrarDiaAsync(DateOnly dia, string motivo, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        if (dia < Hoy || dia > Hoy.AddDays(730) || motivo.Length > 100) return new Error("Revisa el día y el motivo.");
        var inicio = dia.ToDateTime(TimeOnly.MinValue);
        if ((await OcupadasAsync(inicio, inicio.AddDays(1), ct, todas: true)).Count > 0) return new Error("Primero cancela o rechaza las reservas de ese día y avisa a sus clientes.");
        if (!await datos.ExisteAsync<CierreAgenda>(x => x.Dia == dia, ct)) datos.Agregar(new CierreAgenda { Dia = dia, Motivo = motivo.Trim() });
        return Resultado.Ok();
    }, ct);
    public Task<Resultado> AbrirDiaAsync(int id, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    { var cierre = await datos.BuscarAsync<CierreAgenda>(x => x.Id == id, ct); if (cierre is not null) datos.Quitar(cierre); return Resultado.Ok(); }, ct);
}
