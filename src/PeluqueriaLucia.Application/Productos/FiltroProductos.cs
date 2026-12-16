using PeluqueriaLucia.Domain.Productos;

namespace PeluqueriaLucia.Application.Productos;

public enum EstadoInventario
{
    Activos,

    /// <summary>Activos que hay que reponer: agotados o con el stock mínimo o menos.</summary>
    PorReponer,

    Archivados,

    Todos,
}

public sealed record FiltroProductos(string? Texto = null, EstadoInventario Estado = EstadoInventario.Activos, int? CategoriaId = null);

/// <summary>Si <paramref name="Nueva"/> coincide con una categoría activa se usa esa; si no, se crea al guardar.</summary>
public sealed record CategoriaElegida(int? Id, string? Nueva = null);

/// <summary>Archivados: productos archivados al eliminarla, que vuelven a la venta si se recupera.</summary>
public sealed record ResumenCategoria(CategoriaProducto Categoria, int Productos, int Unidades, int Archivados, int UnidadesArchivadas);

/// <summary>El stock negativo cuenta como agotado y no resta unidades ni valor; los productos sin coste no suman a ValorCoste.</summary>
public sealed record ResumenInventario(int Productos, int Unidades, int BajoStock, int Agotados, decimal ValorVenta, decimal ValorCoste)
{
    public static ResumenInventario Vacio { get; } = new(0, 0, 0, 0, 0, 0);

    public int PorReponer => BajoStock + Agotados;
}

public sealed record CambioCategoria(string Nombre, int Productos);

public sealed record DatosProducto(FichaProducto Ficha, CategoriaElegida Categoria, int StockInicial = 0);

/// <summary>Las nuevas se añaden al final; la principal puede ser una existente.</summary>
public sealed record CambiosFotos(IReadOnlyList<Abstracciones.ArchivoImagen> Nuevas, IReadOnlyCollection<Guid> Quitar, Guid? Principal = null)
{
    public static CambiosFotos Ninguno { get; } = new([], []);
}

public enum MovimientoManual
{
    Entrada,

    UsoInterno,

    /// <summary>El stock pasa a ser la cantidad contada.</summary>
    Recuento,
}
