using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Comunicaciones.Correo;
using Comunicaciones.WhatsApp;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

public sealed class ComunicacionesCitas(IRepositorioAgenda datos, IProtectorSecretos secretos, IEnviadorCorreo correo,
    IWhatsAppManual whatsApp, IUrlPublica urlPublica, TimeProvider reloj, IAjustesComunicaciones ajustes, IDatosSalon? salon = null) : IComunicacionesCitas
{
    public const int LongitudTexto = 2000;

    /// <summary>
    /// Avisos por enviar (la pestaña «Pendientes» de Comunicaciones y el número rojo del menú): sin enviar, rechazados por el
    /// servidor de correo o con el envío sin confirmar. Los enviados, los marcados a mano y los obsoletos ya no cuentan.
    /// </summary>
    public static readonly EstadoNotificacion[] EstadosPorEnviar = [EstadoNotificacion.Pendiente, EstadoNotificacion.Error, EstadoNotificacion.Incierto];
    private DateTime Utc => reloj.GetUtcNow().UtcDateTime;
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;
    public bool CorreoConfigurado => correo.Configurado;
    public bool EnlaceConfigurado => urlPublica.Obtener() is not null;
    public bool EnvioAutomatico => ajustes.EnvioAutomatico;
    private static bool Editable(MensajeCita m) => m.Estado is EstadoNotificacion.Pendiente or EstadoNotificacion.Error;

    /// <summary>
    /// Cita por llegar, pedida o dada a un cliente (no tiempo bloqueado) y no cancelada: su aviso pendiente es su confirmación
    /// o su propuesta, así que, si no se envía, el cliente no sabe que la tiene y la cita se borra.
    /// </summary>
    private bool SeBorraSinAviso(ReservaCita r) => r.Origen != OrigenCita.Bloqueo &&
        r.Estado is EstadoCita.Pendiente or EstadoCita.PendienteAceptacion or EstadoCita.Confirmada && r.Inicio > Ahora;
    internal static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    internal static bool TokenValido(string? token) => token is { Length: 64 } && Regex.IsMatch(token, "^[A-F0-9]{64}$");
    private async Task<ReservaCita?> PropuestaAsync(string token, CancellationToken ct)
    {
        if (!TokenValido(token)) return null;
        var hash = Hash(token);
        return await datos.BuscarAsync<ReservaCita>(x => x.ConfirmacionHash == hash && x.Estado == EstadoCita.PendienteAceptacion && x.CaducaUtc > Utc, ct);
    }
    public async Task<PropuestaCita?> ConsultarPropuestaAsync(string token, CancellationToken ct)
    {
        var r = await PropuestaAsync(token, ct);
        if (r is null) return null;
        var (canal, _) = await AvisoAsync(r, ct);
        // Solo lo que escribió el cliente: el correo de su ficha no se enseña
        var destino = canal == CanalConfirmacion.WhatsApp ? r.Telefono : AgendaService.NormalizarCorreo(r.Correo);
        return new(r.Inicio, r.Fin, r.ServicioNombre, r.CaducaUtc, canal, destino);
    }

    /// <summary>
    /// Canal del aviso de confirmación (ver <see cref="AvisosCita.Canal"/>) con la ficha de la cita, la vinculada o la que se
    /// reconoce sin dudas, y el correo al que iría: el de la cita o, si no trae, el de la ficha.
    /// </summary>
    private async Task<(CanalConfirmacion Canal, string? Correo)> AvisoAsync(ReservaCita r, CancellationToken ct)
    {
        var ficha = r.ClienteId is { } id ? await datos.BuscarAsync<PeluqueriaLucia.Domain.Clientes.Cliente>(x => x.Id == id, ct)
            // Las reservas antiguas pueden tener contactos sin normalizar: entonces no se reconoce ninguna ficha
            : AgendaService.NormalizarTelefono(r.Telefono) == r.Telefono
                ? (await ClientesAgendaService.FichaDeAsync(datos, r.Telefono, r.Correo, r.Apellido, ct)).Ficha : null;
        var correoAviso = AgendaService.NormalizarCorreo(r.Correo) ?? AgendaService.NormalizarCorreo(ficha?.Email);
        return (AvisosCita.Canal(ficha?.CanalPreferido, correoAviso, correo.Configurado), correoAviso);
    }

    public async Task<Resultado> AceptarAsync(string token, CancellationToken ct)
    {
        // Quién firma el aviso de confirmación (nombre y teléfonos): se lee una vez, fuera del bloqueo de la agenda
        var s = salon is null ? null : await salon.ObtenerAsync(ct);
        return await datos.ExclusivoAsync<Resultado>(async () =>
    {
        var r = await PropuestaAsync(token, ct);
        if (r is null) return new Error("El enlace ha caducado, ya se ha utilizado o la propuesta ha cambiado. Contacta con el equipo.");
        var ahora = TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;
        if (r.Inicio <= ahora) return new Error("La hora de esta propuesta ya ha pasado. Contacta con el equipo.");
        // Dualidad de servicio: una cita dual (esta o la otra) puede coincidir, salvo con tiempo bloqueado
        var dual = r.Dualidad;
        if (await datos.ExisteAsync<ReservaCita>(x => x.Id != r.Id && x.Inicio < r.Fin && x.Fin > r.Inicio &&
            (x.Origen == OrigenCita.Bloqueo || (!dual && !x.Dualidad)) &&
            (x.Estado == EstadoCita.Confirmada || ((x.Estado == EstadoCita.Pendiente || x.Estado == EstadoCita.PendienteAceptacion) && x.CaducaUtc > Utc)), ct))
            return new Error("Este horario ya no está disponible. Contacta con el equipo.");
        await ClientesAgendaService.VincularAsync(datos, r, Utc, ct);
        r.Estado = EstadoCita.Confirmada; r.AceptadaUtc = Utc; r.ActualizadaUtc = Utc; r.ConfirmacionHash = null;
        // Una propuesta aceptada no debe volver a enviarse desde una cola que aún no se haya procesado.
        foreach (var m in await datos.ListarAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Estado == EstadoNotificacion.Pendiente, ct)) m.Estado = EstadoNotificacion.Obsoleto;
        // Ya vinculada: si no trajo correo, cuenta el de su ficha. El aviso queda en la cola de Comunicaciones.
        var (canal, correoAviso) = await AvisoAsync(r, ct);
        r.Canal = canal;
        if (canal == CanalConfirmacion.Correo) r.Correo = correoAviso!;
        datos.Agregar(AvisosCita.Crear(r, canal, AvisosCita.Confirmada(r, s), Utc));
        // Y al salón, si tiene activada «Confirmación de citas» en el panel
        await AvisosSalonService.EncolarConfirmacionAsync(datos, r, Utc, ajustes, ct);
        return Resultado.Ok();
    }, ct);
    }

    /// <summary>Enlace de aceptación de una propuesta. Valido=false si la propuesta ya no vale o falta la URL pública.</summary>
    private async Task<(bool Valido, string? Enlace)> EnlaceAsync(MensajeCita m, CancellationToken ct)
    {
        if (m.TokenProtegido is null) return (true, null);
        var token = secretos.Leer(m.TokenProtegido, "confirmacion-cita");
        if (token is null || await PropuestaAsync(token, ct) is null || urlPublica.Obtener() is not { } url) return (false, null);
        return (true, new Uri(url, "citas/confirmar/" + token).AbsoluteUri);
    }
    private async Task<string?> TextoAsync(MensajeCita m, CancellationToken ct)
    {
        var (valido, enlace) = await EnlaceAsync(m, ct);
        return !valido ? null : enlace is null ? m.Texto : m.Texto + "\n\n" + enlace;
    }
    public async Task<IReadOnlyList<ComunicacionCita>> ListarAsync(CancellationToken ct)
    {
        var mensajes = await datos.UltimosMensajesAsync(ct);
        // Las citas de los avisos por enviar: su hora y si cancelar el envío las borra
        var ids = mensajes.Where(Editable).Select(m => m.ReservaId).Distinct().ToList();
        var citas = ids.Count == 0 ? [] : (await datos.ListarAsync<ReservaCita>(x => ids.Contains(x.Id), ct)).ToDictionary(x => x.Id);
        var lista = new List<ComunicacionCita>();
        foreach (var m in mensajes)
        {
            var texto = m.Estado == EstadoNotificacion.Obsoleto ? null : await TextoAsync(m, ct);
            var enlace = texto is not null && m.Canal == CanalConfirmacion.WhatsApp && m.Estado == EstadoNotificacion.Pendiente
                ? whatsApp.Preparar(m.Destinatario, texto) : null;
            var cita = Editable(m) ? citas.GetValueOrDefault(m.ReservaId) : null;
            lista.Add(new(m.Id, m.ReservaId, m.Destinatario, m.Canal, m.Estado, texto ?? m.Texto, enlace, m.CreadoUtc, Editable(m), m.Texto,
                cita?.Inicio, cita is not null && SeBorraSinAviso(cita)));
        }
        return lista;
    }

    public Task<Resultado<DateTime?>> CancelarEnvioAsync(Guid id, CancellationToken ct) => datos.ExclusivoAsync<Resultado<DateTime?>>(async () =>
    {
        var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
        if (m is null || !Editable(m)) return new Error("Este aviso ya se ha enviado o gestionado.");
        var avisos = await datos.ListarAsync<MensajeCita>(x => x.ReservaId == m.ReservaId, ct);
        if (avisos.Any(x => x.Estado == EstadoNotificacion.Enviando)) return new Error("Se está enviando un aviso de esta cita. Espera unos segundos.");
        var r = await datos.BuscarAsync<ReservaCita>(x => x.Id == m.ReservaId, ct);
        if (r is not null && SeBorraSinAviso(r))
        {
            AgendaService.QuitarCita(datos, r, avisos);
            return Resultado.Ok<DateTime?>(r.Inicio);
        }
        // Cancelada o ya pasada: la cita se queda; no sale este aviso ni su copia por WhatsApp
        foreach (var a in avisos.Where(Editable)) { a.Estado = EstadoNotificacion.Obsoleto; a.ProcesadoUtc = Utc; }
        return Resultado.Ok<DateTime?>(null);
    }, ct);
    public Task<Resultado> ActualizarTextoAsync(Guid id, string texto, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var limpio = (texto ?? string.Empty).Trim();
        if (limpio.Length is < 10 or > LongitudTexto) return new Error($"El texto del aviso debe tener entre 10 y {LongitudTexto} caracteres.", "Texto");
        var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
        if (m is null || !Editable(m)) return new Error("Este aviso ya se ha enviado o gestionado y no se puede cambiar.");
        m.Texto = limpio;
        return Resultado.Ok();
    }, ct);

    /// <summary>Correo listo para salir con la plantilla de la peluquería (PlantillaCorreoCita): texto plano y HTML con logo.</summary>
    private async Task<CorreoSaliente?> CorreoDeAsync(MensajeCita m, CancellationToken ct)
    {
        var (valido, enlace) = await EnlaceAsync(m, ct);
        if (!valido) return null;
        var reserva = await datos.BuscarAsync<ReservaCita>(x => x.Id == m.ReservaId, ct);
        var pedirOtra = urlPublica.Obtener() is { } url ? new Uri(url, "citas").AbsoluteUri : null;
        return PlantillaCorreoCita.Componer(m.Destinatario, m.Texto, enlace, reserva, salon is null ? null : await salon.ObtenerAsync(ct), pedirOtra);
    }

    public async Task<Resultado> EnviarCorreoAsync(Guid id, string? texto, CancellationToken ct)
    {
        if (!correo.Configurado) return new Error("El correo no está configurado todavía. Revisa la configuración SMTP del servidor.");
        var preparado = await datos.ExclusivoAsync<Resultado<CorreoSaliente>>(async () =>
        {
            var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
            if (m is null || m.Canal != CanalConfirmacion.Correo || !Editable(m)) return new Error("Este correo ya se ha enviado o gestionado.");
            if (texto is not null)
            {
                var limpio = texto.Trim();
                if (limpio.Length is < 10 or > LongitudTexto) return new Error($"El texto del aviso debe tener entre 10 y {LongitudTexto} caracteres.", "Texto");
                m.Texto = limpio;
            }
            var mensaje = await CorreoDeAsync(m, ct);
            if (mensaje is null)
            {
                if (EnlaceConfigurado) m.Estado = EstadoNotificacion.Obsoleto;
                return new Error(EnlaceConfigurado ? "La propuesta ha caducado o el cliente ya la ha aceptado: el aviso queda obsoleto." : "Falta configurar la URL pública para generar el enlace de aceptación.");
            }
            m.Estado = EstadoNotificacion.Enviando; m.ProcesadoUtc = Utc;
            return Resultado.Ok(mensaje);
        }, ct);
        if (!preparado.Exito) return preparado.Error!;
        var resultado = await EnviarYAnotarAsync(id, preparado.Valor!, ct);
        return resultado switch
        {
            ResultadoEnvio.Aceptado => Resultado.Ok(),
            ResultadoEnvio.Rechazado => new Error("El servidor de correo ha rechazado el envío. Revisa la dirección o la configuración SMTP y vuelve a intentarlo."),
            _ => new Error("No se sabe si el correo llegó a salir. Compruébalo antes de volver a enviarlo para no duplicarlo."),
        };
    }

    private async Task<ResultadoEnvio> EnviarYAnotarAsync(Guid id, CorreoSaliente mensaje, CancellationToken ct)
    {
        ResultadoEnvio resultado;
        try { resultado = await correo.EnviarAsync(mensaje, ct); }
        catch (Exception) { resultado = ResultadoEnvio.Incierto; }
        await datos.ExclusivoAsync(async () =>
        {
            var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, CancellationToken.None);
            if (m is { Estado: EstadoNotificacion.Enviando })
            {
                m.Estado = resultado switch { ResultadoEnvio.Aceptado => EstadoNotificacion.AceptadoServidor, ResultadoEnvio.Rechazado => EstadoNotificacion.Error, _ => EstadoNotificacion.Incierto }; m.ProcesadoUtc = Utc;
                if (resultado == ResultadoEnvio.Rechazado) await PasarAWhatsAppAsync(m);
                else if (resultado == ResultadoEnvio.Aceptado) await RetirarWhatsAppDeRespaldoAsync(m);
            }
            return true;
        }, CancellationToken.None);
        return resultado;
    }

    /// <summary>
    /// Un correo rechazado (dirección mal escrita, buzón inexistente…) no deja al cliente sin aviso: se prepara el mismo
    /// mensaje, con su enlace si lo lleva, por WhatsApp al móvil de la cita, una sola vez por correo rechazado.
    /// </summary>
    private async Task PasarAWhatsAppAsync(MensajeCita rechazado)
    {
        var r = await datos.BuscarAsync<ReservaCita>(x => x.Id == rechazado.ReservaId, CancellationToken.None);
        if (r is null || AvisosCita.TelefonoWhatsApp(r.Telefono) is not { } movil) return;
        if (await datos.ExisteAsync<MensajeCita>(x => x.ReservaId == r.Id && x.Canal == CanalConfirmacion.WhatsApp &&
            x.Estado != EstadoNotificacion.Obsoleto && x.CreadoUtc >= rechazado.CreadoUtc, CancellationToken.None)) return;
        datos.Agregar(new MensajeCita { Id = Guid.NewGuid(), ReservaId = r.Id, Canal = CanalConfirmacion.WhatsApp, Destinatario = movil,
            Texto = rechazado.Texto, TokenProtegido = rechazado.TokenProtegido, CreadoUtc = Utc, Estado = EstadoNotificacion.Pendiente });
    }
    /// <summary>
    /// El correo reintentado ha salido: el WhatsApp que se preparó cuando se rechazó, si aún no se ha enviado, ya no hace
    /// falta (el cliente recibiría el mismo aviso dos veces).
    /// </summary>
    private async Task RetirarWhatsAppDeRespaldoAsync(MensajeCita enviado)
    {
        foreach (var respaldo in await datos.ListarAsync<MensajeCita>(x => x.ReservaId == enviado.ReservaId && x.Canal == CanalConfirmacion.WhatsApp &&
            x.Estado == EstadoNotificacion.Pendiente && x.TokenProtegido == enviado.TokenProtegido && x.CreadoUtc >= enviado.CreadoUtc, CancellationToken.None))
        { respaldo.Estado = EstadoNotificacion.Obsoleto; respaldo.ProcesadoUtc = Utc; }
    }
    public Task<Resultado> MarcarWhatsAppAsync(Guid id, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
        if (m is null || m.Canal != CanalConfirmacion.WhatsApp || m.Estado != EstadoNotificacion.Pendiente || await TextoAsync(m, ct) is null)
            return new Error("El mensaje ya se ha gestionado, la propuesta ha caducado o falta configurar el enlace público.");
        m.Estado = EstadoNotificacion.Manual; m.ProcesadoUtc = Utc;
        return Resultado.Ok();
    }, ct);
    public Task<Resultado> ReintentarCorreoAsync(Guid id, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
        if (m is null || m.Canal != CanalConfirmacion.Correo || m.Estado != EstadoNotificacion.Error || await TextoAsync(m, ct) is null)
            return new Error("Solo se puede reintentar un correo rechazado de una propuesta vigente. Los envíos inciertos requieren revisión.");
        m.Estado = EstadoNotificacion.Pendiente; m.ProcesadoUtc = null;
        return Resultado.Ok();
    }, ct);

    public async Task ProcesarColaAsync(CancellationToken ct)
    {
        // Recuperar envíos interrumpidos sin repetir un correo cuyo resultado se desconoce.
        await datos.ExclusivoAsync(async () =>
        {
            foreach (var m in await datos.ListarAsync<MensajeCita>(x => x.Estado == EstadoNotificacion.Enviando && x.ProcesadoUtc < Utc.AddMinutes(-10), ct)) m.Estado = EstadoNotificacion.Incierto;
            return true;
        }, ct);
        // Sin envío automático, los correos esperan en Comunicaciones a que el salón los revise y los envíe
        if (!correo.Configurado || !ajustes.EnvioAutomatico) return;
        var pendientes = (await datos.ListarAsync<MensajeCita>(x => x.Canal == CanalConfirmacion.Correo && x.Estado == EstadoNotificacion.Pendiente, ct)).OrderBy(x => x.CreadoUtc).Take(10).Select(x => x.Id).ToArray();
        foreach (var id in pendientes)
        {
            var mensaje = await datos.ExclusivoAsync(async () =>
            {
                var m = await datos.BuscarAsync<MensajeCita>(x => x.Id == id, ct);
                if (m is null || m.Estado != EstadoNotificacion.Pendiente) return null;
                var preparado = await CorreoDeAsync(m, ct);
                if (preparado is null)
                {
                    if (EnlaceConfigurado) m.Estado = EstadoNotificacion.Obsoleto;
                    return null;
                }
                m.Estado = EstadoNotificacion.Enviando; m.ProcesadoUtc = Utc;
                return preparado;
            }, ct);
            if (mensaje is null) continue;
            await EnviarYAnotarAsync(id, mensaje, ct);
            ct.ThrowIfCancellationRequested();
        }
    }
}
