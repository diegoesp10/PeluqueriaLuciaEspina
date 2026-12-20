using System.Net;
using System.Text.RegularExpressions;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

public sealed class BonosReservaWebTests
{
    private const string Nada = "{\"quedan\":0,\"servicios\":[]}";

    [Fact]
    public async Task La_reserva_dice_lo_que_queda_del_bono_y_responde_lo_mismo_en_cualquier_otro_caso()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync();
        await using (var db = bd.Contexto())
        {
            var corte = Servicio.Crear("Corte de mujer", 18m, Sexo.Mujer, DateTime.Now, "Women's cut");
            var ana = Cliente.Crear("Ana privada", "Gómez", "ana@example.test", "+34612345678", Sexo.Mujer, DateTime.Now);
            db.AddRange(corte, ana, Cliente.Crear("Eva privada", "Pérez", "eva@example.test", "+34698765432", Sexo.Mujer, DateTime.Now));
            await db.SaveChangesAsync();
            var bono = Servicio.CrearBono("Bono de Ana", Sexo.Mujer, null, [(corte, 3)], DateTime.Now);
            db.Add(bono);
            await db.SaveChangesAsync();
            db.Add(BonoCliente.Dar(ana, bono, 45m, DateTime.Now));
            await db.SaveChangesAsync();
        }

        await using var fabrica = new FabricaWeb(bd.Cadena);
        using var navegador = fabrica.Cliente();
        var html = await navegador.GetStringAsync("/citas");
        Assert.Contains("data-url-bono=\"/citas/bono\"", html);
        var token = Antifalsificacion(html);

        Assert.Equal("{\"quedan\":3,\"servicios\":[{\"nombre\":\"Corte de mujer\",\"quedan\":3}]}", await PreguntarAsync(navegador, token, "612 345 678", "ANA@example.test"));
        Assert.Equal(Nada, await PreguntarAsync(navegador, token, "612345678", ""));
        Assert.Equal(Nada, await PreguntarAsync(navegador, token, "", "ana@example.test"));
        Assert.Equal(Nada, await PreguntarAsync(navegador, token, "612345678", "eva@example.test"));
        Assert.Equal(Nada, await PreguntarAsync(navegador, token, "698765432", "eva@example.test"));
        Assert.Equal(Nada, await PreguntarAsync(navegador, token, "699999999", "nadie@example.test"));
        Assert.Equal("BadRequest", await PreguntarAsync(navegador, null, "612345678", "ana@example.test"));

        var ingles = await navegador.GetStringAsync("/en/citas");
        Assert.Contains("You have an active voucher", ingles);
        Assert.Contains("Women\\u0027s cut", await PreguntarAsync(navegador, Antifalsificacion(ingles), "612345678", "ana@example.test", "/en/citas/bono"));
    }

    [Fact]
    public async Task Consultar_el_bono_tiene_su_limite_de_peticiones()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync();
        await using var fabrica = new FabricaWeb(bd.Cadena);
        using var navegador = fabrica.Cliente();
        var token = Antifalsificacion(await navegador.GetStringAsync("/citas"));
        for (var i = 0; i < 20; i++)
            Assert.Equal(Nada, await PreguntarAsync(navegador, token, "612345678", "ana@example.test"));
        Assert.Equal("TooManyRequests", await PreguntarAsync(navegador, token, "612345678", "ana@example.test"));
    }

    private static async Task<string> PreguntarAsync(HttpClient navegador, string? token, string telefono, string correo, string ruta = "/citas/bono")
    {
        var datos = new Dictionary<string, string> { ["telefono"] = telefono, ["correo"] = correo };
        if (token is not null)
            datos["__RequestVerificationToken"] = token;
        var respuesta = await navegador.PostAsync(ruta, new FormUrlEncodedContent(datos));
        if (respuesta.StatusCode != HttpStatusCode.OK)
            return respuesta.StatusCode.ToString();
        Assert.Contains("no-store", respuesta.Headers.CacheControl!.ToString());
        return await respuesta.Content.ReadAsStringAsync();
    }

    private static string Antifalsificacion(string html) =>
        WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
}
