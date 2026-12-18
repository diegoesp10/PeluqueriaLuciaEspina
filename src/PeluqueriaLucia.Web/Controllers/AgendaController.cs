using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Web.Models;
using PeluqueriaLucia.Web.Publico;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Controllers;

[AllowAnonymous, EnableRateLimiting(LimitesDePeticiones.Publico), ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public sealed class AgendaController(IAgendaService agenda, IComunicacionesCitas comunicaciones, ClientesAgendaService clientes, BonosService bonos, Textos textos) : Controller
{
    /// <summary>Solo el navegador que acaba de pedir la cita ve a dónde irá el aviso de confirmación.</summary>
    private const string CitaPorConfirmar = "cita-por-confirmar";

    [HttpGet("/citas")]
    public async Task<IActionResult> Index(DateOnly? dia, int? servicioId, string? otro, string? para, CancellationToken ct)
    {
        // «otro» es el servicio o la consulta que el cliente escribe cuando no está en la lista; «para» (para quién es la cita)
        // filtra la lista y es el sexo de la reserva
        var texto = servicioId is null && !string.IsNullOrWhiteSpace(otro) ? otro.Trim() : null;
        var dias = await agenda.DiasConHuecoAsync(servicioId, ct);
        // Sin día elegido, el primero con hueco
        var elegido = dia is { } d && Reservable(d) ? d : dias.Count > 0 ? dias.Min() : agenda.Hoy;
        return View(await PaginaAsync(new ReservaFormulario { Dia = elegido, ServicioId = servicioId,
            ServicioOtro = texto?.Length > AgendaService.LongitudServicioOtro ? texto[..AgendaService.LongitudServicioOtro] : texto,
            Para = para is "Hombre" or "Mujer" or "Otro" ? para : null,
            Sexo = para switch { "Hombre" => PeluqueriaLucia.Domain.Comun.Sexo.Hombre, "Mujer" => PeluqueriaLucia.Domain.Comun.Sexo.Mujer, "Otro" => PeluqueriaLucia.Domain.Comun.Sexo.Otro, _ => null } }, dias, ct));
    }
    [HttpGet("/citas/disponibilidad")]
    public async Task<IActionResult> Disponibilidad(DateOnly dia, int? servicioId, CancellationToken ct) => Json(await agenda.DisponibilidadAsync(Limitar(dia), servicioId, ct));
    [HttpPost("/citas"), EnableRateLimiting(LimitesDePeticiones.Reservas), RequestSizeLimit(16384)]
    public async Task<IActionResult> Index([Bind(Prefix="Formulario")] ReservaFormulario formulario, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(formulario.Web)) return BadRequest();
        if (!Reservable(formulario.Dia)) ModelState.AddModelError("Formulario.Dia", textos["Selecciona un día dentro de los próximos 90 días."]);
        if (ModelState.IsValid)
        {
            var r = await agenda.SolicitarAsync(new(formulario.SolicitudId, formulario.Dia, formulario.Hora!.Value, formulario.Telefono, formulario.Nombre,
                formulario.ServicioId, IpCliente.De(HttpContext), formulario.Correo, formulario.Apellido, formulario.Sexo,
                formulario.ServicioId is null ? formulario.ServicioOtro : null), ct);
            if (r.Exito)
            {
                // Con token, el cliente la confirma ya; sin él (consultas, horas pasado el cierre), la revisa antes el salón
                if (r.Valor!.Token is { } token) { TempData[CitaPorConfirmar] = token; return RedirectToAction(nameof(Confirmar), new { token }); }
                TempData["cita-solicitada"] = true; return RedirectToAction(nameof(Recibida));
            }
            ModelState.AddModelError(r.Error!.Campo is null ? "" : "Formulario." + r.Error.Campo, textos[r.Error.Mensaje]);
        }
        Response.StatusCode=400;
        return View(await PaginaAsync(formulario, await agenda.DiasConHuecoAsync(formulario.ServicioId, ct), ct));
    }
    [HttpGet("/citas/recibida")]
    public IActionResult Recibida() => TempData["cita-solicitada"] is true ? View() : RedirectToAction(nameof(Index));

    /// <summary>Solo responde sí o no: ningún dato de la ficha llega al navegador.</summary>
    [HttpPost("/citas/cliente"), EnableRateLimiting(LimitesDePeticiones.ReconocerCliente), RequestSizeLimit(4096)]
    public async Task<IActionResult> Reconocer(string? telefono, string? correo, string? apellido, CancellationToken ct) =>
        Json(new { reconocido = await clientes.ReconocerAsync(telefono, correo, apellido, ct) });

    /// <summary>La respuesta es la misma (vacía) sin ficha, con un solo dato o sin bono, y nunca lleva nada más de la ficha.</summary>
    [HttpPost("/citas/bono"), EnableRateLimiting(LimitesDePeticiones.ConsultarBono), RequestSizeLimit(4096)]
    public async Task<IActionResult> Bono(string? telefono, string? correo, CancellationToken ct)
    {
        var ingles = Idioma.EsIngles(HttpContext);
        var servicios = await bonos.PorGastarDeContactoAsync(telefono, correo, ct);
        return Json(new { quedan = servicios.Sum(s => s.Quedan), servicios = servicios.Select(s => new { nombre = s.NombreEnIdioma(ingles), quedan = s.Quedan }) });
    }

    [HttpGet("/citas/confirmar/{token}"), ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Confirmar(string token, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var propuesta = await comunicaciones.ConsultarPropuestaAsync(token, ct);
        if (propuesta is null) Response.StatusCode = 410;
        // A dónde irá el aviso solo lo ve el navegador que acaba de pedir la cita (para corregir un correo mal escrito);
        // un enlace reenviado no enseña el contacto
        var recienPedida = TempData.Peek(CitaPorConfirmar) as string == token;
        return View(new AceptacionPagina(token, propuesta, recienPedida));
    }
    [HttpPost("/citas/confirmar/{token}"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Aceptar(string token, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var resultado = await comunicaciones.AceptarAsync(token, ct);
        if (resultado.Exito) { TempData.Remove(CitaPorConfirmar); TempData["cita-aceptada"] = true; return RedirectToAction(nameof(Aceptada)); }
        ModelState.AddModelError("", textos[resultado.Error!.Mensaje]); Response.StatusCode = 410;
        return View("Confirmar", new AceptacionPagina(token, null));
    }
    /// <summary>Cancela la cita (su hora queda libre); agenda-reserva.js recupera de la pestaña lo que había escrito.</summary>
    [HttpPost("/citas/confirmar/{token}/cambiar"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Cambiar(string token, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var resultado = await agenda.DescartarSinConfirmarAsync(token, ct);
        if (resultado.Exito) { TempData.Remove(CitaPorConfirmar); return RedirectToAction(nameof(Index)); }
        ModelState.AddModelError("", textos[resultado.Error!.Mensaje]); Response.StatusCode = 410;
        return View("Confirmar", new AceptacionPagina(token, null));
    }
    /// <summary>Propuesta del salón a una hora a la que el cliente no puede: se cancela y la hora queda libre.</summary>
    [HttpPost("/citas/confirmar/{token}/declinar"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Declinar(string token, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var resultado = await comunicaciones.DeclinarAsync(token, ct);
        if (resultado.Exito) { TempData["cita-declinada"] = true; return RedirectToAction(nameof(Declinada)); }
        ModelState.AddModelError("", textos[resultado.Error!.Mensaje]); Response.StatusCode = 410;
        return View("Confirmar", new AceptacionPagina(token, null));
    }
    [HttpGet("/citas/declinada")]
    public IActionResult Declinada() => TempData["cita-declinada"] is true ? View() : RedirectToAction(nameof(Index));
    [HttpGet("/citas/aceptada")]
    public IActionResult Aceptada() => TempData["cita-aceptada"] is true ? View() : RedirectToAction(nameof(Index));

    private bool Reservable(DateOnly dia) => dia >= agenda.Hoy && dia <= agenda.Hoy.AddDays(AgendaService.DiasReservables);
    private DateOnly Limitar(DateOnly? dia) => dia is { } d && Reservable(d) ? d : agenda.Hoy;
    private async Task<ReservaPagina> PaginaAsync(ReservaFormulario f, IReadOnlySet<DateOnly> dias, CancellationToken ct) =>
        new(f, await ServiciosEnIdiomaAsync(ct), await agenda.DisponibilidadAsync(Limitar(f.Dia), f.ServicioId, ct), agenda.Hoy, dias);

    private async Task<IReadOnlyList<ServicioAgenda>> ServiciosEnIdiomaAsync(CancellationToken ct)
    {
        var ingles = Idioma.EsIngles(HttpContext);
        return (await agenda.ServiciosAsync(ct)).Select(s => s with { Nombre = s.NombreEnIdioma(ingles) }).ToList();
    }
}
