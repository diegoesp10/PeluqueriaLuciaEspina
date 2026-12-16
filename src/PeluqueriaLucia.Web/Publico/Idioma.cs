using System.Globalization;

namespace PeluqueriaLucia.Web.Publico;

/// <summary>El inglés va bajo <c>/en</c>, que pasa a <c>PathBase</c>: los enlaces de MVC lo conservan solos. El panel, solo en español.</summary>
public static class Idioma
{
    public const string Espanol = "es";
    public const string Ingles = "en";

    public const string Parametro = "language";

    public static readonly CultureInfo CulturaEspanol = CultureInfo.GetCultureInfo("es-ES");
    public static readonly CultureInfo CulturaIngles = CultureInfo.GetCultureInfo("en-GB");

    private const string Clave = "idioma";
    private const string ClaveBase = "idioma-base";
    private const string Prefijo = "/en";

    public static string Actual(HttpContext contexto) => contexto.Items[Clave] as string ?? Espanol;

    public static bool EsIngles(HttpContext contexto) => Actual(contexto) == Ingles;

    public static string UrlEn(HttpContext contexto, string idioma)
    {
        var raiz = contexto.Items[ClaveBase] as string ?? contexto.Request.PathBase.Value ?? string.Empty;
        var ruta = contexto.Request.Path.Value is { Length: > 1 } p ? p : "/";
        return raiz + (idioma == Ingles ? Prefijo : string.Empty) + ruta + contexto.Request.QueryString;
    }

    public static string SinIdioma(HttpContext contexto, string ruta) =>
        (contexto.Items[ClaveBase] as string ?? contexto.Request.PathBase.Value ?? string.Empty) + ruta;

    public static NumberFormatInfo FormatoEuros(HttpContext contexto)
    {
        if (!EsIngles(contexto)) return CulturaEspanol.NumberFormat;
        var formato = (NumberFormatInfo)CulturaIngles.NumberFormat.Clone();
        formato.CurrencySymbol = "€";
        return formato;
    }

    public static IApplicationBuilder UsePrefijoDeIdioma(this IApplicationBuilder app) =>
        app.Use((contexto, siguiente) =>
        {
            contexto.Items[ClaveBase] = contexto.Request.PathBase.Value ?? string.Empty;
            if (contexto.Request.Path.StartsWithSegments(Prefijo, StringComparison.OrdinalIgnoreCase, out var resto))
            {
                // El panel no tiene versión en inglés y su cookie está limitada a /admin
                if (resto.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase))
                {
                    contexto.Response.StatusCode = StatusCodes.Status404NotFound;
                    return Task.CompletedTask;
                }

                contexto.Items[Clave] = Ingles;
                contexto.Request.PathBase = contexto.Request.PathBase.Add(Prefijo);
                contexto.Request.Path = resto.HasValue ? resto : "/";
            }
            else
            {
                contexto.Items[Clave] = Espanol;
            }

            return siguiente(contexto);
        });
}
