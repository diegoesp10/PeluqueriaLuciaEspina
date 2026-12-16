using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;

namespace PeluqueriaLucia.Domain.Visitas;

public sealed record ProductoPedido(Producto Producto, int Cantidad, decimal? PrecioUnitario = null, UsoProducto Uso = UsoProducto.Venta);

/// <summary>Guarda referencia, nombre y precio del momento: cambiar o archivar el producto no altera tickets, totales ni exportaciones anteriores.</summary>
public sealed class LineaProductoVisita
{
    public const int CantidadMaxima = 99;

    private LineaProductoVisita()
    {
    }

    public int Id { get; private set; }

    public int VisitaId { get; private set; }

    public int ProductoId { get; private set; }

    public string Referencia { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Impuestos incluidos.</summary>
    public decimal PrecioUnitario { get; private set; }

    public int Cantidad { get; private set; }

    /// <summary>Se guarda para que los resúmenes se calculen en la base de datos.</summary>
    public decimal Importe { get; private set; }

    public UsoProducto Uso { get; private set; }

    public bool Incluido => Uso != UsoProducto.Venta;

    public bool DescuentaStock => Uso != UsoProducto.ServicioEnUso;

    internal static LineaProductoVisita Desde(Producto producto, int cantidad, decimal? precio, UsoProducto uso = UsoProducto.Venta)
    {
        if (!Enum.IsDefined(uso))
            throw new ReglaDeNegocioException($"Indica si «{producto.Nombre}» se vende o se ha usado en el servicio.", "Productos");
        // Lo usado en el servicio va incluido en él: sale en la visita y en el ticket, pero a 0,00 €
        var unitario = uso == UsoProducto.Venta ? PrecioValido(precio ?? producto.PrecioVenta, producto.Nombre) : 0;
        ComprobarCantidad(cantidad, producto.Nombre);
        return new()
        {
            ProductoId = producto.Id,
            Referencia = producto.Referencia,
            Nombre = producto.Nombre,
            Uso = uso,
            PrecioUnitario = unitario,
            Cantidad = cantidad,
            Importe = unitario * cantidad,
        };
    }

    internal void CambiarPrecio(decimal precio)
    {
        if (Incluido)
            throw new ReglaDeNegocioException($"«{Nombre}» va incluido en el servicio: no se cobra.", "Productos");
        PrecioUnitario = PrecioValido(precio, Nombre);
        Importe = PrecioUnitario * Cantidad;
    }

    internal static decimal PrecioValido(decimal precio, string nombre)
    {
        var unitario = decimal.Round(precio, 2, MidpointRounding.AwayFromZero);
        if (unitario is <= 0 or > Producto.PrecioMaximo)
            throw new ReglaDeNegocioException($"Indica un precio entre 0,01 y 9.999,99 € para «{nombre}».", "Productos");
        return unitario;
    }

    internal void Sumar(int cantidad)
    {
        ComprobarCantidad(Cantidad + cantidad, Nombre);
        Cantidad += cantidad;
        Importe = PrecioUnitario * Cantidad;
    }

    private static void ComprobarCantidad(int cantidad, string nombre)
    {
        if (cantidad is < 1 or > CantidadMaxima)
            throw new ReglaDeNegocioException($"Indica entre 1 y {CantidadMaxima} unidades de «{nombre}».", "Productos");
    }
}
