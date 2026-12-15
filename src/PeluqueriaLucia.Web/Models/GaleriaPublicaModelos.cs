using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;

namespace PeluqueriaLucia.Web.Models;

/// <summary>La galería de la web: una página de trabajos publicados, todos o solo los de antes y después.</summary>
public sealed record GaleriaPublicaModelo(Pagina<TrabajoPublico> Trabajos, bool SoloPasarela)
{
    /// <summary>Valor de «?ver=» para enseñar solo la pasarela.</summary>
    public const string VerPasarela = "pasarela";

    /// <summary>
    /// Ancho que ocupa cada foto según la pantalla (una, dos o tres columnas): el navegador elige con él el tamaño que
    /// descarga de <c>srcset</c>.
    /// </summary>
    public const string Tamanos = "(max-width: 650px) 92vw, (max-width: 1100px) 46vw, 31vw";
}

/// <summary>Una foto del visor de la web, en JSON para el script (galeria.js).</summary>
public sealed record FotoVisor(string Src, string SrcSet, string Grande, int Ancho, int Alto, string Texto);

/// <summary>Direcciones de las fotos públicas, siempre sin el prefijo de idioma (la misma foto, una sola entrada en caché).</summary>
public static class FotosGaleriaWeb
{
    public static string Url(HttpContext contexto, Guid id, TamanoFoto tamano) =>
        Publico.Idioma.SinIdioma(contexto, $"/galeria/foto/{id:N}?tamano={tamano}");

    /// <summary>Los tres tamaños con su ancho real; si la foto es pequeña y dos coinciden, solo el primero.</summary>
    public static string SrcSet(HttpContext contexto, FotoPublica foto) => string.Join(", ", Enum.GetValues<TamanoFoto>()
        .Select(t => (Tamano: t, Ancho: LadosFoto.Ancho(foto.Ancho, foto.Alto, t)))
        .DistinctBy(t => t.Ancho)
        .Select(t => $"{Url(contexto, foto.Id, t.Tamano)} {t.Ancho}w"));
}
