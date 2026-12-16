using System.Net;

namespace PeluqueriaLucia.Web.Seguridad;

public static class IpCliente
{
    public static string De(HttpContext contexto) => Direccion(contexto)?.ToString() ?? "desconocida";

    public static IPAddress? Direccion(HttpContext contexto) =>
        contexto.Connection.RemoteIpAddress is { IsIPv4MappedToIPv6: true } mapeada ? mapeada.MapToIPv4() : contexto.Connection.RemoteIpAddress;

    /// <summary>Límites, filtro del panel y registros ven al visitante, no al proxy. Ver <see cref="OpcionesSeguridad.CabeceraIpCliente"/>.</summary>
    public static IApplicationBuilder UseIpDeCabecera(this IApplicationBuilder app, string cabecera) =>
        app.Use((contexto, siguiente) =>
        {
            if (IPAddress.TryParse(contexto.Request.Headers[cabecera].ToString().Trim(), out var ip))
                contexto.Connection.RemoteIpAddress = ip;
            return siguiente(contexto);
        });
}
