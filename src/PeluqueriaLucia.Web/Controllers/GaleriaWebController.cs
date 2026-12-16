using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using PeluqueriaLucia.Application.Galeria;
using PeluqueriaLucia.Web.Models;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Controllers;

/// <summary>Solo recibe <see cref="TrabajoPublico"/>: ni nombres, ni identificadores, ni notas. «Galeria» chocaría con el panel.</summary>
[AllowAnonymous]
[EnableRateLimiting(LimitesDePeticiones.Publico)]
public sealed class GaleriaWebController(GaleriaService galeria) : Controller
{
    /// <summary>Corto a propósito: si el salón retira una foto, deja de servirse pronto.</summary>
    private const int SegundosCache = 3600;

    [HttpGet("/galeria")]
    public async Task<IActionResult> Index(string? ver, int pagina = 1, CancellationToken ct = default)
    {
        var soloPasarela = string.Equals(ver, GaleriaPublicaModelo.VerPasarela, StringComparison.OrdinalIgnoreCase);
        var trabajos = await galeria.PublicosAsync(soloPasarela, pagina, ct);
        return pagina > trabajos.TotalPaginas ? NotFound() : View(new GaleriaPublicaModelo(trabajos, soloPasarela));
    }

    /// <summary>Cualquier foto no publicada da 404 aunque se conozca su id; no lleva metadatos porque se recodificó al subirla.</summary>
    [HttpGet("/galeria/foto/{id:guid}")]
    [EnableRateLimiting(LimitesDePeticiones.FotosGaleria)]
    public async Task<IActionResult> Foto(Guid id, TamanoFoto tamano = TamanoFoto.Media, CancellationToken ct = default)
    {
        if (await galeria.RutaFotoPublicaAsync(id, tamano, ct) is not { } ruta)
            return NotFound();
        Response.Headers.CacheControl = $"public, max-age={SegundosCache}";
        // El contenido de un identificador no cambia nunca: la etiqueta permite contestar 304 sin volver a enviarlo
        return PhysicalFile(ruta, "image/jpeg", System.IO.File.GetLastWriteTimeUtc(ruta), new EntityTagHeaderValue($"\"{id:N}-{tamano}\""));
    }
}
