using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>«Confirmación de citas» en el panel principal: el check y el correo al que llegan las citas confirmadas.</summary>
public sealed class PanelWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    private const string Guardar = "/admin/Panel/Confirmaciones";

    [Fact]
    public async Task Confirmacion_de_citas_se_marca_y_se_cambia_su_correo_desde_el_panel()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena, new() { ["Negocio:CorreoAvisos"] = "salon@example.test" });
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var panel = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin"));
        Assert.Contains("<strong>Confirmación de citas</strong>", panel);
        Assert.Matches("<input type=\"checkbox\" name=\"Activo\" value=\"true\" checked=\"checked\"", panel);
        Assert.Contains("name=\"Correo\" value=\"salon@example.test\"", panel);
        Assert.Contains($"action=\"{Guardar}\"", panel);
        // Sin servidor de correo en las pruebas: el panel lo dice
        Assert.Contains("El correo del servidor no está configurado", panel);

        // Sin antifalsificación no se guarda
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Guardar, new FormUrlEncodedContent([new("Activo", "true"), new("Correo", "otro@example.test")]))).StatusCode);

        // Mal escrito: vuelve al panel con el error en su campo y lo escrito
        var mal = await admin.PostAsync(Guardar, Formulario(await TokenAsync(admin, "/admin"), ("Activo", "true"), ("Correo", "recepcion@correo")));
        Assert.Equal(HttpStatusCode.OK, mal.StatusCode);
        var conError = WebUtility.HtmlDecode(await mal.Content.ReadAsStringAsync());
        Assert.Contains("Escribe un correo válido al que enviar los avisos de citas confirmadas.", conError);
        Assert.Contains("name=\"Correo\" value=\"recepcion@correo\"", conError);

        var bien = await admin.PostAsync(Guardar, Formulario(await TokenAsync(admin, "/admin"), ("Activo", "true"), ("Correo", "recepcion@example.test")));
        Assert.Equal(HttpStatusCode.Redirect, bien.StatusCode);
        Assert.EndsWith("#confirmacion-citas", bien.Headers.Location?.OriginalString);
        // En las pruebas el correo del servidor no está configurado: se guarda, pero el aviso es una advertencia (amarilla) que se queda
        var guardado = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin"));
        Assert.Matches("<div class=\"toast toast-advertencia\" role=\"alert\" data-persistente=\"true\">\\s*<span class=\"toast-icon\">", guardado);
        Assert.Contains("Guardado, pero el correo del servidor no está configurado: los avisos a recepcion@example.test esperarán hasta que lo esté.", guardado);
        Assert.DoesNotContain("toast-exito", guardado);
        await using (var db = fixture.Bd.Contexto())
        {
            var ajuste = await db.AjustesAvisoConfirmaciones.AsNoTracking().SingleAsync();
            Assert.Equal((true, "recepcion@example.test"), (ajuste.Activo, ajuste.Correo));
        }

        // Sin marcar, el navegador no envía el check: se desactiva y el correo se conserva
        var quitar = await admin.PostAsync(Guardar, Formulario(await TokenAsync(admin, "/admin"), ("Correo", "")));
        Assert.Equal(HttpStatusCode.Redirect, quitar.StatusCode);
        var desactivado = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin"));
        Assert.Contains("Ya no se enviarán correos de las citas confirmadas.", desactivado);
        // El éxito es verde, se anuncia sin interrumpir y se va solo
        Assert.Contains("<div class=\"toast toast-exito\" role=\"status\" data-persistente=\"false\">", desactivado);
        Assert.DoesNotContain("toast-advertencia", desactivado);
        Assert.DoesNotMatch("name=\"Activo\" value=\"true\" checked", desactivado);
        Assert.Contains("name=\"Correo\" value=\"recepcion@example.test\"", desactivado);
        await using (var db = fixture.Bd.Contexto())
        {
            var ajuste = await db.AjustesAvisoConfirmaciones.AsNoTracking().SingleAsync();
            Assert.Equal((false, "recepcion@example.test"), (ajuste.Activo, ajuste.Correo));
        }
    }

    private static FormUrlEncodedContent Formulario(string token, params (string Clave, string Valor)[] campos) =>
        new([new("__RequestVerificationToken", token), .. campos.Select(c => new KeyValuePair<string, string>(c.Clave, c.Valor))]);

    private async Task EntrarAsync(HttpClient cliente)
    {
        var recuperacion = await fixture.RecuperacionAsync("prueba");
        await cliente.PostAsync("/admin/acceso", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Usuario"] = "prueba", ["Contrasena"] = SeguridadWebFixture.ClavePrueba, ["__RequestVerificationToken"] = await TokenAsync(cliente, "/admin/acceso") }));
        var r = await cliente.PostAsync("/admin/acceso/verificar", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Codigo"] = recuperacion, ["__RequestVerificationToken"] = await TokenAsync(cliente, "/admin/acceso/verificar") }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
    }

    private static async Task<string> TokenAsync(HttpClient cliente, string ruta)
    {
        var pagina = await cliente.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var campo = Regex.Match(await pagina.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(campo.Success);
        return WebUtility.HtmlDecode(campo.Groups[1].Value);
    }
}
