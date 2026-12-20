using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Tests.Web;

public sealed class TicketsWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    [Fact]
    public async Task La_pestana_ensena_y_descarga_los_tickets_del_periodo_todos_juntos_o_uno_a_uno()
    {
        var (primera, segunda, pendiente) = await VisitasAsync(new DateTime(2025, 3, 14, 11, 0, 0));
        using var admin = fixture.Fabrica.Cliente();
        await EntrarAsync(admin);

        // Al pasar de una pestaña a otra se conserva el periodo
        var visitas = await HtmlAsync(admin, "/admin/Visitas?periodo=Mes&fecha=2025-03-14");
        Assert.Contains("href=\"/admin/Tickets?periodo=Mes&fecha=2025-03-14\">Tickets</a>", visitas);
        Assert.DoesNotContain("Descargar PDF", visitas);

        var tickets = await HtmlAsync(admin, "/admin/Tickets?periodo=Mes&fecha=2025-03-14");
        Assert.Contains("<a class=\"is-active\" href=\"/admin/Tickets?periodo=Mes&fecha=2025-03-14\">Tickets</a>", tickets);
        Assert.Contains("href=\"/admin/Visitas?periodo=Mes&fecha=2025-03-14\">Visitas</a>", tickets);
        Assert.Contains("href=\"/admin/Tickets?periodo=Anio&fecha=2025-03-14\">Año</a>", tickets);
        Assert.Contains("href=\"/admin/Tickets/Descargar?periodo=Mes&fecha=2025-03-14\"", tickets);
        Assert.Contains($"href=\"/admin/Tickets/Pdf/{primera}\"", tickets);
        Assert.Contains($"href=\"/admin/Tickets/Pdf/{segunda}\"", tickets);
        Assert.Contains($"Nº {primera} · ", tickets);
        Assert.DoesNotContain($"Nº {pendiente} · ", tickets);

        // La fila abre el ticket, que sabe volver a la lista
        var enlace = Regex.Match(tickets, $"href=\"(/admin/Visitas/Ticket/{primera}\\?volver=[^\"]+)\"").Groups[1].Value;
        var ticket = await HtmlAsync(admin, enlace);
        Assert.Contains("<a class=\"back-link\" href=\"/admin/Tickets?periodo=Mes&fecha=2025-03-14\">", ticket);

        var juntos = await admin.GetAsync("/admin/Tickets/Descargar?periodo=Mes&fecha=2025-03-14");
        Assert.Equal(("application/pdf", "Tickets marzo de 2025.pdf"), Adjunto(juntos));
        var pdf = new LectorPdf(await juntos.Content.ReadAsByteArrayAsync());
        Assert.Contains("Tickets · marzo de 2025", pdf.Textos);
        Assert.Contains("2 tickets · 36,00 € · Página 1 de 1", pdf.Textos);
        Assert.Equal([$"Fact. simplificada: {primera}", $"Fact. simplificada: {segunda}"], pdf.Textos.Where(t => t.StartsWith("Fact.", StringComparison.Ordinal)));
        Assert.Equal(1, pdf.Imagenes);

        var suelto = await admin.GetAsync($"/admin/Tickets/Pdf/{segunda}");
        Assert.Equal(("application/pdf", $"Ticket {segunda} (15-03-2025).pdf"), Adjunto(suelto));
        Assert.Contains($"Fact. simplificada: {segunda}", new LectorPdf(await suelto.Content.ReadAsByteArrayAsync()).Textos);
    }

    [Fact]
    public async Task Sin_cobrar_no_hay_ticket_que_descargar_y_un_periodo_vacio_lo_avisa()
    {
        var (_, _, pendiente) = await VisitasAsync(new DateTime(2025, 5, 14, 11, 0, 0));
        using var admin = fixture.Fabrica.Cliente();
        await EntrarAsync(admin);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/admin/Tickets/Pdf/{pendiente}")).StatusCode);

        var vacio = await admin.GetAsync("/admin/Tickets/Descargar?periodo=Dia&fecha=2025-01-05");
        Assert.Equal("/admin/Tickets?periodo=Dia&fecha=2025-01-05", vacio.Headers.Location!.OriginalString);
        var pagina = await HtmlAsync(admin, vacio.Headers.Location.OriginalString);
        Assert.Contains("No hay tickets que descargar (05/01/2025).", pagina);
        Assert.Contains("No hubo tickets este día", pagina);
        Assert.DoesNotContain("Descargar PDF", pagina);
    }

    [Fact]
    public async Task Descargar_no_gasta_codigos_de_opinion_y_exige_sesion()
    {
        var (primera, _, _) = await VisitasAsync(new DateTime(2025, 7, 14, 11, 0, 0));
        using var anonimo = fixture.Fabrica.Cliente();
        foreach (var ruta in new[] { "/admin/Tickets", "/admin/Tickets/Descargar?periodo=Todo", $"/admin/Tickets/Pdf/{primera}" })
            Assert.Contains("/admin/acceso", (await anonimo.GetAsync(ruta)).Headers.Location!.OriginalString);

        using var admin = fixture.Fabrica.Cliente();
        await EntrarAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/admin/Tickets/Pdf/{primera}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/Tickets/Descargar?periodo=Todo")).StatusCode);
        await using var db = fixture.Bd.Contexto();
        Assert.False(await db.PermisosResenas.AnyAsync(p => p.VisitaId == primera));
    }

    private static (string?, string?) Adjunto(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var contenido = respuesta.Content.Headers;
        return (contenido.ContentType?.MediaType, contenido.ContentDisposition?.FileNameStar ?? contenido.ContentDisposition?.FileName?.Trim('"'));
    }

    /// <summary>En tres días seguidos: dos cobradas y una pendiente.</summary>
    private async Task<(int Primera, int Segunda, int Pendiente)> VisitasAsync(DateTime desde)
    {
        await using var db = fixture.Bd.Contexto();
        var servicio = Servicio.Crear($"Corte {Guid.NewGuid():N}", 18m, Sexo.Mujer, desde);
        db.Add(servicio);
        await db.SaveChangesAsync();
        var cliente = Cliente.Crear("Eva", "Prieto", null, null, Sexo.Mujer, desde);
        Visita[] visitas = [.. Enumerable.Range(0, 3).Select(dia => Visita.Registrar(cliente, desde.AddDays(dia), FormaPago.Tarjeta, [servicio]))];
        foreach (var visita in visitas[..2])
            visita.Cobrar(FormaPago.Tarjeta, null, null);
        foreach (var visita in visitas)
        {
            db.Add(visita);
            await db.SaveChangesAsync();
        }
        return (visitas[0].Id, visitas[1].Id, visitas[2].Id);
    }

    private static async Task<string> HtmlAsync(HttpClient cliente, string ruta)
    {
        var pagina = await cliente.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        return WebUtility.HtmlDecode(await pagina.Content.ReadAsStringAsync());
    }

    private async Task EntrarAsync(HttpClient cliente)
    {
        var recuperacion = await fixture.RecuperacionAsync("prueba");
        await cliente.PostAsync("/admin/acceso", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Usuario"] = "prueba", ["Contrasena"] = SeguridadWebFixture.ClavePrueba, ["__RequestVerificationToken"] = await TokenAsync(cliente, "/admin/acceso") }));
        var verificado = await cliente.PostAsync("/admin/acceso/verificar", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Codigo"] = recuperacion, ["__RequestVerificationToken"] = await TokenAsync(cliente, "/admin/acceso/verificar") }));
        Assert.Equal(HttpStatusCode.Redirect, verificado.StatusCode);
    }

    private static async Task<string> TokenAsync(HttpClient cliente, string ruta) =>
        Regex.Match(await HtmlAsync(cliente, ruta), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
}
