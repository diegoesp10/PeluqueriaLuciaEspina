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
    /// <summary>Opcional: con él, los avisos de la cita van por correo; sin él, por WhatsApp al móvil.</summary>
    [EmailAddress(ErrorMessage="Introduce un correo electrónico válido."), StringLength(254, ErrorMessage="Introduce un correo electrónico válido."), Display(Name="Correo electrónico")] public string? Correo { get; set; }
    [Required(ErrorMessage="Escribe tu nombre o apodo."), StringLength(100, ErrorMessage="El nombre admite hasta 100 caracteres.")] public string? Nombre { get; set; }
    [Required(ErrorMessage="Escribe tus apellidos."), StringLength(100, ErrorMessage="Los apellidos admiten hasta 100 caracteres.")] public string Apellido { get; set; } = "";
    [Required(ErrorMessage="Indica para quién es la cita: hombre, mujer u otro."), EnumDataType(typeof(PeluqueriaLucia.Domain.Comun.Sexo), ErrorMessage="Indica para quién es la cita: hombre, mujer u otro.")] public PeluqueriaLucia.Domain.Comun.Sexo? Sexo { get; set; }
    public int? ServicioId { get; set; }
    /// <summary>Sin servicio del catálogo: lo que el cliente escribe (otro servicio o una consulta).</summary>
    [StringLength(80, ErrorMessage="Escribe el servicio o la consulta en 80 caracteres como máximo.")] public string? ServicioOtro { get; set; }
    /// <summary>Filtro de la lista de servicios: «Mujer», «Hombre» o vacío (todos). Solo de presentación.</summary>
    public string? Para { get; set; }
    [Range(typeof(bool), "true", "true", ErrorMessage="Necesitamos tu permiso para contactar sobre esta cita.")]
    public bool Consentimiento { get; set; }
    public string? Web { get; set; }
}
/// <param name="DiasConHueco">Días de la ventana de la web con alguna hora libre para el cuidado elegido: los únicos que se pueden pulsar en el calendario.</param>
public sealed record ReservaPagina(ReservaFormulario Formulario, IReadOnlyList<ServicioAgenda> Servicios, DisponibilidadAgenda Disponibilidad, DateOnly Hoy,
    IReadOnlySet<DateOnly> DiasConHueco)
{
    /// <summary>El primer día con hueco de ese mes (desde hoy), al que llevan las flechas del calendario; si no hay, su día 1 (u hoy).</summary>
    public DateOnly DiaDelMes(DateOnly mes)
    {
        var inicio = new DateOnly(mes.Year, mes.Month, 1);
        var desde = inicio < Hoy ? Hoy : inicio;
        var conHueco = DiasConHueco.Where(d => d >= desde && d < inicio.AddMonths(1)).Order().FirstOrDefault();
        return conHueco == default ? desde : conHueco;
    }
}
/// <summary>Qué citas enseña el día elegido: abiertas (solicitudes, propuestas y confirmadas), canceladas (y rechazadas, no presentadas o caducadas), completadas o todas.</summary>
public enum FiltroCitas { Abiertas, Canceladas, Completadas, Todas }

/// <summary>Resumen de un día del calendario del panel.</summary>
public sealed record DiaCalendario(DateOnly Dia, int Abiertas, int Canceladas, int Completadas, int Bloqueos, string? Cierre)
{
    public int Total => Abiertas + Canceladas + Completadas + Bloqueos;
}

