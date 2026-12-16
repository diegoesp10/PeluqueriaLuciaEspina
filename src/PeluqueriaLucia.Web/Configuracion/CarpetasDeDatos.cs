using Microsoft.Extensions.Options;
using PeluqueriaLucia.Infrastructure.Almacenamiento;

namespace PeluqueriaLucia.Web.Configuracion;

/// <summary>
/// Carpeta de cada almacén de fotos: el ajuste «{Sección}:Carpeta» si existe; si no, en App Service Linux,
/// /home/data/{nombre}, que sobrevive a las publicaciones; si no, la carpeta local junto a la web.
/// </summary>
internal static class CarpetasDeDatos
{
    public const string RaizAppService = "/home/data";

    public static IServiceCollection AddCarpetasDeDatos(this IServiceCollection services, IWebHostEnvironment environment)
    {
        var raizWeb = environment.ContentRootPath;
        var enAppService = AppServiceAzure.EnLinux;

        Registrar<OpcionesImagenes>(OpcionesImagenes.Seccion, "imagenes", Path.Combine(environment.WebRootPath ?? "wwwroot", "imagenes"));
        Registrar<OpcionesFotosResenas>(OpcionesFotosResenas.Seccion, "resenas", "AlmacenResenas");
        Registrar<OpcionesFotosProductos>(OpcionesFotosProductos.Seccion, "productos", "AlmacenProductos");
        Registrar<OpcionesFotosSorteos>(OpcionesFotosSorteos.Seccion, "sorteos", "AlmacenSorteos");
        Registrar<OpcionesFotosGaleria>(OpcionesFotosGaleria.Seccion, "galeria", "AlmacenGaleria");
        return services;

        void Registrar<TOpciones>(string seccion, string nombre, string carpetaLocal) where TOpciones : class, IOpcionesCarpeta
        {
            services.PostConfigure<TOpciones>(o => o.Carpeta = Resolver(o.Carpeta, raizWeb, nombre, carpetaLocal, enAppService));
            services.AddSingleton(sp => new CarpetaDeDatos(seccion, sp.GetRequiredService<IOptions<TOpciones>>().Value.Carpeta));
        }
    }

    public static string Resolver(string? configurada, string raizWeb, string nombre, string carpetaLocal, bool enAppServiceLinux) =>
        !string.IsNullOrWhiteSpace(configurada) ? Path.GetFullPath(configurada, raizWeb)
        : enAppServiceLinux ? $"{RaizAppService}/{nombre}"
        : Path.GetFullPath(carpetaLocal, raizWeb);

    /// <summary>Fuera de desarrollo, avisa de las carpetas que quedan dentro del sitio: una publicación puede borrarlas.</summary>
    public static void AvisarSiQuedanDentroDelSitio(WebApplication app)
    {
        if (app.Environment.IsDevelopment())
            return;

        foreach (var carpeta in app.Services.GetServices<CarpetaDeDatos>().Where(c => EstaDentroDe(c.Ruta, app.Environment.ContentRootPath)))
            app.Logger.LogWarning("Las fotos de «{Seccion}» se guardan en {Carpeta}, dentro del sitio publicado, y una publicación puede borrarlas. Configura «{Seccion}:Carpeta» con una carpeta fuera del sitio (ver docs/AZURE.md).",
                carpeta.Seccion, carpeta.Ruta, carpeta.Seccion);
    }

    public static bool EstaDentroDe(string carpeta, string sitio)
    {
        var comparacion = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var raiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sitio));
        var ruta = Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpeta));
        return ruta.Equals(raiz, comparacion) || ruta.StartsWith(raiz + Path.DirectorySeparatorChar, comparacion);
    }
}

internal sealed record CarpetaDeDatos(string Seccion, string Ruta);
