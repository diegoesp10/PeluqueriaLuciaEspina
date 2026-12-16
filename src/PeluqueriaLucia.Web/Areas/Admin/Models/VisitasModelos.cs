using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public enum Periodo
{
    Dia,
    Mes,
    Todo,
    Anio,
}

public sealed record VisitasIndiceModelo(Periodo Periodo, DateOnly Fecha, DateOnly Hoy, Pagina<Apunte> Pagina, ResumenVisitas Resumen,
    IReadOnlyList<ReservaCita>? PorCobrar = null, PeluqueriaLucia.Application.Gastos.ResumenGastos? Pagos = null)
{
    public IReadOnlyList<ReservaCita> CitasPorCobrar => PorCobrar ?? [];

    public PeluqueriaLucia.Application.Gastos.ResumenGastos Gastos => Pagos ?? PeluqueriaLucia.Application.Gastos.ResumenGastos.Vacio;

    public string TituloLista =>
        $"{Resumen.Visitas} {(Resumen.Visitas == 1 ? "visita" : "visitas")}" + (Gastos.Gastos > 0 ? $" · {Gastos.Gastos} {(Gastos.Gastos == 1 ? "gasto" : "gastos")}" : "");

    public static FiltroVisitas Filtro(Periodo periodo, DateOnly fecha) => periodo switch
    {
        Periodo.Dia => FiltroVisitas.Dia(fecha),
        Periodo.Mes => FiltroVisitas.Mes(fecha.Year, fecha.Month),
        Periodo.Anio => FiltroVisitas.Anio(fecha.Year),
        _ => FiltroVisitas.Todo,
    };

    public string Titulo => Periodo switch
    {
        Periodo.Dia => Formato.Dia(Fecha, Hoy),
        Periodo.Mes => Formato.Mes(Fecha),
        Periodo.Anio => $"Año {Fecha.Year}",
        _ => "Todas las visitas",
    };

    public string? Subtitulo => Periodo == Periodo.Dia && Titulo != Formato.FechaLarga(Fecha) ? Formato.FechaLarga(Fecha) : null;

    public DateOnly? Anterior => Periodo switch
    {
        Periodo.Dia when Fecha > DateOnly.MinValue => Fecha.AddDays(-1),
        Periodo.Mes when Fecha.Year > 1 || Fecha.Month > 1 => new DateOnly(Fecha.Year, Fecha.Month, 1).AddMonths(-1),
        Periodo.Anio when Fecha.Year > 1 => new DateOnly(Fecha.Year - 1, 1, 1),
        _ => null,
    };

    public DateOnly? Siguiente => Periodo switch
    {
        Periodo.Dia when Fecha < DateOnly.MaxValue => Fecha.AddDays(1),
        Periodo.Mes when Fecha.Year < 9999 || Fecha.Month < 12 => new DateOnly(Fecha.Year, Fecha.Month, 1).AddMonths(1),
        Periodo.Anio when Fecha.Year < 9999 => new DateOnly(Fecha.Year + 1, 1, 1),
        _ => null,
    };

    public bool MuestraHoy => Periodo switch
    {
        Periodo.Dia => Fecha == Hoy,
        Periodo.Mes => Fecha.Year == Hoy.Year && Fecha.Month == Hoy.Month,
        Periodo.Anio => Fecha.Year == Hoy.Year,
        _ => true,
    };

    public bool AgruparPorDia => Periodo != Periodo.Dia;

    public string TextoVacio => Periodo switch
    {
        Periodo.Dia when Fecha == Hoy => "Todavía no hay visitas hoy",
        Periodo.Dia => "No hubo visitas este día",
        Periodo.Mes => "No hay visitas este mes",
        Periodo.Anio => "No hay visitas este año",
        _ => "Aún no hay visitas registradas",
    };
}

public sealed class NuevaVisitaFormulario
{
    [Required(ErrorMessage = "Elige un cliente.")]
    public int? ClienteId { get; set; }

    [Required(ErrorMessage = "Indica la fecha y la hora.")]
    public DateTime? Fecha { get; set; }

    public FormaPago FormaPago { get; set; } = FormaPago.Efectivo;

    public List<int> Servicios { get; set; } = [];
    public Dictionary<int,decimal> Precios { get; set; } = [];

    public List<ProductoVisitaFormulario> Productos { get; set; } = [];

    /// <summary>«cobrar»: tras guardar, va directo a la pantalla de cobro.</summary>
    public string? Accion { get; set; }
}

public sealed class ProductoVisitaFormulario
{
    public int ProductoId { get; set; }

    [Range(1, Domain.Visitas.LineaProductoVisita.CantidadMaxima, ErrorMessage = "Indica entre {1} y {2} unidades de cada producto.")]
    public int Cantidad { get; set; } = 1;

    public decimal? Precio { get; set; }

    public UsoProducto Uso { get; set; }
}

