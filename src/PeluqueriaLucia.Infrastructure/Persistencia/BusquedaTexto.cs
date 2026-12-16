namespace PeluqueriaLucia.Infrastructure.Persistencia;

/// <summary>Cada palabra debe aparecer en algún campo; como en Modern_Spanish_CI_AS, las mayúsculas dan igual y las tildes cuentan.</summary>
internal static class BusquedaTexto
{
    /// <summary>Máximo de palabras que se tienen en cuenta: más no afinan y alargan la consulta.</summary>
    private const int MaximoPalabras = 6;

    public static IEnumerable<string> Palabras(string? texto) =>
        (texto ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length <= 100).Take(MaximoPalabras);

    /// <summary>«%palabra%» con los comodines de LIKE escapados (carácter de escape: \).</summary>
    public static string Patron(string palabra) =>
        $"%{palabra.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[")}%";
}
