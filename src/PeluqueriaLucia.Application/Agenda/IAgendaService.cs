using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

/// <summary>Servicio que se puede reservar. Sexo es su público: Hombre, Mujer u Otro (unisex: manicura, maquillaje…).</summary>
public sealed record ServicioAgenda(int Id, string Nombre, int Minutos, string? NombreEn = null, PeluqueriaLucia.Domain.Comun.Sexo Sexo = PeluqueriaLucia.Domain.Comun.Sexo.Otro, bool Dualidad = false)
{
    /// <summary>Nombre que ve el visitante: en inglés si hay traducción; si no, el español.</summary>
    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;
}
/// <summary>
/// Horas libres de un día para una duración; Ocupadas son las que se pisan con otra cita. Alargadas: horas de un servicio
/// más largo que el tramo entero del horario (unas mechas de 4 h en una mañana de 3 h 15 min), que empiezan dentro del
/// tramo y se alargan pasada su hora de cierre. El salón decide al revisar la solicitud si ese día puede alargar.
/// </summary>
public sealed record DisponibilidadAgenda(DateOnly Dia, int Minutos, IReadOnlyList<TimeOnly> Horas, IReadOnlyList<TimeOnly>? Ocupadas = null,
    IReadOnlyList<HoraAlargada>? Alargadas = null)
{
    /// <summary>Cuándo acabaría la cita si empieza a esa hora.</summary>
    public TimeOnly Fin(TimeOnly hora) => hora.AddMinutes(Minutos);

    /// <summary>La hora de cierre que pasa la cita si empieza a esa hora; null si acaba dentro del horario.</summary>
    public TimeOnly? Cierre(TimeOnly hora) => Alargadas?.FirstOrDefault(a => a.Hora == hora)?.Cierre;
}
/// <summary>Hora de inicio de un servicio más largo que su tramo del horario: acaba pasado Cierre, la hora a la que cierra el tramo.</summary>
public sealed record HoraAlargada(TimeOnly Hora, TimeOnly Cierre);
/// <summary>
/// Solicitud de la web. Sin servicio del catálogo, ServicioOtro lleva lo que el cliente escribió (otro servicio o una
/// consulta). El correo es opcional: sin él, los avisos van por WhatsApp al móvil.
/// </summary>
public sealed record SolicitarCita(Guid SolicitudId, DateOnly Dia, TimeOnly Hora, string Telefono, string? Nombre, int? ServicioId, string Ip, string? Correo, string? Apellido = null, PeluqueriaLucia.Domain.Comun.Sexo? Sexo = null, string? ServicioOtro = null);
/// <summary>
/// Cita guardada desde la web. Con <paramref name="Token"/>, el cliente la confirma ya en su página de confirmación
/// (<c>/citas/confirmar/{token}</c>); sin él, el salón la revisa antes y le envía una propuesta.
/// </summary>
public sealed record SolicitudRegistrada(Guid Id, string? Token);
/// <param name="ConfirmarDirecto">La cita ya se ha acordado por teléfono: se confirma sin esperar al enlace de aceptación.</param>
public sealed record GestionarCita(Guid Id, string Version, EstadoCita Estado, int Minutos, bool TelefonoValidado, string? Nota, int AdministradorId, bool ConfirmarDirecto = false);
/// <summary>Cita que da el propio salón (teléfono, en persona) o tiempo bloqueado sin cliente. Nace confirmada.</summary>
/// <param name="Aviso">Canal del aviso de confirmación si el cliente no tiene preferencia en su ficha; null, sin aviso. Con preferencia, se usa siempre la suya.</param>
public sealed record CitaManual(DateOnly Dia, TimeOnly Hora, int? Minutos, int? ClienteId, string? Nombre, string? Telefono, int? ServicioId, string? Nota, bool Bloqueo, int AdministradorId,
    CanalConfirmacion? Aviso = null);
/// <summary>Lo que el panel avisa con un número rojo: solicitudes de cita por revisar y comunicaciones a clientes por enviar.</summary>
public sealed record AvisoAgenda(int Pendientes, DateTime? UltimaUtc, int Comunicaciones = 0);
public interface IAgendaService
{
    DateOnly Hoy { get; }
    Task<IReadOnlyList<ServicioAgenda>> ServiciosAsync(CancellationToken ct);
    Task<DisponibilidadAgenda> DisponibilidadAsync(DateOnly dia, int? servicioId, CancellationToken ct);
    /// <summary>Días de la ventana de la web (hoy y los <see cref="AgendaService.DiasReservables"/> siguientes) con alguna hora libre para el servicio (sin él, para una consulta).</summary>
    Task<IReadOnlySet<DateOnly>> DiasConHuecoAsync(int? servicioId, CancellationToken ct);
    /// <summary>Horas en las que el salón puede dar una cita de esa duración: dentro del horario, sin solapes y desde ahora.</summary>
    /// <param name="servicioId">Con un servicio con dualidad, las citas ya dadas no quitan horas (el tiempo bloqueado sí).</param>
    Task<DisponibilidadAgenda> HuecosPanelAsync(DateOnly dia, int minutos, CancellationToken ct, int? servicioId = null);
    Task<Resultado<SolicitudRegistrada>> SolicitarAsync(SolicitarCita datos, CancellationToken ct);
    /// <summary>
    /// El cliente vuelve a cambiar sus datos antes de confirmar la cita que acaba de pedir en la web: se cancela y su hora
    /// queda libre. Solo las que aún esperan su confirmación y no ha tocado el salón.
    /// </summary>
    Task<Resultado> DescartarSinConfirmarAsync(string token, CancellationToken ct);
    Task<Resultado> GestionarAsync(GestionarCita datos, CancellationToken ct);
    Task<IReadOnlyList<ServicioAgenda>> ServiciosPanelAsync(CancellationToken ct);
    Task<Resultado<Guid>> CrearCitaAsync(CitaManual datos, CancellationToken ct);
    Task<IReadOnlyList<ReservaCita>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct);
    /// <summary>Quita de la agenda una cita ya cerrada (cancelada, rechazada, no presentada o caducada) con sus avisos. Las activas se cancelan antes.</summary>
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
