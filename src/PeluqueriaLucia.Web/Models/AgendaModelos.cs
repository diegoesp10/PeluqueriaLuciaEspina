using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Web.Models;

public sealed class ReservaFormulario
{
    public Guid SolicitudId { get; set; } = Guid.NewGuid();
    [Required(ErrorMessage="Elige un día.")] public DateOnly Dia { get; set; }
    [Required(ErrorMessage="Elige una hora.")] public TimeOnly? Hora { get; set; }
    [Required(ErrorMessage="Escribe tu móvil."), StringLength(30, ErrorMessage="Revisa el móvil."), Display(Name="Móvil de contacto")] public string Telefono { get; set; } = "";
    /// <summary>Con correo, los avisos de la cita van por correo; sin él, por WhatsApp al móvil.</summary>
    [EmailAddress(ErrorMessage="Introduce un correo electrónico válido."), StringLength(254, ErrorMessage="Introduce un correo electrónico válido."), Display(Name="Correo electrónico")] public string? Correo { get; set; }
    [Required(ErrorMessage="Escribe tu nombre o apodo."), StringLength(100, ErrorMessage="El nombre admite hasta 100 caracteres.")] public string? Nombre { get; set; }
    [Required(ErrorMessage="Escribe tus apellidos."), StringLength(100, ErrorMessage="Los apellidos admiten hasta 100 caracteres.")] public string Apellido { get; set; } = "";
    [Required(ErrorMessage="Indica para quién es la cita: hombre, mujer u otro."), EnumDataType(typeof(PeluqueriaLucia.Domain.Comun.Sexo), ErrorMessage="Indica para quién es la cita: hombre, mujer u otro.")] public PeluqueriaLucia.Domain.Comun.Sexo? Sexo { get; set; }
    public int? ServicioId { get; set; }
    [StringLength(80, ErrorMessage="Escribe el servicio o la consulta en 80 caracteres como máximo.")] public string? ServicioOtro { get; set; }
    public string? Para { get; set; }
    [Range(typeof(bool), "true", "true", ErrorMessage="Necesitamos tu permiso para contactar sobre esta cita.")]
    public bool Consentimiento { get; set; }
    public string? Web { get; set; }
}
public sealed record ReservaPagina(ReservaFormulario Formulario, IReadOnlyList<ServicioAgenda> Servicios, DisponibilidadAgenda Disponibilidad, DateOnly Hoy,
    IReadOnlySet<DateOnly> DiasConHueco)
{
    private DateOnly InicioMes => new(Disponibilidad.Dia.Year, Disponibilidad.Dia.Month, 1);

    /// <summary>Primer día con hueco del último mes anterior que tenga alguno; null si no se puede retroceder.</summary>
    public DateOnly? MesAnterior => DiasConHueco.Where(d => d < InicioMes).GroupBy(d => (d.Year, d.Month)).MaxBy(m => m.Key)?.Min();

    /// <summary>Primer día con hueco después de este mes; null si no hay ninguno.</summary>
    public DateOnly? MesSiguiente => DiasConHueco.Where(d => d >= InicioMes.AddMonths(1)).Select(d => (DateOnly?)d).Min();

    /// <summary>De una semana (lunes a domingo) anterior a la de hoy: ya no se puede reservar en ninguno de sus días.</summary>
    public bool EsDeSemanaPasada(DateOnly dia) => dia < Hoy.AddDays(-(((int)Hoy.DayOfWeek + 6) % 7));

    /// <summary>Días del mes siguiente que completan la última semana del mes.</summary>
    public IEnumerable<DateOnly> DiasQueCompletanElMes
    {
        get
        {
            var siguiente = InicioMes.AddMonths(1);
            var faltan = (8 - (int)siguiente.DayOfWeek) % 7;
            return Enumerable.Range(0, faltan).Select(siguiente.AddDays);
        }
    }

    public static bool EsDeTarde(TimeOnly hora) => hora >= new TimeOnly(14, 0);
}
/// <summary>Abiertas: solicitudes, propuestas y confirmadas. Canceladas: también rechazadas, no presentadas y caducadas.</summary>
public enum FiltroCitas { Abiertas, Canceladas, Completadas, Todas }

public sealed record DiaCalendario(DateOnly Dia, int Abiertas, int Canceladas, int Completadas, int Bloqueos, string? Cierre)
{
    public int Total => Abiertas + Canceladas + Completadas + Bloqueos;
}

