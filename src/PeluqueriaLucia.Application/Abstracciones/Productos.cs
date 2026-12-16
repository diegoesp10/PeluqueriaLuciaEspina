using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Productos;
using PeluqueriaLucia.Domain.Productos;

namespace PeluqueriaLucia.Application.Abstracciones;

public interface IProductoRepositorio
{
    Task<Producto?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Producto>> ObtenerVariosAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    Task<Pagina<Producto>> BuscarAsync(FiltroProductos filtro, int pagina, int tamano, CancellationToken ct = default);

    Task<IReadOnlyList<Producto>> ListarActivosAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Producto>> PorReponerAsync(int maximo, CancellationToken ct = default);

    Task<ResumenInventario> ResumirAsync(CancellationToken ct = default);

    Task<IReadOnlyList<string>> MarcasAsync(CancellationToken ct = default);

    Task<IReadOnlyList<CategoriaProducto>> CategoriasAsync(bool incluirEliminadas, CancellationToken ct = default);

    Task<IReadOnlyList<ResumenCategoria>> ResumenCategoriasAsync(CancellationToken ct = default);

    Task<CategoriaProducto?> CategoriaAsync(int id, CancellationToken ct = default);

    Task<CategoriaProducto?> CategoriaActivaPorNombreAsync(string nombre, int? excluirId, CancellationToken ct = default);

    Task<IReadOnlyList<Producto>> ProductosDeCategoriaAsync(int categoriaId, CancellationToken ct = default);

    void AgregarCategoria(CategoriaProducto categoria);

    Task<bool> ExisteReferenciaAsync(string referencia, int? excluirId, CancellationToken ct = default);

    Task<bool> ExisteCodigoBarrasAsync(string codigo, int? excluirId, CancellationToken ct = default);

    Task<bool> TieneVentasAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<MovimientoStock>> UsadosEnVisitaAsync(int visitaId, CancellationToken ct = default);

    Task<Pagina<MovimientoStock>> MovimientosAsync(int productoId, int pagina, int tamano, CancellationToken ct = default);

    Task<IReadOnlyList<CosteProducto>> CostesAsync(int productoId, CancellationToken ct = default);

    /// <summary>Fecha desde la que vale el coste más reciente; null si no hay ninguno.</summary>
    Task<DateOnly?> UltimoCosteAsync(int productoId, CancellationToken ct = default);

    void Agregar(Producto producto);

    void AgregarMovimientos(IEnumerable<MovimientoStock> movimientos);

    void AgregarCoste(CosteProducto coste);

    /// <summary>También borra sus fotos y su historial de stock.</summary>
    void Eliminar(Producto producto);
}

/// <summary>Carpeta privada: no se sirven como ficheros estáticos.</summary>
public interface IFotosProductos
{
    public const long TamanoMaximo = 10 * 1024 * 1024;

    /// <summary>Comprueba que sea una foto de verdad, la endereza, la reduce y le quita los metadatos (GPS…).</summary>
    Task<Resultado<Guid>> GuardarAsync(Stream contenido, CancellationToken ct = default);

    string? RutaFisica(Guid id, bool miniatura);

    void Eliminar(Guid id);
}