/// <summary>Calendario mensual del panel con el detalle del día elegido y las solicitudes pendientes de cualquier fecha.</summary>
/// <param name="Visitas">Las visitas del día elegido, para saber cuáles son de sus citas.</param>
/// <param name="Tramos">El horario de apertura, para avisar de las citas que acaban pasado el cierre.</param>
/// <param name="TodasDelDia">Todas las citas del día elegido, sin filtrar, para contar cuántas salen con cada filtro.</param>
/// <param name="BonosQuedan">Servicios por gastar en sus bonos de los clientes del día (solo los que tienen alguno).</param>
public sealed record AgendaCalendario(DateOnly Dia, DateOnly Hoy, IReadOnlyList<DiaCalendario> Dias, IReadOnlyList<ReservaCita> CitasDia,
    IReadOnlyList<ReservaCita> Pendientes, FiltroCitas Filtro, AvisoAgenda Avisos, DateTime Utc,
    IReadOnlyList<PeluqueriaLucia.Domain.Visitas.Visita>? Visitas = null, IReadOnlyList<TramoAgenda>? Tramos = null,
    IReadOnlyList<ReservaCita>? TodasDelDia = null, IReadOnlyDictionary<int, int>? BonosQuedan = null)
{
    /// <summary>Servicios que le quedan por gastar en sus bonos al cliente de una cita; 0 si no tiene o no tiene ficha.</summary>
    public int QuedanEnBonos(ReservaCita cita) => cita.ClienteId is { } id ? BonosQuedan?.GetValueOrDefault(id) ?? 0 : 0;

    /// <summary>Cuántas citas del día elegido salen con el filtro: el número junto a Abiertas, Canceladas, Completadas y Todas.</summary>
    public int Cuantas(FiltroCitas filtro) => TodasDelDia?.Count(c => Coincide(c, filtro, Utc)) ?? 0;

    /// <summary>Si la cita sale con el filtro. Un bloqueo vigente va con las abiertas; uno quitado, con las canceladas.</summary>
    public static bool Coincide(ReservaCita c, FiltroCitas filtro, DateTime utc) => filtro == FiltroCitas.Todas || GrupoDe(c, utc) == filtro;

    /// <summary>Color del estado: la franja de la tarjeta de la cita y su etiqueta.</summary>
    public static string Tinte(ReservaCita c, DateTime utc) => c.Origen == OrigenCita.Bloqueo || Caducada(c, utc) ? "tint-gray" : c.Estado switch
    {
        EstadoCita.Pendiente => "tint-orange",
        EstadoCita.PendienteAceptacion => "tint-blue",
        EstadoCita.Confirmada => "tint-green",
        EstadoCita.Completada => "tint-purple",
        _ => "tint-red",
    };

    /// <summary>
    /// La hora de cierre que pasa la cita: la del tramo del horario en el que empieza, si acaba después (un servicio más largo
    /// que el tramo, unas mechas de 4 h en una mañana de 3 h). Null si acaba dentro del horario. En una solicitud de la web,
    /// prepararle la propuesta o confirmarla es aceptar alargar ese día.
    /// </summary>
    public TimeOnly? CierreSuperado(ReservaCita c) =>
        Tramos is null || c.Origen == OrigenCita.Bloqueo ? null : AgendaService.CierreSuperado(Tramos, c.Inicio, c.Fin);

    /// <summary>
    /// La visita con la que se cobra una cita: la suya o, si no la tiene, la que su cliente tenga ese día registrada aparte (la
    /// más cercana a la hora de la cita). Al pulsar «Cobrar» se enlaza esa misma, así que nunca se cobra dos veces.
    /// </summary>
    public PeluqueriaLucia.Domain.Visitas.Visita? VisitaDe(ReservaCita c) =>
        Visitas?.FirstOrDefault(v => v.ReservaId == c.Id)
        ?? (c.ClienteId is null ? null : Visitas?.Where(v => v.ReservaId is null && v.ClienteId == c.ClienteId)
            .OrderBy(v => Math.Abs((v.Fecha - c.Inicio).Ticks)).FirstOrDefault());

    /// <summary>Las citas que se cobran: confirmadas o completadas (las que no tienen ficha la reciben al cobrarlas).</summary>
    public static bool Cobrable(ReservaCita c) =>
        c.Origen != OrigenCita.Bloqueo && c.Estado is EstadoCita.Confirmada or EstadoCita.Completada;

    public DateOnly InicioMes => new(Dia.Year, Dia.Month, 1);

    public DateOnly MesAnterior => InicioMes.AddMonths(-1);

    public DateOnly MesSiguiente => InicioMes.AddMonths(1);

    /// <summary>Huecos en blanco antes del día 1 para que la cuadrícula empiece en lunes.</summary>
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

/// <summary>Avisos a clientes: pendientes de revisar y enviar, enviados o todos.</summary>
public sealed record ComunicacionesPagina(IReadOnlyList<ComunicacionCita> Mensajes, string Filtro, int Pendientes, bool CorreoConfigurado, bool EnlaceConfigurado, bool EnvioAutomatico, string? Texto = null);
/// <param name="RecienPedida">El navegador que acaba de pedir la cita: solo entonces se enseña a dónde irá el aviso de confirmación.</param>
public sealed record AceptacionPagina(string Token, PropuestaCita? Propuesta, bool RecienPedida = false);
/// <summary>Cita que da el salón desde el panel, o tiempo bloqueado.</summary>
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

    /// <summary>Canal del aviso de confirmación si la ficha no tiene preferencia; vacío, sin aviso.</summary>
    public CanalConfirmacion? Aviso { get; set; }
}
public sealed record CitaManualPagina(CitaManualFormulario Formulario, PeluqueriaLucia.Domain.Clientes.Cliente? Cliente, string? Busqueda,
    IReadOnlyList<PeluqueriaLucia.Domain.Clientes.Cliente> Encontrados, IReadOnlyList<ServicioAgenda> Servicios, DisponibilidadAgenda? Dia);
/// <summary>«por correo» / «por WhatsApp», para el aviso fijado por la preferencia de la ficha.</summary>
public static class FormatoAvisosCita
{
    public static string Texto(CanalConfirmacion? canal) => canal == CanalConfirmacion.WhatsApp ? "por WhatsApp" : "por correo";
}

/// <summary>Teléfonos de contacto que se están editando (los vacíos se ignoran al guardar).</summary>
public sealed record ContactoPagina(IReadOnlyList<string> Telefonos, int Maximo);
public sealed record HorariosPagina(IReadOnlyList<TramoAgenda> Horarios, IReadOnlyList<CierreAgenda> Cierres, DateOnly Hoy);