public sealed record AgendaCalendario(DateOnly Dia, DateOnly Hoy, IReadOnlyList<DiaCalendario> Dias, IReadOnlyList<ReservaCita> CitasDia,
    IReadOnlyList<ReservaCita> Pendientes, FiltroCitas Filtro, AvisoAgenda Avisos, DateTime Utc,
    IReadOnlyList<PeluqueriaLucia.Domain.Visitas.Visita>? Visitas = null, IReadOnlyList<TramoAgenda>? Tramos = null,
    IReadOnlyList<ReservaCita>? TodasDelDia = null, IReadOnlyDictionary<int, int>? BonosQuedan = null)
{
    public int QuedanEnBonos(ReservaCita cita) => cita.ClienteId is { } id ? BonosQuedan?.GetValueOrDefault(id) ?? 0 : 0;

    public int Cuantas(FiltroCitas filtro) => TodasDelDia?.Count(c => Coincide(c, filtro, Utc)) ?? 0;

    public static bool Coincide(ReservaCita c, FiltroCitas filtro, DateTime utc) => filtro == FiltroCitas.Todas || GrupoDe(c, utc) == filtro;

    public static string Tinte(ReservaCita c, DateTime utc) => c.Origen == OrigenCita.Bloqueo || Caducada(c, utc) ? "tint-gray" : c.Estado switch
    {
        EstadoCita.Pendiente => "tint-orange",
        EstadoCita.PendienteAceptacion => "tint-blue",
        EstadoCita.Confirmada => "tint-green",
        EstadoCita.Completada => "tint-purple",
        _ => "tint-red",
    };

    /// <summary>Null si acaba dentro del horario. Preparar la propuesta o confirmar una solicitud así es aceptar alargar ese día.</summary>
    public TimeOnly? CierreSuperado(ReservaCita c) =>
        Tramos is null || c.Origen == OrigenCita.Bloqueo ? null : AgendaService.CierreSuperado(Tramos, c.Inicio, c.Fin);

    public PeluqueriaLucia.Domain.Visitas.Visita? VisitaDe(ReservaCita c) =>
        Visitas?.FirstOrDefault(v => v.ReservaId == c.Id)
        ?? (c.ClienteId is null ? null : Visitas?.Where(v => v.ReservaId is null && v.ClienteId == c.ClienteId)
            .OrderBy(v => Math.Abs((v.Fecha - c.Inicio).Ticks)).FirstOrDefault());

    public static bool Cobrable(ReservaCita c) =>
        c.Origen != OrigenCita.Bloqueo && c.Estado is EstadoCita.Confirmada or EstadoCita.Completada;

    public DateOnly InicioMes => new(Dia.Year, Dia.Month, 1);

    /// <summary>Motivo del cierre del día elegido (puede ir vacío); null si ese día se abre.</summary>
    public string? CierreDelDia => Dias.FirstOrDefault(d => d.Dia == Dia)?.Cierre;

    public DateOnly MesAnterior => InicioMes.AddMonths(-1);

    public DateOnly MesSiguiente => InicioMes.AddMonths(1);

    /// <summary>Casillas vacías antes del día 1: la semana empieza en lunes.</summary>
    public int Desplazamiento => ((int)InicioMes.DayOfWeek + 6) % 7;

    public static bool Caducada(ReservaCita c, DateTime utc) => c.Estado is EstadoCita.Pendiente or EstadoCita.PendienteAceptacion && c.CaducaUtc <= utc;

    public static FiltroCitas GrupoDe(ReservaCita c, DateTime utc) => c.Estado switch
    {
        EstadoCita.Completada => FiltroCitas.Completadas,
        EstadoCita.Cancelada or EstadoCita.Rechazada or EstadoCita.NoPresentada => FiltroCitas.Canceladas,
        _ => Caducada(c, utc) ? FiltroCitas.Canceladas : FiltroCitas.Abiertas,
    };

    public static string TextoEstado(ReservaCita c, DateTime utc) => c.Origen == OrigenCita.Bloqueo ? (c.Estado == EstadoCita.Cancelada ? "Bloqueo quitado" : "Bloqueo")
        : Caducada(c, utc) ? "Caducada" : c.Estado switch
    {
        EstadoCita.Pendiente => "Solicitud pendiente",
        EstadoCita.PendienteAceptacion => "Pendiente de aceptación",
        EstadoCita.NoPresentada => "No acudió",
        var e => e.ToString(),
    };
}

public sealed record ComunicacionesPagina(IReadOnlyList<ComunicacionCita> Mensajes, string Filtro, int Pendientes, bool CorreoConfigurado, bool EnlaceConfigurado, bool EnvioAutomatico, string? Texto = null);
public sealed record AceptacionPagina(string Token, PropuestaCita? Propuesta, bool RecienPedida = false);
public sealed class CitaManualFormulario
{
    [Required(ErrorMessage="Elige el día.")] public DateOnly? Dia { get; set; }
    [Required(ErrorMessage="Elige la hora.")] public TimeOnly? Hora { get; set; }
    [Range(5, 600, ErrorMessage="La duración debe ser de 5 a 600 minutos.")] public int? Minutos { get; set; }
    public int? ClienteId { get; set; }
    [StringLength(100)] public string? Nombre { get; set; }
    [StringLength(30)] public string? Telefono { get; set; }
    public int? ServicioId { get; set; }
    [StringLength(500)] public string? Nota { get; set; }
    public bool Bloqueo { get; set; }

    /// <summary>Solo si la ficha no tiene preferencia; vacío, sin aviso.</summary>
    public CanalConfirmacion? Aviso { get; set; }
}
public sealed record CitaManualPagina(CitaManualFormulario Formulario, PeluqueriaLucia.Domain.Clientes.Cliente? Cliente, string? Busqueda,
    IReadOnlyList<PeluqueriaLucia.Domain.Clientes.Cliente> Encontrados, IReadOnlyList<ServicioAgenda> Servicios, DisponibilidadAgenda? Dia);
public static class FormatoAvisosCita
{
    public static string Texto(CanalConfirmacion? canal) => canal == CanalConfirmacion.WhatsApp ? "por WhatsApp" : "por correo";
}

public sealed record ContactoPagina(IReadOnlyList<string> Telefonos, int Maximo);
public sealed record HorariosPagina(IReadOnlyList<TramoAgenda> Horarios, IReadOnlyList<CierreAgenda> Cierres, DateOnly Hoy);
