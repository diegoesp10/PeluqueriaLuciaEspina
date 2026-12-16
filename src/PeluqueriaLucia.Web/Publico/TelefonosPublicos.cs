using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Application.Publico;
using PeluqueriaLucia.Domain.Publico;

namespace PeluqueriaLucia.Web.Publico;

public sealed record TelefonoPublico(string Numero, string Enlace)
{
    /// <summary>Con prefijo, para los datos estructurados de Google.</summary>
    public string Internacional => Numero.StartsWith('+') ? Numero : "+34 " + Numero;
}

/// <summary>Los de «Contacto de la web» o, si no hay, el de contenido-publico.json. 10 minutos en memoria; el panel los invalida.</summary>
public sealed class TelefonosPublicos(ContenidoService contenido, IOptions<ContenidoPublico> publico, IMemoryCache cache)
{
    private const string Clave = "telefonos-contacto";

    public async Task<IReadOnlyList<TelefonoPublico>> ListarAsync(CancellationToken ct = default) =>
        await cache.GetOrCreateAsync(Clave, async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var numeros = (await contenido.TelefonosAsync(ct)).Select(t => t.Numero).ToList();
            if (numeros.Count == 0 && !string.IsNullOrWhiteSpace(publico.Value.Telefono)) numeros.Add(publico.Value.Telefono.Trim());
            return (IReadOnlyList<TelefonoPublico>)numeros.Select(n => new TelefonoPublico(n, TelefonoContacto.Enlace(n))).ToList();
        }) ?? [];

    public void Invalidar() => cache.Remove(Clave);
}
