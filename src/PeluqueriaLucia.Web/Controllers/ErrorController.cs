using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PeluqueriaLucia.Web.Models;

namespace PeluqueriaLucia.Web.Controllers;

/// <summary>Sin verbo HTTP fijo: se ejecuta en lugar de la petición que falló, sea cual sea su método.</summary>
[IgnoreAntiforgeryToken]
[Microsoft.AspNetCore.RateLimiting.DisableRateLimiting]
[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ErrorController(ILogger<ErrorController> logger) : Controller
{
    [Route("error")]
    public IActionResult Index()
    {
        var fallo = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        if (fallo is not null)
            logger.LogError(fallo.Error, "Error no controlado en {Ruta}", fallo.Path);

        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("Error", new ErrorModelo(500, Activity.Current?.Id ?? HttpContext.TraceIdentifier));
    }

    /// <summary>Sin reejecución, responde con el código que muestra para que los buscadores no la tomen por buena.</summary>
    [Route("error/{codigo:int}")]
    public IActionResult Codigo(int codigo)
    {
        if (codigo is < 400 or > 599) codigo = StatusCodes.Status404NotFound;
        if (Response.StatusCode == StatusCodes.Status200OK) Response.StatusCode = codigo;
        return View("Error", new ErrorModelo(codigo, Activity.Current?.Id ?? HttpContext.TraceIdentifier));
    }
}
