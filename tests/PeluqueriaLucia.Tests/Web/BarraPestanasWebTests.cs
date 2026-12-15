using System.Net;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Razor.TagHelpers;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>
/// Hasta 1180 px el panel lleva abajo una barra de pestañas como la de Instagram o Facebook: Panel, Agenda, Nueva visita,
/// Clientes y Menú, cada una con su icono de Font Awesome (relleno en la activa, de contorno en las demás) y su nombre
/// debajo. «Menú» abre el cajón con todas las secciones; arriba solo queda la marca.
/// </summary>
public sealed class BarraPestanasWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    // Principio del trazo de cada icono de Font Awesome Free 7.3.1: relleno («solid») y de contorno («regular»)
    private const string CasaRellena = "M277.8 8.6c", CasaContorno = "M240 6.1c";
    private const string AgendaRellena = "M128 0c17.7", AgendaContorno = "M120 0c13.3";
    private const string NuevaRellena = "M64 32C28.7", NuevaContorno = "M64 80c-8.8";
    private const string ClientesRellena = "M96 0C60.7", ClientesContorno = "M384 48c8.8";

    [Fact]
    public async Task La_barra_de_pestanas_marca_la_seccion_actual_con_su_icono_relleno()
    {
        using var admin = fixture.Fabrica.Cliente();
        await EntrarAsync(admin);

        var panel = await admin.GetStringAsync("/admin");
        var pestanas = Pestanas(panel);
        Assert.Equal(new[] { "Panel", "Agenda", "Nueva visita", "Clientes", "Menú" }, pestanas.Select(p => p.Nombre));
        Assert.Equal(new[] { true, false, false, false, false }, pestanas.Select(p => p.Actual));
        Assert.Contains(CasaRellena, pestanas[0].Html);
        Assert.Contains(AgendaContorno, pestanas[1].Html);
        Assert.Contains(NuevaContorno, pestanas[2].Html);
        Assert.Contains(ClientesContorno, pestanas[3].Html);
        // Las solicitudes de cita pendientes también salen en la pestaña Agenda
        Assert.Contains("class=\"tab-contador\" data-agenda-contador", pestanas[1].Html);

        // «Menú» abre el cajón lateral (sin JavaScript, por el ancla) y es el único botón que lo abre: arriba solo queda la marca
        Assert.Contains("href=\"#menu-principal\" aria-controls=\"menu-principal\" aria-expanded=\"false\" data-menu-abrir data-menu-hasta=\"1180px\"", pestanas[4].Html);
        Assert.Single(Regex.Matches(panel, "data-menu-abrir"));
        var cabecera = Regex.Match(panel, "<header class=\"topbar[^>]*>.*?</header>", RegexOptions.Singleline).Value;
        Assert.DoesNotContain("<svg", cabecera);
        Assert.DoesNotContain("Nueva visita", cabecera);

        var nueva = Pestanas(await admin.GetStringAsync("/admin/Visitas/Nueva"));
        Assert.Equal(new[] { false, false, true, false, false }, nueva.Select(p => p.Actual));
        Assert.Contains(NuevaRellena, nueva[2].Html);
        Assert.Contains(CasaContorno, nueva[0].Html);

        var clientes = Pestanas(await admin.GetStringAsync("/admin/Clientes"));
        Assert.Equal(new[] { false, false, false, true, false }, clientes.Select(p => p.Actual));
        Assert.Contains(ClientesRellena, clientes[3].Html);

        var agenda = Pestanas(await admin.GetStringAsync("/admin/agenda"));
        Assert.Contains(AgendaRellena, agenda[1].Html);

        // Una sección que solo está en el menú (Visitas, Galería…) marca «Menú», sin dar ninguna pestaña por actual
        var visitas = Pestanas(await admin.GetStringAsync("/admin/Visitas"));
        Assert.All(visitas, p => Assert.False(p.Actual));
        Assert.Equal(new[] { false, false, false, false, true }, visitas.Select(p => p.Activa));
    }

    [Fact]
    public async Task La_barra_solo_sale_hasta_1180_px_y_el_contenido_no_queda_debajo()
    {
        using var publico = fixture.Fabrica.Cliente();
        var maqueta = await publico.GetStringAsync("/css/layout.css");

        // Oculta en pantallas anchas (ahí está la barra lateral fija)…
        Assert.Matches(@"\.topbar,\s*\.tabbar,\s*\.menu-fondo,\s*\.sidebar-cerrar \{\s*display: none;", maqueta);
        // …y fija abajo hasta 1180 px, con su alto y la zona segura del iPhone sumados al margen inferior del contenido
        var movil = maqueta[maqueta.IndexOf("@media (max-width: 1180px)", StringComparison.Ordinal)..];
        Assert.Matches(@"--tabbar-h: 58px;", movil);
        Assert.Matches(@"\.tabbar \{\s*position: fixed;", movil);
        Assert.Matches(@"\.main \{\s*margin-left: 0;\s*padding: 20px 16px calc\(40px \+ var\(--tabbar-h\) \+ env\(safe-area-inset-bottom\)\);", movil);
        // Cada pestaña es un objetivo táctil de 44 px como mínimo y su nombre baja de línea antes que cortarse
        Assert.Matches(@"\.tab \{[^}]*min-height: 44px;", movil);
        Assert.Matches(@"\.tab-texto \{[^}]*overflow-wrap: anywhere;", movil);
        Assert.DoesNotContain("ellipsis", Regex.Match(movil, @"\.tab \{[^}]*\}").Value);
        // En la tableta las pestañas quedan juntas en el centro
        Assert.Matches(@"@media \(min-width: 761px\) and \(max-width: 1180px\) \{[^@]*\.tabbar \{ grid-template-columns: repeat\(5, minmax\(0, 132px\)\); \}", maqueta);

        // Ninguna llave suelta: una de más hace que el navegador descarte la regla siguiente (así se perdía el bloque de
        // la tableta) y deja reglas del móvil sueltas para todas las pantallas
        var nivel = 0;
        foreach (var caracter in Regex.Replace(maqueta, @"/\*.*?\*/", "", RegexOptions.Singleline))
        {
            nivel += caracter switch { '{' => 1, '}' => -1, _ => 0 };
            Assert.True(nivel >= 0, "layout.css tiene una llave de cierre de más.");
        }
        Assert.Equal(0, nivel);
    }

    [Fact]
    public void El_icono_de_Font_Awesome_se_centra_en_un_cuadrado_y_no_admite_nombres_ni_estilos_que_no_existen()
    {
        // calendar-days mide 448 × 512: se centra con 32 unidades a cada lado, como fa-fw
        var calendario = Pintar(new IconoFontAwesomeTagHelper { Nombre = "calendar-days", Tamano = 24 });
        Assert.Contains("viewBox=\"-32 0 512 512\"", calendario);
        Assert.Contains("width=\"24\"", calendario);
        Assert.Contains("fill=\"currentColor\"", calendario);
        Assert.Contains("aria-hidden=\"true\"", calendario);
        Assert.Contains($"<path d=\"{AgendaRellena}", calendario);
        Assert.Contains($"<path d=\"{AgendaContorno}", Pintar(new IconoFontAwesomeTagHelper { Nombre = "calendar-days", Contorno = true }));
        Assert.Contains("viewBox=\"0 0 512 512\"", Pintar(new IconoFontAwesomeTagHelper { Nombre = "house" }));

        Assert.Throws<InvalidOperationException>(() => Pintar(new IconoFontAwesomeTagHelper { Nombre = "no-existe" }));
        // «bars» solo existe relleno en Font Awesome Free
        Assert.Throws<InvalidOperationException>(() => Pintar(new IconoFontAwesomeTagHelper { Nombre = "bars", Contorno = true }));
    }

    private sealed record Pestana(string Nombre, bool Actual, bool Activa, string Html);

    private static List<Pestana> Pestanas(string html)
    {
        var barra = Regex.Match(html, "<nav class=\"tabbar[^>]*>(.*?)</nav>", RegexOptions.Singleline);
        Assert.True(barra.Success, "La página no tiene la barra de pestañas.");
        return Regex.Matches(barra.Groups[1].Value, "<a class=\"tab([^\"]*)\"[^>]*>.*?</a>", RegexOptions.Singleline)
            .Select(a => new Pestana(
                // El nombre es el texto del enlace: los iconos no llevan texto y el contador está vacío
                Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(a.Value, "<[^>]+>", "")), @"\s+", " ").Trim(),
                Regex.IsMatch(a.Value, "^<a [^>]*aria-current=\"page\""),
                a.Groups[1].Value.Contains("is-active", StringComparison.Ordinal),
                a.Value))
            .ToList();
    }

    private static string Pintar(TagHelper icono)
    {
        var contexto = new TagHelperContext([], new Dictionary<object, object>(), "icono");
        var salida = new TagHelperOutput("icono-fa", [], (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        icono.Process(contexto, salida);
        using var escritor = new StringWriter();
        salida.WriteTo(escritor, HtmlEncoder.Default);
        return escritor.ToString();
    }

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
