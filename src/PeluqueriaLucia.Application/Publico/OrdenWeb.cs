using PeluqueriaLucia.Application.Abstracciones;

namespace PeluqueriaLucia.Application.Publico;

/// <summary>Lo nuevo entra al final y tras cada movimiento se renumera todo (1, 2, 3…), sin huecos ni repetidos.</summary>
public static class OrdenWeb
{
    public static async Task<int> SiguienteAsync(IServicioRepositorio servicios, int categoriaId, CancellationToken ct) =>
        (await servicios.ListarAsync(null, true, ct)).Where(s => s.CategoriaPublicaId == categoriaId)
            .Select(s => s.OrdenPublico).DefaultIfEmpty(0).Max() + 1;

    /// <summary><paramref name="desplazamiento"/>: -1 sube, +1 baja. En un extremo no cambia nada.</summary>
    public static List<T> Mover<T>(IEnumerable<T> ordenados, Func<T, int> clave, int id, int desplazamiento)
    {
        var lista = ordenados.ToList();
        var actual = lista.FindIndex(x => clave(x) == id);
        var destino = actual + Math.Sign(desplazamiento);
        if (actual < 0 || destino < 0 || destino >= lista.Count) return lista;
        (lista[actual], lista[destino]) = (lista[destino], lista[actual]);
        return lista;
    }
}
