using Microsoft.AspNetCore.Mvc;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Gastos;
using PeluqueriaLucia.Application.Productos;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using PeluqueriaLucia.Web.Infraestructura;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Areas.Admin.Controllers;

/// <summary>
/// Portada del panel: las cifras de hoy (con los gastos), los cobros y gastos del mes, los avisos y «Confirmación de
/// citas» (el correo al salón de cada cita que un cliente confirma en la web).
/// </summary>
public sealed class PanelController(VisitasService visitas, GastosService gastos, ProductosService productos, AvisosSalonService avisos, MonitorPeticiones monitor) : AdminController
{
    /// <summary>Ancla de la sección «Confirmación de citas», para volver a ella tras guardar.</summary>
    public const string AnclaConfirmaciones = "confirmacion-citas";

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await ModeloAsync(null, ct));

    /// <summary>Guarda el check «Confirmación de citas» y el correo al que van los avisos.</summary>
    [HttpPost]
    public async Task<IActionResult> Confirmaciones(AvisosConfirmacionesFormulario f, CancellationToken ct)
    {
        var resultado = await avisos.GuardarAsync(f.Activo, f.Correo, ct);
        if (!resultado.Exito)
        {
            ModelState.AgregarError(resultado.Error!);
            return View(nameof(Index), await ModeloAsync(f, ct));
        }
        var destino = AgendaService.NormalizarCorreo(f.Correo);
        if (!f.Activo)
            this.AvisarExito("Guardado. Ya no se enviarán correos de las citas confirmadas.");
        else if (avisos.CorreoConfigurado)
            this.AvisarExito($"Guardado. Cada cita que un cliente confirme en la web te llegará a {destino}.");
        else
            this.AvisarAdvertencia($"Guardado, pero el correo del servidor no está configurado: los avisos a {destino} esperarán hasta que lo esté.");
        return RedirectToAction(nameof(Index), null, null, AnclaConfirmaciones);
    }

    private async Task<PanelModelo> ModeloAsync(AvisosConfirmacionesFormulario? formulario, CancellationToken ct)
    {
        // El día del salón, aunque el servidor esté en otra zona
        var hoy = DateOnly.FromDateTime(gastos.Ahora);
        var dia = FiltroVisitas.Dia(hoy);
        var mes = FiltroVisitas.Mes(hoy.Year, hoy.Month);
        return new PanelModelo(hoy, await visitas.ResumirAsync(dia, ct), monitor.Resumen(), await productos.PorReponerAsync(5, ct),
            await gastos.ResumirAsync(dia, ct), await visitas.ResumirAsync(mes, ct), await gastos.ResumirAsync(mes, ct),
            await gastos.TotalesPorTipoAsync(mes, ct), await avisos.ConsultarAsync(ct), formulario);
    }
}
