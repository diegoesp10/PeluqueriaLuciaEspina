using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PeluqueriaLucia.Application.Sorteos;
using PeluqueriaLucia.Web.Publico;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Controllers;

/// <summary>Los sorteos anunciados y la disponibilidad de sus papeletas, sin datos personales.</summary>
[AllowAnonymous]
[EnableRateLimiting(LimitesDePeticiones.Publico)]
public sealed class SorteosWebController(SorteosPublicos anuncios, SorteosService sorteos) : Controller
{
    [HttpGet("/sorteos")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await anuncios.ListarAsync(ct));

    [HttpGet("/sorteos/{anuncioId:int}/tablero")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Tablero(int anuncioId, CancellationToken ct, int pagina = 1)
    {
        if (!ModelState.IsValid)
            return NotFound();
        var tablero = await sorteos.TableroAnunciadoAsync(anuncioId, pagina, ct);
        return tablero is not null && pagina <= tablero.Paginas ? View(tablero) : NotFound();
    }

    [HttpGet("/sorteos/{anuncioId:int}/foto/{fotoId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Foto(int anuncioId, Guid fotoId, CancellationToken ct) =>
        await sorteos.RutaFotoAnunciadaAsync(anuncioId, fotoId, ct) is { } ruta ? PhysicalFile(ruta, "image/jpeg") : NotFound();
}
