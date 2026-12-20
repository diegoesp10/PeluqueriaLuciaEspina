using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

/// <summary>Sexo es su público; Otro es unisex (manicura, maquillaje…).</summary>
public sealed record ServicioAgenda(int Id, string Nombre, int Minutos, string? NombreEn = null, PeluqueriaLucia.Domain.Comun.Sexo Sexo = PeluqueriaLucia.Domain.Comun.Sexo.Otro, bool Dualidad = false)
{
    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;
}
/// <summary>Alargadas: horas de un servicio más largo que el tramo, que acaban pasado el cierre; el salón decide si puede alargar.</summary>
public sealed record DisponibilidadAgenda(DateOnly Dia, int Minutos, IReadOnlyList<TimeOnly> Horas, IReadOnlyList<TimeOnly>? Ocupadas = null,
    IReadOnlyList<HoraAlargada>? Alargadas = null)
{
    public TimeOnly Fin(TimeOnly hora) => hora.AddMinutes(Minutos);

    public TimeOnly? Cierre(TimeOnly hora) => Alargadas?.FirstOrDefault(a => a.Hora == hora)?.Cierre;
}
public sealed record HoraAlargada(TimeOnly Hora, TimeOnly Cierre);
/// <summary>Sin ServicioId, ServicioOtro lleva lo que escribió el cliente; sin correo, los avisos van por WhatsApp.</summary>
public sealed record SolicitarCita(Guid SolicitudId, DateOnly Dia, TimeOnly Hora, string Telefono, string? Nombre, int? ServicioId, string Ip, string? Correo, string? Apellido = null, PeluqueriaLucia.Domain.Comun.Sexo? Sexo = null, string? ServicioOtro = null);
public sealed record SolicitudRegistrada(Guid Id, string? Token);
/// <summary>ConfirmarDirecto: acordada por teléfono, se confirma sin esperar al enlace de aceptación.</summary>
public sealed record GestionarCita(Guid Id, string Version, EstadoCita Estado, int Minutos, bool TelefonoValidado, string? Nota, int AdministradorId, bool ConfirmarDirecto = false);
public sealed record CancelarCita(Guid Id, string Version, int AdministradorId);
/// <summary>ConAviso: el del cliente espera en Comunicaciones; ConVisita: tenía la visita abierta y se ha quitado.</summary>
public sealed record CitaCancelada(bool ConAviso, bool ConVisita);
/// <summary>Nace confirmada. Aviso: canal si la ficha no tiene preferencia (null, sin aviso); si la tiene, se usa la suya.</summary>
public sealed record CitaManual(DateOnly Dia, TimeOnly Hora, int? Minutos, int? ClienteId, string? Nombre, string? Telefono, int? ServicioId, string? Nota, bool Bloqueo, int AdministradorId,
    CanalConfirmacion? Aviso = null);
public sealed record AvisoAgenda(int Pendientes, DateTime? UltimaUtc, int Comunicaciones = 0);
public interface IAgendaService
{
    DateOnly Hoy { get; }
    Task<IReadOnlyList<ServicioAgenda>> ServiciosAsync(CancellationToken ct);
    Task<DisponibilidadAgenda> DisponibilidadAsync(DateOnly dia, int? servicioId, CancellationToken ct);
    /// <summary>Sin servicio, para una consulta.</summary>
    Task<IReadOnlySet<DateOnly>> DiasConHuecoAsync(int? servicioId, CancellationToken ct);
    /// <summary>Con un servicio con dualidad, las citas ya dadas no quitan horas (el tiempo bloqueado sí).</summary>
    Task<DisponibilidadAgenda> HuecosPanelAsync(DateOnly dia, int minutos, CancellationToken ct, int? servicioId = null);
    Task<Resultado<SolicitudRegistrada>> SolicitarAsync(SolicitarCita datos, CancellationToken ct);
    /// <summary>La cita web aún sin confirmar se cancela y libera su hora; solo si el salón no la ha tocado.</summary>
    Task<Resultado> DescartarSinConfirmarAsync(string token, CancellationToken ct);
    Task<Resultado> GestionarAsync(GestionarCita datos, CancellationToken ct);
    /// <summary>Cancela (o rechaza, si es una solicitud por revisar) cualquier cita sin cobrar, con su visita abierta si la tiene.</summary>
    Task<Resultado<CitaCancelada>> CancelarAsync(CancelarCita datos, CancellationToken ct);
    Task<IReadOnlyList<ServicioAgenda>> ServiciosPanelAsync(CancellationToken ct);
    Task<Resultado<Guid>> CrearCitaAsync(CitaManual datos, CancellationToken ct);
    Task<IReadOnlyList<ReservaCita>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct);
    /// <summary>Cualquier cita sin cobrar, con su visita abierta y sus avisos; al cliente no se le dice nada.</summary>
    Task<Resultado> EliminarCitaAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<MensajeCita>> MensajesAsync(CancellationToken ct);
    Task<AvisoAgenda> AvisosAsync(CancellationToken ct);
    Task<IReadOnlyList<ReservaCita>> PendientesAsync(CancellationToken ct);
    Task<IReadOnlyList<TramoAgenda>> HorariosAsync(CancellationToken ct);
    Task<IReadOnlyList<CierreAgenda>> CierresAsync(CancellationToken ct);
    Task<Resultado> GuardarHorarioAsync(int id, DayOfWeek dia, TimeOnly desde, TimeOnly hasta, CancellationToken ct, int intervaloMinutos = 15);
    Task<Resultado> EliminarHorarioAsync(int id, CancellationToken ct);
    Task<Resultado> CerrarDiaAsync(DateOnly dia, string motivo, CancellationToken ct);
    Task<Resultado> AbrirDiaAsync(int id, CancellationToken ct);
}