public sealed record NuevaVisitaModelo(NuevaVisitaFormulario Formulario, Cliente? Cliente, IReadOnlyList<Servicio> Servicios, IReadOnlyList<Producto> Productos);

/// <summary>Un único formulario: cualquier botón guarda antes los precios escritos, y cada acción valida solo sus campos.</summary>
public sealed class VisitaFormulario
{
    /// <summary>Por número de línea.</summary>
    public Dictionary<int, decimal?> PreciosServicios { get; set; } = [];

    /// <summary>Precio por unidad, por número de línea.</summary>
    public Dictionary<int, decimal?> PreciosProductos { get; set; } = [];

    public FormaPago FormaPago { get; set; } = FormaPago.Efectivo;

    public decimal? Efectivo { get; set; }

    public decimal? Tarjeta { get; set; }

    public decimal? Entregado { get; set; }

    public int? ServicioId { get; set; }

    public decimal? PrecioServicio { get; set; }

    public int? ProductoId { get; set; }

    public int Cantidad { get; set; } = 1;

    public decimal? Precio { get; set; }

    /// <summary>Usado en el servicio en vez de vendido: va incluido, a 0,00 €.</summary>
    public bool EnServicio { get; set; }

    /// <summary>Obligatorio si se usó en el servicio: terminado sale del stock; en uso, no.</summary>
    public bool? Terminado { get; set; }

    public UsoProducto? Uso => !EnServicio ? UsoProducto.Venta
        : Terminado switch { true => UsoProducto.ServicioTerminado, false => UsoProducto.ServicioEnUso, null => null };
}

public sealed record VisitaDetalleModelo(Visita Visita, VisitaFormulario Formulario, IReadOnlyList<Producto> ParaVenta, IReadOnlyList<Servicio> Servicios,
    ReservaCita? Cita = null, IReadOnlyList<MovimientoStock>? Usados = null, string? Abierto = null,
    IReadOnlyList<Application.Bonos.ResumenBono>? Bonos = null)
{
    private IReadOnlyList<Application.Bonos.ResumenBono> BonosCliente => Bonos ?? [];

    public int QuedanEnBonos => BonosCliente.Sum(b => b.Quedan);

    public Application.Bonos.ResumenBono? BonoDe(LineaVisita linea) =>
        linea.BonoClienteId is { } id ? BonosCliente.FirstOrDefault(b => b.Bono.Id == id) : null;

    public Application.Bonos.ResumenBono? BonoParaPagar(LineaVisita linea) =>
        linea.ConBono ? null : BonosCliente.FirstOrDefault(b => b.QuedanDe(linea.ServicioId) > 0);

    public Application.Bonos.ResumenBono? BonoVendido(LineaVisita linea) =>
        BonosCliente.FirstOrDefault(b => b.Bono.VisitaId == Visita.Id && b.Bono.BonoId == linea.ServicioId);

    public int? Stock(int productoId) => ParaVenta.FirstOrDefault(p => p.Id == productoId)?.Stock;

    public int Disponibles(int productoId) =>
        (Stock(productoId) ?? 0) - Visita.Productos.Where(l => l.ProductoId == productoId && l.DescuentaStock).Sum(l => l.Cantidad);

    public IEnumerable<(string Nombre, int Faltan)> QuedaranEnNegativo() => Visita.Productos
        .Where(l => l.DescuentaStock)
        .GroupBy(l => l.ProductoId)
        .Select(g => (Nombre: g.First().Nombre, Faltan: -Disponibles(g.Key)))
        .Where(x => x.Faltan > 0);

    public int UnidadesQueSalen => Visita.Productos.Where(l => l.DescuentaStock).Sum(l => l.Cantidad);

    /// <summary>Visitas cobradas antes de anotar lo usado en la visita: sus productos usados solo están en los movimientos de stock.</summary>
    public IReadOnlyList<MovimientoStock> UsadosAntiguos => Visita.Productos.Any(p => p.Incluido) ? [] : Usados ?? [];

    public static string Valor(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary estado, string campo, decimal guardado) =>
        estado.TryGetValue(campo, out var entrada) && entrada.AttemptedValue is { } escrito ? escrito : Formato.Importe(guardado);

    public static bool NoVale(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary estado, string campo) =>
        estado.TryGetValue(campo, out var entrada) && entrada.Errors.Count > 0;
}

public sealed record TicketModelo(Visita Visita, DatosNegocio Negocio, string? CodigoOpinion = null, Infraestructura.Impresion.ImpresoraTickets? Impresora = null)
{
    public bool ConImpresoraTermica => Impresora?.Configurada == true;

    public decimal TipoImpuesto => Visita.PorcentajeIva ?? Negocio.TipoImpuesto;

    public decimal Base => decimal.Round(Visita.Total / (1 + TipoImpuesto / 100m), 2, MidpointRounding.AwayFromZero);

    public decimal Cuota => Visita.Total - Base;
}
