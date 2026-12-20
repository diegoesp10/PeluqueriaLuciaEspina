using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using PeluqueriaLucia.Web.Infraestructura;
using PeluqueriaLucia.Web.Infraestructura.Impresion;

namespace PeluqueriaLucia.Web.Areas.Admin.Controllers;

public sealed class TicketsController(
    TicketsService tickets,
    TimeProvider reloj,
    IOptions<DatosNegocio> negocio,
    IWebHostEnvironment entorno) : AdminController
{
    private const string TipoPdf = "application/pdf";
    private const string Logo = "Img/Icono_bn.png";

    private DateOnly Hoy => DateOnly.FromDateTime(reloj.GetLocalNow().DateTime);

    [HttpGet]
    public async Task<IActionResult> Index(Periodo periodo = Periodo.Dia, DateOnly? fecha = null, int pagina = 1, CancellationToken ct = default)
    {
        var dia = fecha ?? Hoy;
        var filtro = PeriodoModelo.Filtro(periodo, dia);
        var listado = await tickets.ListarAsync(filtro, pagina, ct);
        return View(new TicketsIndiceModelo(periodo, dia, Hoy, listado, await tickets.ResumirAsync(filtro, ct)));
    }

    /// <summary>Todos los del periodo en un solo PDF.</summary>
    [HttpGet]
    public async Task<IActionResult> Descargar(Periodo periodo = Periodo.Dia, DateOnly? fecha = null, CancellationToken ct = default)
    {
        var dia = fecha ?? Hoy;
        var filtro = PeriodoModelo.Filtro(periodo, dia);
        var cobradas = await tickets.DelPeriodoAsync(filtro, ct);
        if (cobradas.Count == 0)
        {
            this.AvisarError($"No hay tickets que descargar ({filtro.Descripcion}).");
            return RedirectToAction(nameof(Index), new { periodo, fecha = dia.ToString("yyyy-MM-dd") });
        }

        await using var logo = AbrirLogo();
        var pdf = TicketPdf.Varios([.. cobradas.Select(v => new TicketModelo(v, negocio.Value))], $"Tickets · {filtro.Descripcion}", logo);
        return File(pdf, TipoPdf, $"Tickets {filtro.Descripcion.Replace('/', '-')}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Pdf(int id, CancellationToken ct)
    {
        var visita = await tickets.ObtenerAsync(id, ct);
        if (visita is null)
            return NotFound();

        await using var logo = AbrirLogo();
        return File(TicketPdf.Uno(new TicketModelo(visita, negocio.Value), logo), TipoPdf, $"Ticket {visita.Id} ({visita.Fecha:dd-MM-yyyy}).pdf");
    }

    private Stream? AbrirLogo() =>
        entorno.WebRootFileProvider.GetFileInfo(Logo) is { Exists: true, IsDirectory: false } archivo ? archivo.CreateReadStream() : null;
}
