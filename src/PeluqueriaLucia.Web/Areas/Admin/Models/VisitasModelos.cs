using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed record VisitasIndiceModelo(Periodo Periodo, DateOnly Fecha, DateOnly Hoy, Pagina<Apunte> Pagina, ResumenVisitas Resumen,
    IReadOnlyList<ReservaCita>? PorCobrar = null, PeluqueriaLucia.Application.Gastos.ResumenGastos? Pagos = null)
    : PeriodoModelo(Periodo, Fecha, Hoy)
{
    public IReadOnlyList<ReservaCita> CitasPorCobrar => PorCobrar ?? [];

    public PeluqueriaLucia.Application.Gastos.ResumenGastos Gastos => Pagos ?? PeluqueriaLucia.Application.Gastos.ResumenGastos.Vacio;

    public string TituloLista =>
        $"{Resumen.Visitas} {(Resumen.Visitas == 1 ? "visita" : "visitas")}" + (Gastos.Gastos > 0 ? $" · {Gastos.Gastos} {(Gastos.Gastos == 1 ? "gasto" : "gastos")}" : "");

    public override string TextoVacio => Periodo switch
    {
        Periodo.Dia when Fecha == Hoy => "Todavía no hay visitas hoy",
        Periodo.Dia => "No hubo visitas este día",
        Periodo.Mes => "No hay visitas este mes",
        Periodo.Anio => "No hay visitas este año",
        _ => "Aún no hay visitas registradas",
    };

    protected override string TituloTodo => "Todas las visitas";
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

    /// <summary>De los servicios elegidos, los que se pagan con un bono del cliente.</summary>
    public List<int> ConBono { get; set; } = [];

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

public sealed record NuevaVisitaModelo(NuevaVisitaFormulario Formulario, Cliente? Cliente, IReadOnlyList<Servicio> Servicios, IReadOnlyList<Producto> Productos,
    BonosVisitaModelo Bonos);

/// <summary>Con <paramref name="VisitaId"/>, «Descontar» gasta el bono en esa visita; sin él, lo marca para gastarlo al guardar la nueva.</summary>
public sealed record BonosVisitaModelo(IReadOnlyList<ResumenBono> Bonos, IReadOnlySet<int> Ofrecidos, IReadOnlyCollection<int> Marcados, int? VisitaId = null)
{
    public IReadOnlyList<ResumenBono> Activos { get; } = Bonos.Where(b => b.Activo).ToList();

    public bool SeGastaAhora(ResumenBono bono, int servicioId) => ReferenceEquals(Activos.ParaPagar(servicioId), bono);
}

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
    IReadOnlyList<ResumenBono>? Bonos = null)
{
    private IReadOnlyList<ResumenBono> BonosCliente => Bonos ?? [];

    public int QuedanEnBonos => BonosCliente.Sum(b => b.Quedan);

    public BonosVisitaModelo BonosActivos => new(BonosCliente, Servicios.Select(s => s.Id).ToHashSet(), [], Visita.Id);

    public ResumenBono? BonoDe(LineaVisita linea) =>
        linea.BonoClienteId is { } id ? BonosCliente.FirstOrDefault(b => b.Bono.Id == id) : null;

    public ResumenBono? BonoParaPagar(LineaVisita linea) => linea.ConBono ? null : BonosCliente.ParaPagar(linea.ServicioId);

    public ResumenBono? BonoVendido(LineaVisita linea) =>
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

    /// <summary>La lista de tickets desde la que se abrió, para volver a ella.</summary>
    public string? Volver { get; init; }
}
