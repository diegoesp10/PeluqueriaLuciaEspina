using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Domain.Productos;

/// <summary>Eliminarla es un borrado lógico: sus productos quedan archivados con su stock y vuelven a la venta al recuperarla.</summary>
public sealed class CategoriaProducto
{
    public const int LongitudNombre = 60;

    private CategoriaProducto()
    {
    }

    public int Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public bool Activa { get; private set; } = true;

    public DateTime CreadaEn { get; private set; }

    public DateTime? EliminadaEn { get; private set; }

    public static CategoriaProducto Crear(string? nombre, DateTime ahora)
    {
        var categoria = new CategoriaProducto { CreadaEn = ahora, Activa = true };
        categoria.Renombrar(nombre);
        return categoria;
    }

    public void Renombrar(string? nombre) =>
        Nombre = Texto.Obligatorio(nombre, LongitudNombre, "El nombre de la categoría", nameof(Nombre));

    public int Eliminar(IReadOnlyCollection<Producto> productos, DateTime ahora)
    {
        if (!Activa)
            throw new ReglaDeNegocioException($"La categoría «{Nombre}» ya estaba eliminada.");
        var suyos = productos.Where(p => p.CategoriaId == Id && p.Activo).ToList();
        suyos.ForEach(p => p.ArchivarPorCategoria(ahora));
        Activa = false;
        EliminadaEn = ahora;
        return suyos.Count;
    }

    public int Recuperar(IReadOnlyCollection<Producto> productos, DateTime ahora)
    {
        if (Activa)
            throw new ReglaDeNegocioException($"La categoría «{Nombre}» no está eliminada.");
        Activa = true;
        EliminadaEn = null;
        var archivados = productos.Where(p => p.CategoriaId == Id && p.ArchivadoConCategoria).ToList();
        archivados.ForEach(p => p.Reactivar(ahora));
        return archivados.Count;
    }
}
