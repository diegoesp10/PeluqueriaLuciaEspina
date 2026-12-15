using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Galeria;
using SkiaSharp;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>
/// Galería: el panel exige sesión; desde él se suben las fotos de antes y después, se publica y se retira; la web enseña la
/// pasarela en los dos idiomas sin ningún dato del cliente y solo sirve las fotos publicadas.
/// </summary>
public sealed class GaleriaWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    [Fact]
    public async Task El_panel_de_la_galeria_y_sus_fotos_exigen_sesion()
    {
        using var anonimo = fixture.Fabrica.Cliente();
        foreach (var ruta in new[] { "/admin/Galeria", "/admin/Galeria/Nuevo", "/admin/Galeria/Detalle/1", "/admin/Galeria/Editar/1",
                     $"/admin/Galeria/Foto/{Guid.NewGuid():N}" })
        {
            var respuesta = await anonimo.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/admin/acceso", respuesta.Headers.Location!.ToString());
        }

        foreach (var accion in new[] { "Nuevo", "Publicar/1", "Retirar/1", "Eliminar/1", "AgregarFotos/1", "OcultarFoto/1" })
        {
            var respuesta = await anonimo.PostAsync($"/admin/Galeria/{accion}", new FormUrlEncodedContent([]));
            Assert.False(respuesta.IsSuccessStatusCode, accion);
            if (respuesta.StatusCode == HttpStatusCode.Redirect)
                Assert.Contains("/admin/acceso", respuesta.Headers.Location!.ToString());
        }
    }

    [Fact]
    public async Task Subir_antes_y_despues_publicar_y_retirar_sin_que_la_web_enseñe_al_cliente()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "lucia-galeria-" + Guid.NewGuid().ToString("N"));
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena, new() { ["FotosGaleria:Carpeta"] = carpeta });
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var cliente = await ClienteAsync($"Clienta{marca}", "+34611000451");
        var servicio = await ServicioAsync($"Balayage {marca}");

        try
        {
            Assert.Contains("Nuevo trabajo", await admin.GetStringAsync("/admin/Galeria"));
            var nuevo = $"/admin/Galeria/Nuevo?clienteId={cliente}";
            Assert.Contains($"Clienta{marca} Pérez", WebUtility.HtmlDecode(await admin.GetStringAsync(nuevo)));

            // Sin cliente no se guarda nada, y hay que volver a elegir las fotos
            using (var sinCliente = await Trabajo(admin, nuevo, ("Fecha", Ayer())))
            {
                Assert.Equal(HttpStatusCode.OK, sinCliente.StatusCode);
                var html = WebUtility.HtmlDecode(await sinCliente.Content.ReadAsStringAsync());
                Assert.Contains("Elige el cliente de las fotos.", html);
                Assert.Contains("Vuelve a elegir las fotos", html);
            }
            Assert.False(Directory.Exists(carpeta) && Directory.EnumerateFiles(carpeta).Any());

            // Con consentimiento y «publicar» se guarda y sale en la web
            using var creado = await Trabajo(admin, nuevo, ("ClienteId", cliente.ToString(CultureInfo.InvariantCulture)), ("Fecha", Ayer()),
                ("ServicioId", servicio.ToString(CultureInfo.InvariantCulture)), ("Titulo", $"Cobrizo {marca}"), ("TituloEn", $"Copper {marca}"),
                ("Descripcion", "Henna y brillo."), ("NotaInterna", $"NotaPrivada{marca}"), ("Consentimiento", "true"),
                ("NotaConsentimiento", $"FirmaPrivada{marca}"), ("Publicar", "true"));
            Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);
            var detalle = creado.Headers.Location!.OriginalString;
            var id = int.Parse(detalle[(detalle.LastIndexOf('/') + 1)..], CultureInfo.InvariantCulture);
            var panel = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
            Assert.Contains("Trabajo guardado y publicado en la web.", panel);
            Assert.Contains($"Clienta{marca} Pérez", panel);
            Assert.Contains("Fotos · 2", panel);
            Assert.Equal(6, Directory.GetFiles(carpeta).Length);
            var ficha = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Clientes/Detalle/{cliente}"));
            Assert.Contains("Galería · 1", ficha);
            Assert.Contains($"Cobrizo {marca}", ficha);

            List<Guid> fotos;
            await using (var db = fixture.Bd.Contexto())
                fotos = await db.Set<FotoGaleria>().Where(f => f.TrabajoId == id).OrderBy(f => f.Orden).Select(f => f.Id).ToListAsync();
            var (antes, despues) = (fotos[0], fotos[1]);
            using (var foto = await admin.GetAsync($"/admin/Galeria/Foto/{antes:N}"))
            {
                Assert.Equal(HttpStatusCode.OK, foto.StatusCode);
                Assert.True(foto.Headers.CacheControl!.NoStore);
            }

            // La web: pasarela con el comparador, en español e inglés, sin nada del cliente
            foreach (var ruta in new[] { "/galeria", "/galeria?ver=pasarela", "/en/galeria" })
            {
                var respuesta = await publico.GetAsync(ruta);
                Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
                var web = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
                Assert.Contains(ruta.StartsWith("/en", StringComparison.Ordinal) ? $"Copper {marca}" : $"Cobrizo {marca}", web);
                Assert.Contains("data-comparador", web);
                Assert.Contains($"src=\"/galeria/foto/{despues:N}?tamano=Media\"", web);
                Assert.Contains($"/galeria/foto/{antes:N}?tamano=Mini ", web);
                foreach (var privado in new[] { $"Clienta{marca}", "611000451", $"NotaPrivada{marca}", $"FirmaPrivada{marca}", $"/admin/Galeria/Foto", $"Detalle/{id}" })
                    Assert.DoesNotContain(privado, web);
            }
            Assert.Matches("<a (?=[^>]*href=\"/galeria\")(?=[^>]*aria-current=\"page\")", await publico.GetStringAsync("/galeria"));
            Assert.Contains("Gallery", await publico.GetStringAsync("/en/galeria"));
            Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync("/galeria?pagina=9")).StatusCode);

            using (var foto = await publico.GetAsync($"/galeria/foto/{antes:N}?tamano=Grande"))
            {
                Assert.Equal(HttpStatusCode.OK, foto.StatusCode);
                Assert.Equal("image/jpeg", foto.Content.Headers.ContentType!.MediaType);
                Assert.True(foto.Headers.CacheControl!.Public);
                Assert.Equal(TimeSpan.FromHours(1), foto.Headers.CacheControl.MaxAge);
            }
            Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/galeria/foto/{Guid.NewGuid():N}")).StatusCode);

            // Una foto oculta deja de servirse y, sin el antes, ya no hay comparador
            Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Galeria/OcultarFoto/{id}", Formulario(await TokenAsync(admin, detalle),
                ("fotoId", antes.ToString()), ("oculta", "true")))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/galeria/foto/{antes:N}")).StatusCode);
            var sinAntes = await publico.GetStringAsync("/galeria");
            Assert.Contains($"Cobrizo {marca}", WebUtility.HtmlDecode(sinAntes));
            Assert.DoesNotContain(antes.ToString("N"), sinAntes);
            Assert.DoesNotContain($"Cobrizo {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/galeria?ver=pasarela")));

            // Un archivo que no es una foto no entra
            using (var subida = new MultipartFormDataContent())
            {
                subida.Add(new StringContent(await TokenAsync(admin, detalle)), "__RequestVerificationToken");
                subida.Add(new StringContent("Resultado"), "momento");
                subida.Add(new StringContent("<html>no es una foto</html>"), "fotos", "falsa.jpg");
                Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Galeria/AgregarFotos/{id}", subida)).StatusCode);
            }
            Assert.Contains("Sube una foto JPG, PNG o WebP válida", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
            Assert.Equal(6, Directory.GetFiles(carpeta).Length);

            // Retirado de la web, ni el trabajo ni sus fotos existen para ella
            Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Galeria/Retirar/{id}", Formulario(await TokenAsync(admin, detalle)))).StatusCode);
            Assert.DoesNotContain($"Cobrizo {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/galeria")));
            Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/galeria/foto/{despues:N}")).StatusCode);

            var borrado = await admin.PostAsync($"/admin/Galeria/Eliminar/{id}", Formulario(await TokenAsync(admin, detalle)));
            Assert.Equal(HttpStatusCode.Redirect, borrado.StatusCode);
            Assert.EndsWith($"/admin/Clientes/Detalle/{cliente}", borrado.Headers.Location!.OriginalString);
            Assert.Empty(Directory.GetFiles(carpeta));
        }
        finally
        {
            if (Directory.Exists(carpeta))
                Directory.Delete(carpeta, recursive: true);
        }
    }

    [Fact]
    public async Task Sin_consentimiento_se_guarda_pero_no_se_publica()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "lucia-galeria-" + Guid.NewGuid().ToString("N"));
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena, new() { ["FotosGaleria:Carpeta"] = carpeta });
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var cliente = await ClienteAsync($"Clienta{marca}", "+34611000452");

        try
        {
            var nuevo = "/admin/Galeria/Nuevo";
            using var creado = await Trabajo(admin, nuevo, ("ClienteId", cliente.ToString(CultureInfo.InvariantCulture)), ("Fecha", Ayer()),
                ("Titulo", $"Pendiente {marca}"), ("Consentimiento", "false"), ("Publicar", "true"));
            Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);
            var panel = WebUtility.HtmlDecode(await admin.GetStringAsync(creado.Headers.Location!.OriginalString));
            Assert.Contains("Trabajo guardado, pero no se ha publicado. Falta el consentimiento de la persona de las fotos.", panel);
            Assert.Contains("Sin consentimiento", panel);
            using var publico = fabrica.Cliente();
            Assert.DoesNotContain($"Pendiente {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/galeria")));
            Assert.Contains($"Pendiente {marca}", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/Galeria?estado=SinConsentimiento")));
        }
        finally
        {
            if (Directory.Exists(carpeta))
                Directory.Delete(carpeta, recursive: true);
        }
    }

    /// <summary>Envía el formulario de nuevo trabajo con una foto de antes y otra de después.</summary>
    private static async Task<HttpResponseMessage> Trabajo(HttpClient admin, string ruta, params (string Clave, string Valor)[] campos)
    {
        using var formulario = new MultipartFormDataContent { { new StringContent(await TokenAsync(admin, ruta)), "__RequestVerificationToken" } };
        foreach (var (clave, valor) in campos)
            formulario.Add(new StringContent(valor), clave);
        formulario.Add(Foto(SKColors.SaddleBrown), "fotosAntes", "antes.png");
        formulario.Add(Foto(SKColors.Coral), "fotosDespues", "despues.png");
        return await admin.PostAsync(ruta.Split('?')[0], formulario);
    }

    private static ByteArrayContent Foto(SKColor color)
    {
        using var mapa = new SKBitmap(600, 750);
        mapa.Erase(color);
        using var imagen = SKImage.FromBitmap(mapa);
        using var png = imagen.Encode(SKEncodedImageFormat.Png, 100);
        var contenido = new ByteArrayContent(png.ToArray());
        contenido.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return contenido;
    }

    private static string Ayer() => DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<int> ClienteAsync(string nombre, string telefono)
    {
        await using var db = fixture.Bd.Contexto();
        var cliente = Cliente.Crear(nombre, "Pérez", null, telefono, Sexo.Mujer, DateTime.Now);
        db.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    private async Task<int> ServicioAsync(string nombre)
    {
        await using var db = fixture.Bd.Contexto();
        var servicio = Servicio.Crear(nombre, 45m, Sexo.Mujer, DateTime.Now, nombre + " (en)");
        db.Add(servicio);
        await db.SaveChangesAsync();
        return servicio.Id;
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
        var html = await pagina.Content.ReadAsStringAsync();
        var campo = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(campo.Success, html);
        return WebUtility.HtmlDecode(campo.Groups[1].Value);
    }

    [Fact]
    public async Task El_permiso_de_las_fotos_se_explica_en_una_hoja_que_abre_el_boton_de_informacion()
    {
        using var publico = fixture.Fabrica.Cliente();
        foreach (var (ruta, titulo, texto) in new[]
        {
            ("/galeria", "Sobre las fotos", "Publicamos cada foto siempre con el permiso de quien aparece en ella."),
            ("/en/galeria", "About the photos", "We always publish each photo with the permission of the person in it."),
        })
        {
            var html = WebUtility.HtmlDecode(await publico.GetStringAsync(ruta));
            // La nota ya no está en la página: solo el botón, que abre la hoja sin JavaScript
            Assert.DoesNotContain("galeria-nota", html);
            Assert.Matches($"<button type=\"button\" class=\"galeria-info-boton\" commandfor=\"galeria-info\" command=\"show-modal\"[^>]*aria-label=\"{titulo}\"", html);
            Assert.Matches("<dialog class=\"galeria-info\" id=\"galeria-info\"", html);
            Assert.Contains($"<p id=\"galeria-info-texto\">{texto}</p>", html);
            Assert.DoesNotContain("nunca su nombre", html);
            Assert.DoesNotContain("never their name", html);
        }
    }
}
