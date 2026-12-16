namespace PeluqueriaLucia.Web.Configuracion;

internal static class AppServiceAzure
{
    /// <summary>App Service define WEBSITE_SITE_NAME en todas sus aplicaciones.</summary>
    public static bool Detectado => Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME") is { Length: > 0 };

    public static bool EnLinux => Detectado && OperatingSystem.IsLinux();
}
