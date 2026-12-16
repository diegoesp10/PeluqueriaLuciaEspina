namespace PeluqueriaLucia.Web.Seguridad;

public sealed class OpcionesSeguridad
{
    public const string Seccion = "Seguridad";

    /// <summary>HTTPS, HSTS y cookie del panel solo cifrada. Imprescindible en internet; false solo en un equipo local sin certificado.</summary>
    public bool RequerirHttps { get; set; } = true;

    public string[] ProxiesConfiables { get; set; } = [];

    /// <summary>
    /// IP real que añade el proxy (p. ej. «CF-Connecting-IP»). Solo si la web no es accesible sin pasar por él (en Azure,
    /// restricciones de acceso a las IPs de Cloudflare); si no, cualquiera podría falsearla.
    /// </summary>
    public string? CabeceraIpCliente { get; set; }

    /// <summary>IPs o redes CIDR («192.168.1.0/24») que pueden abrir el panel; vacío, cualquiera. Las demás reciben 404.</summary>
    public string[] RedesPermitidasPanel { get; set; } = [];

    public LimitesPeticiones Limites { get; set; } = new();
}

public sealed class LimitesPeticiones
{
    public int PublicoPorMinuto { get; set; } = 120;

    public int PanelPorMinuto { get; set; } = 400;

    /// <summary>Además, la cuenta se bloquea tras 5 contraseñas incorrectas.</summary>
    public int AccesoPorCuartoDeHora { get; set; } = 10;

    public int TotalPorMinuto { get; set; } = 1500;
}
