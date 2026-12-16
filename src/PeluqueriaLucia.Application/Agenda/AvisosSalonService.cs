using System.Globalization;
using Comunicaciones.Correo;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Publico;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Agenda;

public sealed record AvisosConfirmaciones(bool Activo, string Correo, bool CorreoActivo, UltimoAvisoSalon? Ultimo, int Esperando);

public sealed record UltimoAvisoSalon(EstadoNotificacion Estado, string Destinatario, DateTime ProcesadoUtc);

/// <summary>Correo al salón cuando un cliente confirma su cita en la web; no espera revisión: lo envía la cola en cuanto puede.</summary>
public sealed class AvisosSalonService(IRepositorioAgenda datos, IEnviadorCorreo correo, TimeProvider reloj, IUrlPublica? urlPublica = null, IDatosSalon? salon = null, IAjustesComunicaciones? ajustes = null)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private DateTime Utc => reloj.GetUtcNow().UtcDateTime;
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;

    // La preferencia del panel prevalece. Sin destinatario válido no se encola información de clientes.
    private static AjusteAvisoConfirmaciones Inicial(IAjustesComunicaciones? ajustes)
    {
        var destino = AgendaService.NormalizarCorreo(ajustes?.CorreoAvisos);
        return new() { Activo = destino is not null, Correo = destino ?? "" };
    }

    private static async Task<AjusteAvisoConfirmaciones> AjusteAsync(IRepositorioAgenda datos, IAjustesComunicaciones? ajustes, CancellationToken ct) =>
        await datos.BuscarAsync<AjusteAvisoConfirmaciones>(x => x.Id == AjusteAvisoConfirmaciones.IdUnico, ct) ?? Inicial(ajustes);

    /// <summary>El servidor puede enviar correo; si no, los avisos esperan en la cola.</summary>
    public bool CorreoConfigurado => correo.Configurado;

    public async Task<AvisosConfirmaciones> ConsultarAsync(CancellationToken ct)
    {
        var ajuste = await AjusteAsync(datos, ajustes, ct);
        var desde = Utc.AddDays(-30);
        var ultimo = (await datos.ListarAsync<AvisoSalon>(x => x.ProcesadoUtc != null && x.ProcesadoUtc > desde && x.Estado != EstadoNotificacion.Obsoleto, ct))
            .OrderByDescending(x => x.ProcesadoUtc).FirstOrDefault();
        return new(ajuste.Activo, ajuste.Correo, correo.Configurado,
            ultimo is null ? null : new(ultimo.Estado, ultimo.Destinatario, ultimo.ProcesadoUtc!.Value),
            await datos.ContarAsync<AvisoSalon>(x => x.Estado == EstadoNotificacion.Pendiente, ct));
    }

    /// <summary>Desactivado, conserva el correo anterior; los avisos que aún no han salido siguen el ajuste nuevo.</summary>
    public Task<Resultado> GuardarAsync(bool activo, string? correoDestino, CancellationToken ct) => datos.ExclusivoAsync<Resultado>(async () =>
    {
        var normalizado = activo ? AgendaService.NormalizarCorreo(correoDestino) : null;
        if (activo && normalizado is null) return new Error("Escribe un correo válido al que enviar los avisos de citas confirmadas.", "Correo");
        var ajuste = await datos.BuscarAsync<AjusteAvisoConfirmaciones>(x => x.Id == AjusteAvisoConfirmaciones.IdUnico, ct);
        if (ajuste is null) datos.Agregar(ajuste = Inicial(ajustes));
        ajuste.Activo = activo;
        if (normalizado is not null) ajuste.Correo = normalizado;
        ajuste.ActualizadoUtc = Utc;
        foreach (var pendiente in await datos.ListarAsync<AvisoSalon>(x => x.Estado == EstadoNotificacion.Pendiente, ct))
        {
            if (activo) pendiente.Destinatario = ajuste.Correo;
            else { pendiente.Estado = EstadoNotificacion.Obsoleto; pendiente.ProcesadoUtc = Utc; }
        }
        return Resultado.Ok();
    }, ct);

    /// <summary>Debe llamarse dentro del bloqueo de la agenda, en la misma transacción que la confirmación.</summary>
    internal static async Task EncolarConfirmacionAsync(IRepositorioAgenda datos, ReservaCita r, DateTime utc, IAjustesComunicaciones ajustes, CancellationToken ct)
    {
        var ajuste = await AjusteAsync(datos, ajustes, ct);
        if (!ajuste.Activo || AgendaService.NormalizarCorreo(ajuste.Correo) is not { } destino) return;
        datos.Agregar(new AvisoSalon { Id = Guid.NewGuid(), ReservaId = r.Id, Destinatario = destino, Estado = EstadoNotificacion.Pendiente, CreadoUtc = utc });
    }

    /// <summary>Los que ya no sirven se dan por obsoletos; un resultado incierto no se repite, para no duplicar el correo.</summary>
    public async Task ProcesarAsync(CancellationToken ct)
    {
        await datos.ExclusivoAsync(async () =>
        {
            foreach (var a in await datos.ListarAsync<AvisoSalon>(x => x.Estado == EstadoNotificacion.Enviando && x.ProcesadoUtc < Utc.AddMinutes(-10), ct))
                a.Estado = EstadoNotificacion.Incierto;
            return true;
        }, ct);
        if (!correo.Configurado) return;
        var s = salon is null ? null : await salon.ObtenerAsync(ct);
        var pendientes = (await datos.ListarAsync<AvisoSalon>(x => x.Estado == EstadoNotificacion.Pendiente, ct)).OrderBy(x => x.CreadoUtc).Take(10).Select(x => x.Id).ToArray();
        foreach (var id in pendientes)
        {
            var mensaje = await datos.ExclusivoAsync(async () =>
            {
                var a = await datos.BuscarAsync<AvisoSalon>(x => x.Id == id, ct);
                if (a is null || a.Estado != EstadoNotificacion.Pendiente) return null;
                var preparado = (await AjusteAsync(datos, ajustes, ct)).Activo ? await ComponerAsync(a, s, ct) : null;
                a.Estado = preparado is null ? EstadoNotificacion.Obsoleto : EstadoNotificacion.Enviando; a.ProcesadoUtc = Utc;
                return preparado;
            }, ct);
            if (mensaje is null) continue;
            ResultadoEnvio resultado;
            try { resultado = await correo.EnviarAsync(mensaje, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { resultado = ResultadoEnvio.Incierto; }
            await datos.ExclusivoAsync(async () =>
            {
                var a = await datos.BuscarAsync<AvisoSalon>(x => x.Id == id, CancellationToken.None);
                if (a is { Estado: EstadoNotificacion.Enviando })
                {
                    a.Estado = resultado switch { ResultadoEnvio.Aceptado => EstadoNotificacion.AceptadoServidor, ResultadoEnvio.Rechazado => EstadoNotificacion.Error, _ => EstadoNotificacion.Incierto };
                    a.ProcesadoUtc = Utc;
                }
                return true;
            }, CancellationToken.None);
            ct.ThrowIfCancellationRequested();
        }
    }

    private async Task<CorreoSaliente?> ComponerAsync(AvisoSalon a, DatosSalon? s, CancellationToken ct)
    {
        var r = await datos.BuscarAsync<ReservaCita>(x => x.Id == a.ReservaId, ct);
        if (r is null || r.Estado != EstadoCita.Confirmada || r.Inicio <= Ahora) return null;
        var cliente = r.ClienteId is { } clienteId ? await datos.BuscarAsync<Cliente>(x => x.Id == clienteId, ct) : null;
        var servicio = r.ServicioId is { } servicioId ? await datos.BuscarAsync<Servicio>(x => x.Id == servicioId, ct) : null;
        var visitas = cliente is null ? 0 : await datos.ContarAsync<Visita>(x => x.ClienteId == cliente.Id, ct);
        var faltas = cliente is null ? 0 : await datos.ContarAsync<FaltaAsistencia>(x => x.ClienteId == cliente.Id && x.AnuladaUtc == null, ct);
        var agenda = urlPublica?.Obtener() is { } url ? new Uri(url, $"admin/agenda?dia={r.Inicio:yyyy-MM-dd}").AbsoluteUri : null;
        return PlantillaCorreoCita.ComponerAvisoSalon(a.Destinatario, Contenido(r, cliente, servicio, visitas, faltas, agenda), s);
    }

    internal static AvisoSalonCorreo Contenido(ReservaCita r, Cliente? cliente, Servicio? servicio, int visitas, int faltas, string? enlaceAgenda)
    {
        var quien = $"{r.Nombre} {r.Apellido}".Trim();
        var dia = Mayuscula(r.Inicio.ToString("dddd d 'de' MMMM 'de' yyyy", Es));
        var minutos = (int)(r.Fin - r.Inicio).TotalMinutes;
        var como = r.AdministradorId is null ? "ha pedido y confirmado en la web" : "ha aceptado la propuesta del salón para";
        var texto = $"{quien} {como} su cita del {r.Inicio.ToString("dddd d 'de' MMMM", Es)} a las {r.Inicio:HH:mm}, para {r.ServicioNombre}. Ya está en la agenda.";
        var movil = AvisosCita.TelefonoWhatsApp(r.Telefono);
        var filas = new List<FilaAvisoSalon> { new("Cliente", quien) };
        // «¿Para quién es la cita?» del formulario de la web
        if (r.Sexo is { } sexo) filas.Add(new("Para", Para(sexo)));
        filas.AddRange(
        [
            new("Ficha", r.PendienteVinculacion ? "Por revisar: se parece a otra ficha. Vincúlala desde la agenda."
                : cliente is null ? "Sin ficha"
                : cliente.PendienteCompletar ? "Ficha nueva, creada con esta cita: complétala en Clientes."
                : Historial(cliente, visitas, faltas)),
            new("Móvil", Movil(r.Telefono), movil is null ? null : "tel:" + movil),
            AgendaService.NormalizarCorreo(r.Correo) is { } email ? new("Correo", email, "mailto:" + email) : new("Correo", "No ha dejado correo"),
            new("Día", dia),
            new("Hora", $"{r.Inicio:HH:mm} – {r.Fin:HH:mm} ({minutos} min)"),
            new("Cuidado", r.ServicioNombre),
        ]);
        if (servicio is not null) filas.Add(new("Precio", Precio(servicio)));
        if (r.Dualidad) filas.Add(new("Dualidad", "Se puede atender a la vez que otra cita"));
        filas.Add(new("Aviso al cliente", r.Canal == CanalConfirmacion.WhatsApp
            ? "Por WhatsApp: envíaselo desde Comunicaciones"
            : "Por correo: lo tienes en Comunicaciones"));
        filas.Add(new("Pedida", $"{TimeZoneInfo.ConvertTimeFromUtc(r.CreadaUtc, AgendaService.Zona):dd/MM/yyyy 'a las' HH:mm} en la web"));
        return new($"Cita confirmada: {quien} · {r.Inicio.ToString("dddd d 'de' MMMM", Es)}, {r.Inicio:HH:mm}", texto, filas, enlaceAgenda);
    }

    private static string Para(PeluqueriaLucia.Domain.Comun.Sexo sexo) => sexo switch
    {
        PeluqueriaLucia.Domain.Comun.Sexo.Hombre => "Hombre",
        PeluqueriaLucia.Domain.Comun.Sexo.Mujer => "Mujer",
        _ => "Otro",
    };
    private static string Historial(Cliente c, int visitas, int faltas)
    {
        var partes = new List<string> { $"Ya tenía ficha ({$"{c.Nombre} {c.Apellido}".Trim()})" };
        partes.Add(visitas switch { 0 => "sin visitas anotadas", 1 => "1 visita", var n => $"{n} visitas" });
        if (faltas > 0) partes.Add(faltas == 1 ? "1 falta" : $"{faltas} faltas");
        return string.Join(" · ", partes);
    }
    private static string Movil(string telefono) => telefono is { Length: 12 } && telefono.StartsWith("+34", StringComparison.Ordinal)
        ? $"{telefono[3..6]} {telefono[6..9]} {telefono[9..]}" : telefono;
    private static string Precio(Servicio s) => s.TipoPrecioPublico switch
    {
        TipoPrecioPublico.Consultar => "A consultar",
        TipoPrecioPublico.Desde => "Desde " + s.Precio.ToString("#,##0.00 €", Es),
        _ => s.Precio.ToString("#,##0.00 €", Es),
    };
    private static string Mayuscula(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Es) + s[1..];
}

public sealed record FilaAvisoSalon(string Clave, string Valor, string? Enlace = null);

public sealed record AvisoSalonCorreo(string Asunto, string Texto, IReadOnlyList<FilaAvisoSalon> Filas, string? EnlaceAgenda);
