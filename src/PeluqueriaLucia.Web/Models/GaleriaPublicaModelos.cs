using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;

namespace PeluqueriaLucia.Web.Models;

public sealed record GaleriaPublicaModelo(Pagina<TrabajoPublico> Trabajos, bool SoloPasarela)
{
    public const string VerPasarela = "pasarela";

    /// <summary>Atributo <c>sizes</c> (una, dos o tres columnas según la pantalla): con él el navegador elige la foto de <c>srcset</c>.</summary>
    public const string Tamanos = "(max-width: 650px) 92vw, (max-width: 1100px) 46vw, 31vw";
}

public sealed record FotoVisor(string Src, string SrcSet, string Grande, int Ancho, int Alto, string Texto);

/// <summary>Siempre sin el prefijo de idioma: la misma foto, una sola entrada en caché.</summary>
public static class FotosGaleriaWeb
{
    public static string Url(HttpContext contexto, Guid id, TamanoFoto tamano) =>
        Publico.Idioma.SinIdioma(contexto, $"/galeria/foto/{id:N}?tamano={tamano}");

    public static string SrcSet(HttpContext contexto, FotoPublica foto) => string.Join(", ", Enum.GetValues<TamanoFoto>()
        .Select(t => (Tamano: t, Ancho: LadosFoto.Ancho(foto.Ancho, foto.Alto, t)))
        .DistinctBy(t => t.Ancho)
        .Select(t => $"{Url(contexto, foto.Id, t.Tamano)} {t.Ancho}w"));
}
