using System.Globalization;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Visitas;

/// <summary>Desde y Hasta, días incluidos.</summary>
public sealed record FiltroVisitas(DateOnly? Desde, DateOnly? Hasta, int? ClienteId = null, bool SoloCobradas = false)
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    public static FiltroVisitas Todo { get; } = new(null, null);

    public static FiltroVisitas Dia(DateOnly dia) => new(dia, dia);

    public static FiltroVisitas Mes(int anio, int mes)
    {
        var primero = new DateOnly(anio, mes, 1);
        return new(primero, new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes)));
    }

    public static FiltroVisitas Anio(int anio) => new(new DateOnly(anio, 1, 1), new DateOnly(anio, 12, 31));

    public static FiltroVisitas DeCliente(int clienteId) => new(null, null, clienteId);

    public DateTime? Inicio => Desde?.ToDateTime(TimeOnly.MinValue);

    public DateTime? FinExcluido => Hasta is { } hasta && hasta < DateOnly.MaxValue ? hasta.AddDays(1).ToDateTime(TimeOnly.MinValue) : null;

    public string Descripcion => (Desde, Hasta) switch
    {
        (null, null) => "todas las fechas",
        ({ } d, { } h) when d == h => d.ToString("dd/MM/yyyy", Espanol),
        ({ } d, { } h) when d.Month == 1 && d.Day == 1 && h == new DateOnly(d.Year, 12, 31) => $"año {d.Year}",
        ({ } d, { } h) when d.Day == 1 && h == new DateOnly(d.Year, d.Month, DateTime.DaysInMonth(d.Year, d.Month)) => d.ToString("MMMM 'de' yyyy", Espanol),
        ({ } d, { } h) => $"del {d:dd/MM/yyyy} al {h:dd/MM/yyyy}",
        ({ } d, null) => $"desde el {d:dd/MM/yyyy}",
        (null, { } h) => $"hasta el {h:dd/MM/yyyy}",
    };
}

/// <summary>Facturado y cobrado incluyen servicios y productos; Productos son unidades vendidas, sin lo usado en el servicio.</summary>
public sealed record ResumenVisitas(
    int Visitas,
    int Servicios,
    decimal Facturado,
    decimal Cobrado,
    decimal Efectivo,
    decimal Tarjeta,
    int Productos = 0)
{
    public static ResumenVisitas Vacio { get; } = new(0, 0, 0, 0, 0, 0);

    public decimal Pendiente => Facturado - Cobrado;
}

/// <summary>Una visita (un cobro) o un gasto (un pago).</summary>
public sealed record Apunte
{
    private Apunte(Visita? visita, Domain.Gastos.Gasto? gasto)
    {
        Visita = visita;
        Gasto = gasto;
    }

    public Visita? Visita { get; }

    public Domain.Gastos.Gasto? Gasto { get; }

    public DateTime Fecha => Visita?.Fecha ?? Gasto!.Fecha;

    public static Apunte De(Visita visita) => new(visita ?? throw new ArgumentNullException(nameof(visita)), null);

    public static Apunte De(Domain.Gastos.Gasto gasto) => new(null, gasto ?? throw new ArgumentNullException(nameof(gasto)));
}

/// <summary><paramref name="ConBono"/>: los servicios elegidos que se pagan con un bono del cliente.</summary>
public sealed record NuevaVisita(int ClienteId, DateTime Fecha, Domain.Visitas.FormaPago FormaPago, IReadOnlyCollection<int> ServicioIds, IReadOnlyDictionary<int,decimal>? Precios = null, IReadOnlyList<ProductoNuevaVisita>? Productos = null,
    IReadOnlyCollection<int>? ConBono = null);

/// <summary>Sin precio, el de venta de la ficha; las usadas en el servicio van incluidas, a 0,00 €.</summary>
public sealed record ProductoNuevaVisita(int ProductoId, int Cantidad, decimal? PrecioUnitario = null, Domain.Visitas.UsoProducto Uso = Domain.Visitas.UsoProducto.Venta);

/// <summary>Por número de línea: el precio de cada servicio y el de cada unidad de producto vendido.</summary>
public sealed record PreciosVisita(IReadOnlyDictionary<int, decimal> Servicios, IReadOnlyDictionary<int, decimal> Productos);
