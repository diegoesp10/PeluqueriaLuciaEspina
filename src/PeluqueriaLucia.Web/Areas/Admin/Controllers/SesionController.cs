using Microsoft.AspNetCore.Mvc;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Areas.Admin.Controllers;

/// <summary>Sondeo del panel abierto: Autenticacion no cuenta esta ruta como uso, así que no prolonga la sesión.</summary>
public sealed class SesionController : AdminController
{
    [HttpGet(Autenticacion.RutaEstado)]
    public IActionResult Estado() => Json(new { sesionId = SesionId });
}
