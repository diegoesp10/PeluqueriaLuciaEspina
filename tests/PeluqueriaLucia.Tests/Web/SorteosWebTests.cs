using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Sorteos;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>
/// Sorteos del panel a la web pública (sin datos de participantes), con premios de la peluquería y productos de sorteo, y el
/// coste de compra en la ficha del producto.
/// </summary>
public sealed class SorteosWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    [Fact]
    public async Task Crear_apuntar_anunciar_sortear_y_avisar_sin_que_la_web_enseñe_a_nadie()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var servicio = await ServicioAsync($"Hidratación {marca}");
        var ana = await ClienteAsync($"Ana{marca}", "+34611000001");
        var bea = await ClienteAsync($"Bea{marca}", "+34611000002");

        var lista = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/Sorteos"));
        Assert.Contains("href=\"/admin/Sorteos\"", lista);
        Assert.Contains("Nuevo sorteo", lista);

        // Sin el título en inglés no se crea
        var sinIngles = await admin.PostAsync("/admin/Sorteos/Nuevo", Formulario(await TokenAsync(admin, "/admin/Sorteos/Nuevo"),
            ("Titulo", $"Sorteo {marca}"), ("FechaSorteo", DateTime.Today.AddDays(5).ToString("yyyy-MM-ddT18:00"))));
        Assert.Equal(HttpStatusCode.OK, sinIngles.StatusCode);
        Assert.Contains("Escribe también el título en inglés", WebUtility.HtmlDecode(await sinIngles.Content.ReadAsStringAsync()));

        // Se crea con sus datos y lleva a añadir los premios
        var creado = await admin.PostAsync("/admin/Sorteos/Nuevo", Formulario(await TokenAsync(admin, "/admin/Sorteos/Nuevo"),
            ("Titulo", $"Sorteo {marca}"), ("TituloEn", $"Giveaway {marca}"), ("FechaSorteo", DateTime.Today.AddDays(5).ToString("yyyy-MM-ddT18:00"))));
        Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);
        Assert.EndsWith("#premios", creado.Headers.Location!.OriginalString);
        var detalle = creado.Headers.Location!.OriginalString.Split('#')[0];
        var id = detalle[(detalle.LastIndexOf('/') + 1)..];
        Assert.Contains("Todavía no hay premios", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));

        // Premios: un servicio del catálogo y un producto de sorteo creado desde el propio sorteo
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarPremio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("premio", $"Servicio-{servicio}"), ("cantidad", "1")))).StatusCode);
        var nuevoProducto = $"/admin/ProductosSorteo/Nuevo?sorteo={id}";
        Assert.Contains($"Al crearlo se añade como premio al sorteo «Sorteo {marca}»", WebUtility.HtmlDecode(await admin.GetStringAsync(nuevoProducto)));
        var producto = await admin.PostAsync(nuevoProducto, Formulario(await TokenAsync(admin, nuevoProducto),
            ("Nombre", $"Cena para dos {marca}"), ("NombreEn", $"Dinner for two {marca}"), ("Descripcion", "En Casa Ramón"), ("DescripcionEn", "At Casa Ramón")));
        Assert.Equal(HttpStatusCode.Redirect, producto.StatusCode);
        Assert.Equal($"{detalle}#premios", producto.Headers.Location!.OriginalString);
        var conPremios = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Premios · 2", conPremios);
        Assert.Contains($"Cena para dos {marca}", conPremios);
        Assert.Contains("Producto de sorteo", conPremios);

        foreach (var cliente in new[] { ana, bea })
            Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarParticipante/{id}", Formulario(await TokenAsync(admin, detalle),
                ("clienteId", cliente.ToString(CultureInfo.InvariantCulture))))).StatusCode);
        var conParticipantes = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Participantes · 2", conParticipantes);
        Assert.Contains($"Ana{marca} Pérez", conParticipantes);
        Assert.Contains("data-confirmar-accion=\"Proceder con el sorteo\"", conParticipantes);
        Assert.Contains("data-confirmar-primario", conParticipantes);

        var anuncio = await admin.PostAsync($"/admin/Sorteos/Anunciar/{id}", Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", $"Participa con tu visita {marca}"), ("TextoAnuncioEn", $"Join with your visit {marca}"),
            ("DesdeAnuncio", DateTime.Today.ToString("yyyy-MM-dd")), ("HastaAnuncio", DateTime.Today.AddDays(5).ToString("yyyy-MM-dd"))));
        Assert.Equal(HttpStatusCode.Redirect, anuncio.StatusCode);

        // La web lo anuncia (aviso flotante, menú y página) en los dos idiomas, sin nombres de clientes
        var portada = WebUtility.HtmlDecode(await publico.GetStringAsync("/"));
        Assert.Contains("data-aviso-sorteo", portada);
        Assert.Contains($"Sorteo {marca}", portada);
        Assert.Contains("href=\"/sorteos\"", portada);
        Assert.Contains("/js/aviso-sorteo.js", portada);
        var pagina = WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos"));
        Assert.Contains($"Participa con tu visita {marca}", pagina);
        Assert.Contains($"Hidratación {marca}", pagina);
        Assert.Contains($"Cena para dos {marca}", pagina);
        Assert.Contains("En Casa Ramón", pagina);
        Assert.DoesNotContain($"Ana{marca}", pagina);
        Assert.DoesNotContain("data-aviso-sorteo", pagina);
        var ingles = WebUtility.HtmlDecode(await publico.GetStringAsync("/en/sorteos"));
        Assert.Contains("Giveaways", ingles);
        Assert.Contains($"Giveaway {marca}", ingles);
        Assert.Contains($"Join with your visit {marca}", ingles);
        Assert.Contains($"Dinner for two {marca}", ingles);

        // Sortear: la pantalla descubre al ganador con la ruleta la primera vez
        var sorteo = await admin.PostAsync($"/admin/Sorteos/Sortear/{id}", Formulario(await TokenAsync(admin, detalle)));
        Assert.Equal(HttpStatusCode.Redirect, sorteo.StatusCode);
        var revelado = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("¡Tenemos ganador!", revelado);
        Assert.Contains("data-revelar=\"true\"", revelado);
        Assert.Contains("data-sorteo-presentacion", revelado);
        Assert.Contains("Extracción del sorteo", revelado);
        Assert.Contains("¿Cómo quieres avisarle?", revelado);
        Assert.Contains("Abrir WhatsApp", revelado);
        Assert.Contains("Copiar mensaje", revelado);
        Assert.Contains("Al azar entre 2 participantes", revelado);
        var consultado = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("data-revelar=\"false\"", consultado);
        Assert.DoesNotContain("data-sorteo-presentacion", consultado);
        Assert.Contains("¿Cómo quieres avisarle?", consultado);

        // WhatsApp: se anota el aviso y se abre la conversación con el mensaje
        var whatsApp = await admin.PostAsync($"/admin/Sorteos/AvisarWhatsApp/{id}", Formulario(await TokenAsync(admin, detalle),
            ("textoAviso", "¡Enhorabuena! Has ganado el sorteo.")));
        Assert.Equal(HttpStatusCode.Redirect, whatsApp.StatusCode);
        Assert.Matches(@"^https://wa\.me/3461100000[12]\?text=", whatsApp.Headers.Location!.AbsoluteUri);
        Assert.Contains("Avisado por WhatsApp", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));

        // Entregado el premio: queda en el historial del sorteo y en el del producto de sorteo
        Assert.Contains("Premio sin entregar", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/MarcarEntregado/{id}", Formulario(await TokenAsync(admin, detalle)))).StatusCode);
        var entregado = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains($"Premio entregado el {DateTime.Today:dd/MM/yyyy}", entregado);
        Assert.DoesNotContain("Repetir el sorteo o elegir otro ganador", entregado);
        var productos = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/ProductosSorteo"));
        Assert.Contains($"Cena para dos {marca}", productos);
        int idProducto;
        await using (var db = fixture.Bd.Contexto())
            idProducto = await db.ProductosSorteo.Where(p => p.Nombre == $"Cena para dos {marca}").Select(p => p.Id).SingleAsync();
        Assert.Contains($"href=\"/admin/ProductosSorteo/Ficha/{idProducto}\"", productos);
        var historialProducto = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/ProductosSorteo/Ficha/{idProducto}"));
        Assert.Contains($"Sorteo {marca}", historialProducto);
        Assert.Matches($@"ganó Nº \d+ · (Ana|Bea){marca} Pérez", Regex.Replace(historialProducto, "<[^>]+>", ""));

        var realizado = WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos"));
        Assert.Contains("¡Ya tenemos ganador!", realizado);
        Assert.DoesNotContain($"Ana{marca}", realizado);
        Assert.DoesNotContain($"Bea{marca}", realizado);
        var historial = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/Sorteos?vista=Historial"));
        Assert.Contains($"Sorteo {marca}", historial);
        Assert.Matches($"(Ana|Bea){marca} Pérez", historial);
        Assert.Contains($"Hidratación {marca} y Cena para dos {marca}", historial);
        Assert.Contains("Premio entregado", historial);
    }

    [Fact]
    public async Task La_ficha_del_producto_enseña_y_anota_su_coste_de_compra()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var id = await ProductoAsync();
        var ficha = $"/admin/Productos/Ficha/{id}";
        Assert.Contains("Coste de compra", WebUtility.HtmlDecode(await admin.GetStringAsync(ficha)));

        var anotado = await admin.PostAsync($"/admin/Productos/RegistrarCoste/{id}", Formulario(await TokenAsync(admin, ficha),
            ("Coste", "12,40"), ("Desde", DateTime.Today.ToString("yyyy-MM-dd")), ("NotaCoste", "Proveedor nuevo")));
        var futuro = await admin.PostAsync($"/admin/Productos/RegistrarCoste/{id}", Formulario(await TokenAsync(admin, ficha),
            ("Coste", "1"), ("Desde", DateTime.Today.AddDays(3).ToString("yyyy-MM-dd"))));

        Assert.Equal(HttpStatusCode.Redirect, anotado.StatusCode);
        Assert.EndsWith("#costes", anotado.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, futuro.StatusCode);
        Assert.Contains("La fecha del coste no puede ser futura.", WebUtility.HtmlDecode(await futuro.Content.ReadAsStringAsync()));
        var html = WebUtility.HtmlDecode(await admin.GetStringAsync(ficha));
        Assert.Contains("Proveedor nuevo", html);
        Assert.Contains("12,40", html);
        Assert.Contains("Actual", html);
    }

    [Fact]
    public async Task Los_numeros_se_meten_a_mano_se_cambian_y_se_elige_al_ganador_por_su_numero()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var servicio = await ServicioAsync($"Mechas {marca}");
        var ana = await ClienteAsync($"Ana{marca}", "+34611000003");
        var creado = await admin.PostAsync("/admin/Sorteos/Nuevo", Formulario(await TokenAsync(admin, "/admin/Sorteos/Nuevo"),
            ("Titulo", $"Sorteo {marca}"), ("TituloEn", $"Giveaway {marca}"), ("FechaSorteo", DateTime.Today.AddDays(5).ToString("yyyy-MM-ddT18:00"))));
        var detalle = creado.Headers.Location!.OriginalString.Split('#')[0];
        var id = detalle[(detalle.LastIndexOf('/') + 1)..];
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarPremio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("premio", $"Servicio-{servicio}"), ("cantidad", "1")))).StatusCode);
        var vacio = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Meter números a mano", vacio);
        Assert.Contains("name=\"numeros\"", vacio);

        // Ana con el número que ya tenía en el sorteo de fuera
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarParticipante/{id}", Formulario(await TokenAsync(admin, detalle),
            ("clienteId", ana.ToString(CultureInfo.InvariantCulture)), ("numero", "10")))).StatusCode);

        // Un texto mal escrito no se pierde: vuelve con el error y con lo escrito
        var malo = await admin.PostAsync($"/admin/Sorteos/AgregarNumeros/{id}", Formulario(await TokenAsync(admin, detalle), ("numeros", "1-3\nMaría 12")));
        Assert.Equal(HttpStatusCode.OK, malo.StatusCode);
        var conError = WebUtility.HtmlDecode(await malo.Content.ReadAsStringAsync());
        Assert.Contains("«María 12» no empieza por un número", conError);
        Assert.Contains("<p class=\"field-validation-error\" id=\"numeros-error\">«María 12» no empieza por un número", conError);
        Assert.Contains("aria-invalid=\"true\"", conError);
        Assert.Matches(@"1-3\r?\nMaría 12</textarea>", conError);

        var bien = await admin.PostAsync($"/admin/Sorteos/AgregarNumeros/{id}", Formulario(await TokenAsync(admin, detalle), ("numeros", "1-3\n7 María López\n10")));
        Assert.Equal(HttpStatusCode.Redirect, bien.StatusCode);
        var conNumeros = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Se han añadido 4 números. Ya estaba el 10: se han dejado como estaban.", conNumeros);
        Assert.Contains("Participantes · 5", conNumeros);
        Assert.Contains("Número metido a mano, sin ficha", conNumeros);
        Assert.Contains($"Nº 10 · Ana{marca} Pérez", conNumeros);
        Assert.Single(Regex.Matches(conNumeros, "<dialog[^>]+id=\"sorteo-editor-numero\""));
        Assert.Contains("editarNumero=7#sorteo-editor-numero", conNumeros);

        // El enlace de edición también funciona al navegar sin JavaScript.
        var editor = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle + "?editarNumero=7"));
        Assert.Matches("<dialog[^>]+id=\"sorteo-editor-numero\"[^>]+open=\"open\"", editor);
        Assert.Contains("name=\"numero\" value=\"7\"", editor);

        // Si el número está ocupado, el mismo editor conserva lo escrito y muestra el motivo.
        var ocupado = await admin.PostAsync($"/admin/Sorteos/CambiarNumero/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "7"), ("nuevo", "10"), ("nombre", "María López Gil")));
        Assert.Equal(HttpStatusCode.OK, ocupado.StatusCode);
        var editorConError = WebUtility.HtmlDecode(await ocupado.Content.ReadAsStringAsync());
        Assert.Matches("<dialog[^>]+id=\"sorteo-editor-numero\"[^>]+open=\"open\"", editorConError);
        Assert.Contains("name=\"nuevo\" value=\"10\"", editorConError);
        Assert.Contains("name=\"nombre\" value=\"María López Gil\"", editorConError);
        Assert.Contains("aria-invalid=\"true\" aria-describedby=\"sorteo-editor-error\"", editorConError);
        Assert.Contains($"El número 10 ya lo tiene Ana{marca} Pérez.", editorConError);

        // Cambiar el 7 por el 70 (con el nombre completo) y quitar el 2
        var editado = await admin.PostAsync($"/admin/Sorteos/CambiarNumero/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "7"), ("nuevo", "70"), ("nombre", "María López Gil")));
        Assert.Equal(HttpStatusCode.Redirect, editado.StatusCode);
        Assert.EndsWith("#participantes", editado.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/QuitarParticipante/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "2")))).StatusCode);
        var cambiado = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Participantes · 4", cambiado);
        Assert.Contains("<option value=\"70\">Nº 70 · María López Gil</option>", cambiado);
        Assert.DoesNotContain("<option value=\"2\">", cambiado);

        // Ganó el 70 en el sorteo de fuera: se elige por su número y se avisa por cuenta del salón
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/ElegirGanador/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "70"), ("motivo", "Ganó en Instagram")))).StatusCode);
        var ganador = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Ganador elegido. Ya puedes avisarle.", ganador);
        Assert.Contains("<h2 tabindex=\"-1\">Nº 70 · María López Gil</h2>", ganador);
        Assert.Contains("avísale por tu cuenta", ganador);
        Assert.Contains("¡Enhorabuena, María López Gil! Has ganado", ganador);
        Assert.Contains("Sin ficha: avísale por tu cuenta", ganador);
        Assert.Contains("Copiar mensaje", ganador);
        Assert.DoesNotContain("Abrir WhatsApp", ganador);
    }

    [Fact]
    public async Task El_cero_cero_se_puede_editar_y_elegir_como_ganador_y_aparece_en_el_tablero_publico()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, detalle) = await SorteoConPremioAsync(admin, marca);
        var editar = $"/admin/Sorteos/Editar/{id}";
        var tablero = $"/admin/Sorteos/Tablero/{id}";
        var hoy = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarNumeros/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numeros", $"100 Elena{marca}\n1 María")))).StatusCode);
        await using var db = fixture.Bd.Contexto();
        var sorteoId = int.Parse(id, CultureInfo.InvariantCulture);
        var participantes = db.Set<ParticipanteSorteo>().Where(p => p.SorteoId == sorteoId);
        var papeletaId = await participantes.Where(p => p.Numero == 100).Select(p => p.Id).SingleAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync(editar, Formulario(await TokenAsync(admin, editar),
            ("Titulo", $"Navidad {marca}"), ("TituloEn", $"Christmas {marca}"), ("FechaSorteo", $"{hoy}T18:00"), ("DosCifras", "true")))).StatusCode);

        var privado = WebUtility.HtmlDecode(await admin.GetStringAsync(tablero));
        Assert.Contains("Números del 00 al 99", privado);
        Assert.Contains("max=\"100\" value=\"2\"", privado);
        Assert.Contains("id=\"n-0\" data-numero=\"0\" data-numero-visible=\"00\" data-estado=\"is-ocupado\"", privado);
        Assert.Contains("id=\"n-1\" data-numero=\"1\" data-numero-visible=\"01\"", privado);
        Assert.DoesNotContain("id=\"n-100\"", privado);
        Assert.Equal(papeletaId, await participantes.Where(p => p.Numero == 0).Select(p => p.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/CambiarNumero/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "00"), ("nuevo", "00"), ("nombre", $"Elena{marca}")))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/ApuntarNumero/{id}", Formulario(await TokenAsync(admin, tablero),
            ("numero", "02"), ("nombre", "Marta")))).StatusCode);
        Assert.Contains($"<option value=\"0\">Nº 00 · Elena{marca}</option>", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/Anunciar/{id}", Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", "Elige tus papeletas en el salón."), ("TextoAnuncioEn", "Choose your tickets at the salon."),
            ("DesdeAnuncio", hoy), ("HastaAnuncio", hoy)))).StatusCode);
        var anuncioId = await db.AnunciosSorteos.Where(a => a.SorteoId == sorteoId).Select(a => a.Id).SingleAsync();
        var publicoHtml = WebUtility.HtmlDecode(await publico.GetStringAsync($"/sorteos/{anuncioId}/tablero"));
        Assert.Contains("Papeletas del 00 al 99", publicoHtml);
        Assert.Contains("Papeletas libres</dt><dd>97", publicoHtml);
        Assert.Contains("class=\"is-ocupada\" id=\"papeleta-0\"", publicoHtml);
        Assert.DoesNotContain($"Elena{marca}", publicoHtml);

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/ElegirGanador/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numero", "00")))).StatusCode);
        Assert.Contains($"Nº 00 · Elena{marca}", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
        Assert.Equal(0, await db.Set<ExtraccionSorteo>().Where(e => e.SorteoId == sorteoId).Select(e => e.Numero).SingleAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/TerminarAnuncio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("anuncioId", anuncioId.ToString(CultureInfo.InvariantCulture))))).StatusCode);
    }

    [Fact]
    public async Task El_tablero_enseña_los_numeros_guarda_el_talonario_y_apunta_uno_libre()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, detalle) = await SorteoConPremioAsync(admin, marca);
        var ana = await ClienteAsync($"Ana{marca}", "+34611000004");
        var tablero = $"/admin/Sorteos/Tablero/{id}";

        // Vacío: invita a decir hasta dónde llega el talonario; el detalle enlaza al tablero
        var vacio = WebUtility.HtmlDecode(await admin.GetStringAsync(tablero));
        Assert.Contains("Tablero del sorteo", vacio);
        Assert.Contains("El tablero está vacío", vacio);
        Assert.Contains($"href=\"{tablero}\"", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));

        // Ana con el 3: casillas del 1 al 3, con su nombre corto en la suya
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarParticipante/{id}", Formulario(await TokenAsync(admin, detalle),
            ("clienteId", ana.ToString(CultureInfo.InvariantCulture)), ("numero", "3")))).StatusCode);
        var conAna = WebUtility.HtmlDecode(await admin.GetStringAsync(tablero));
        Assert.Contains("id=\"n-3\"", conAna);
        Assert.DoesNotContain("id=\"n-4\"", conAna);
        Assert.Contains($"Ana{marca} P.", conAna);
        Assert.Contains($"aria-label=\"Número 3: ocupado, Ana{marca} Pérez\"", conAna);
        Assert.Contains("aria-label=\"Número 1: libre\"", conAna);

        // Talonario del 1 al 20: aparecen los libres hasta el 20
        var talonario = await admin.PostAsync($"/admin/Sorteos/Talonario/{id}", Formulario(await TokenAsync(admin, tablero), ("hasta", "20")));
        Assert.Equal(HttpStatusCode.Redirect, talonario.StatusCode);
        Assert.Equal(tablero, talonario.Headers.Location!.OriginalString);
        var conTalonario = WebUtility.HtmlDecode(await admin.GetStringAsync(tablero));
        Assert.Contains("Talonario guardado: del 1 al 20.", conTalonario);
        Assert.Contains("id=\"n-20\"", conTalonario);
        Assert.Contains("números en el talonario", conTalonario);
        Assert.Contains("5 % del talonario ocupado", conTalonario);

        // Apuntar el 12 desde el tablero, con nombre; el mismo número otra vez no se pisa
        var apuntado = await admin.PostAsync($"/admin/Sorteos/ApuntarNumero/{id}", Formulario(await TokenAsync(admin, tablero), ("numero", "12"), ("nombre", "Lola Martín")));
        Assert.Equal(HttpStatusCode.Redirect, apuntado.StatusCode);
        Assert.Equal($"{tablero}#n-12", apuntado.Headers.Location!.OriginalString);
        var conLola = WebUtility.HtmlDecode(await admin.GetStringAsync(tablero));
        Assert.Contains("Número 12 apuntado para Lola Martín.", conLola);
        Assert.Contains("Lola M.", conLola);
        await admin.PostAsync($"/admin/Sorteos/ApuntarNumero/{id}", Formulario(await TokenAsync(admin, tablero), ("numero", "12"), ("nombre", "Otra persona")));
        Assert.Contains("El número 12 ya lo tiene alguien.", WebUtility.HtmlDecode(await admin.GetStringAsync(tablero)));
        Assert.Contains("Participantes · 2", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));

        async Task<HttpResponseMessage> GuardarParcial(string accion, params (string, string)[] campos)
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Post, $"/admin/Sorteos/{accion}/{id}");
            peticion.Headers.Add("X-Tablero-Parcial", "1");
            peticion.Headers.Accept.ParseAdd("application/json, text/html");
            peticion.Content = Formulario(await TokenAsync(admin, tablero), campos);
            return await admin.SendAsync(peticion);
        }

        using var talonarioParcial = await GuardarParcial("Talonario", ("hasta", "100"));
        Assert.Equal(HttpStatusCode.OK, talonarioParcial.StatusCode);
        var contenido = WebUtility.HtmlDecode(await talonarioParcial.Content.ReadAsStringAsync());
        Assert.Contains("data-tablero-contenido", contenido);
        Assert.Contains("id=\"n-100\"", contenido);
        Assert.DoesNotContain("<html", contenido);
        Assert.DoesNotContain("__RequestVerificationToken", contenido);

        using var apuntadoParcial = await GuardarParcial("ApuntarNumero", ("numero", "91"), ("nombre", "María Díaz"));
        Assert.Equal(HttpStatusCode.OK, apuntadoParcial.StatusCode);
        var conMaria = WebUtility.HtmlDecode(await apuntadoParcial.Content.ReadAsStringAsync());
        Assert.Contains("Número 91 apuntado para María Díaz.", conMaria);
        Assert.Contains("aria-label=\"Número 91: ocupado, María Díaz\"", conMaria);

        using var repetidoParcial = await GuardarParcial("ApuntarNumero", ("numero", "91"), ("nombre", "Otra persona"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetidoParcial.StatusCode);
        using var error = System.Text.Json.JsonDocument.Parse(await repetidoParcial.Content.ReadAsStringAsync());
        Assert.Equal("El número 91 ya lo tiene alguien.", error.RootElement.GetProperty("mensaje").GetString());

        using var ultimaOcupada = await GuardarParcial("ApuntarNumero", ("numero", "99"), ("nombre", "Elena"));
        Assert.Equal(HttpStatusCode.OK, ultimaOcupada.StatusCode);
        using var ampliado = await GuardarParcial("Talonario", ("hasta", "101"));
        Assert.Equal(HttpStatusCode.OK, ampliado.StatusCode);
        var talonarioAmpliado = await ampliado.Content.ReadAsStringAsync();
        Assert.Contains("id=\"n-101\"", talonarioAmpliado);
        Assert.Contains("data-hasta=\"101\"", talonarioAmpliado);

        using var reducido = await GuardarParcial("Talonario", ("hasta", "100"));
        Assert.Equal(HttpStatusCode.OK, reducido.StatusCode);
        var talonarioReducido = await reducido.Content.ReadAsStringAsync();
        Assert.Contains("data-hasta=\"100\"", talonarioReducido);
        Assert.DoesNotContain("id=\"n-101\"", talonarioReducido);

        using var bloqueado = await GuardarParcial("Talonario", ("hasta", "95"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bloqueado.StatusCode);
        using var errorTalonario = System.Text.Json.JsonDocument.Parse(await bloqueado.Content.ReadAsStringAsync());
        Assert.Equal("hasta", errorTalonario.RootElement.GetProperty("campo").GetString());
        Assert.Contains("La papeleta 99 está ocupada", errorTalonario.RootElement.GetProperty("mensaje").GetString());
        var persistido = await admin.GetStringAsync(tablero);
        Assert.Contains("data-hasta=\"100\"", persistido);
        Assert.Contains("id=\"n-99\"", persistido);
        Assert.DoesNotContain("id=\"n-101\"", persistido);
    }

    [Fact]
    public async Task El_anuncio_enseña_su_estado_se_cambia_y_se_deja_de_mostrar_en_la_web()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, detalle) = await SorteoConPremioAsync(admin, marca);
        var hoy = DateTime.Today;

        // Anunciado desde hoy: en lugar del formulario, el estado y los dos botones (dejar de mostrar y finalizar)
        Assert.Contains($"action=\"/admin/Sorteos/Anunciar/{id}\"", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/Anunciar/{id}", Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", $"Participa con tu visita {marca}"), ("TextoAnuncioEn", $"Join with your visit {marca}"),
            ("DesdeAnuncio", hoy.ToString("yyyy-MM-dd")), ("HastaAnuncio", hoy.AddDays(5).ToString("yyyy-MM-dd"))))).StatusCode);
        var enLaWeb = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("En la web ahora", enLaWeb);
        Assert.Contains($"Se ve hasta el {hoy.AddDays(5):dd/MM/yyyy}", enLaWeb);
        Assert.Contains("Dejar de mostrar en la web", enLaWeb);
        Assert.Contains("Finalizar el sorteo", enLaWeb);
        Assert.Contains("data-confirmar-titulo=\"¿Dejar de mostrarlo en la web?\"", enLaWeb);
        Assert.DoesNotContain($"action=\"/admin/Sorteos/Anunciar/{id}\"", enLaWeb);
        var anuncioId = Regex.Match(enLaWeb, $@"/admin/Sorteos/TerminarAnuncio/{id}\?anuncioId=(\d+)").Groups[1].Value;
        Assert.NotEmpty(anuncioId);

        // Cambiar el texto y las fechas: la web enseña el nuevo; con las fechas al revés no se cambia
        var cambio = $"/admin/Sorteos/CambiarAnuncio/{id}?anuncioId={anuncioId}";
        var cambiado = await admin.PostAsync(cambio, Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", $"Nuevo texto {marca}"), ("TextoAnuncioEn", $"New text {marca}"),
            ("DesdeAnuncio", hoy.ToString("yyyy-MM-dd")), ("HastaAnuncio", hoy.AddDays(9).ToString("yyyy-MM-dd"))));
        Assert.Equal(HttpStatusCode.Redirect, cambiado.StatusCode);
        Assert.EndsWith("#anuncios", cambiado.Headers.Location!.OriginalString);
        var conCambio = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Anuncio cambiado. La web ya enseña el texto y las fechas nuevos.", conCambio);
        Assert.Contains($"Se ve hasta el {hoy.AddDays(9):dd/MM/yyyy}", conCambio);
        Assert.Contains($"Nuevo texto {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos")));
        var alReves = await admin.PostAsync(cambio, Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", $"Otro texto {marca}"), ("TextoAnuncioEn", $"Other text {marca}"),
            ("DesdeAnuncio", hoy.AddDays(5).ToString("yyyy-MM-dd")), ("HastaAnuncio", hoy.ToString("yyyy-MM-dd"))));
        Assert.Equal(HttpStatusCode.OK, alReves.StatusCode);
        Assert.Contains("La fecha de fin tiene que ser posterior a la de inicio.", WebUtility.HtmlDecode(await alReves.Content.ReadAsStringAsync()));
        Assert.DoesNotContain($"Otro texto {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos")));

        // Dejar de mostrarlo: la web ya no lo enseña y vuelve el formulario para anunciarlo otra vez
        var terminado = await admin.PostAsync($"/admin/Sorteos/TerminarAnuncio/{id}?anuncioId={anuncioId}", Formulario(await TokenAsync(admin, detalle)));
        Assert.Equal(HttpStatusCode.Redirect, terminado.StatusCode);
        var sinAnuncio = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Listo: la web ya no enseña este sorteo.", sinAnuncio);
        Assert.DoesNotContain("En la web ahora", sinAnuncio);
        Assert.Contains($"action=\"/admin/Sorteos/Anunciar/{id}\"", sinAnuncio);
        Assert.DoesNotContain($"Nuevo texto {marca}", WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos")));
    }

    [Fact]
    public async Task El_publico_consulta_papeletas_y_fotos_solo_del_anuncio_vigente()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "lucia-fotos-sorteo-" + Guid.NewGuid().ToString("N"));
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena, new() { ["FotosSorteos:Carpeta"] = carpeta });
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, detalle) = await SorteoConPremioAsync(admin, marca);
        var cliente = await ClienteAsync($"ClientePrivado{marca}", "+34611000031");
        var hoy = DateTime.Today;

        async Task Publicar(DateTime desde, DateTime hasta) => Assert.Equal(HttpStatusCode.Redirect,
            (await admin.PostAsync($"/admin/Sorteos/Anunciar/{id}", Formulario(await TokenAsync(admin, detalle),
                ("TextoAnuncio", "Elige tus papeletas en el salón."), ("TextoAnuncioEn", "Choose your tickets at the salon."),
                ("DesdeAnuncio", desde.ToString("yyyy-MM-dd")), ("HastaAnuncio", hasta.ToString("yyyy-MM-dd"))))).StatusCode);

        async Task SubirFotos(params HttpContent[] imagenes)
        {
            using var formulario = new MultipartFormDataContent();
            formulario.Add(new StringContent(await TokenAsync(admin, detalle)), "__RequestVerificationToken");
            foreach (var imagen in imagenes)
                formulario.Add(imagen, "fotos", "premio.png");
            using var respuesta = await admin.PostAsync($"/admin/Sorteos/AgregarFotos/{id}", formulario);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        }

        static HttpContent Foto()
        {
            using var mapa = new SkiaSharp.SKBitmap(64, 64);
            mapa.Erase(SkiaSharp.SKColors.Olive);
            using var imagen = SkiaSharp.SKImage.FromBitmap(mapa);
            using var png = imagen.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            return new ByteArrayContent(png.ToArray());
        }

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarParticipante/{id}", Formulario(await TokenAsync(admin, detalle),
            ("clienteId", cliente.ToString(CultureInfo.InvariantCulture)), ("numero", "3")))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarNumeros/{id}", Formulario(await TokenAsync(admin, detalle),
            ("numeros", $"105 NombrePrivado{marca}")))).StatusCode);

        await SubirFotos(Foto(), new StringContent("no es una foto"));
        Assert.Contains("Sube una foto JPG, PNG o WebP válida", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
        Assert.Empty(Directory.GetFiles(carpeta));
        await SubirFotos(Foto(), Foto());
        Assert.Contains("Fotos guardadas.", await admin.GetStringAsync(detalle));

        await Publicar(hoy.AddDays(1), hoy.AddDays(2));
        await Publicar(hoy, hoy);
        await using var db = fixture.Bd.Contexto();
        var sorteoId = int.Parse(id, CultureInfo.InvariantCulture);
        var anuncios = await db.AnunciosSorteos.Where(a => a.SorteoId == sorteoId).OrderBy(a => a.Desde).Select(a => a.Id).ToListAsync();
        var fotos = await db.Set<PeluqueriaLucia.Domain.Sorteos.FotoSorteo>().Where(f => f.SorteoId == sorteoId)
            .OrderBy(f => f.Orden).Select(f => f.Id).ToListAsync();
        Assert.Equal(2, fotos.Count);
        var ruta = $"/sorteos/{anuncios[0]}";
        var fotoPublica = $"{ruta}/foto/{fotos[0]}";
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/sorteos/{anuncios[1]}/tablero")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"/sorteos/{anuncios[1]}/foto/{fotos[0]}")).StatusCode);
        Assert.False((await publico.PostAsync($"{ruta}/tablero", new StringContent(""))).IsSuccessStatusCode);

        var portada = await publico.GetStringAsync("/sorteos");
        Assert.Contains($"href=\"{ruta}/tablero\"", portada);
        Assert.Contains($"src=\"{fotoPublica}\"", portada);
        var respuesta = await publico.GetAsync($"{ruta}/tablero");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
        var tablero = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Contains("Elige tus papeletas en el salón.", tablero);
        Assert.Contains("Participantes con ficha</dt><dd>1", tablero);
        Assert.Contains("Papeletas asignadas</dt><dd>2", tablero);
        Assert.Contains("Papeletas libres</dt><dd>103", tablero);
        Assert.Contains("class=\"is-ocupada\" id=\"papeleta-3\"", tablero);
        Assert.Contains("class=\"is-libre\" id=\"papeleta-4\"", tablero);
        Assert.DoesNotContain("id=\"papeleta-105\"", tablero);
        Assert.DoesNotContain($"ClientePrivado{marca}", tablero);
        Assert.DoesNotContain("611000031", tablero);
        Assert.Contains($"src=\"{ruta}/foto/{fotos[1]}\"", tablero);
        var paginaDos = WebUtility.HtmlDecode(await publico.GetStringAsync($"/en{ruta}/tablero?pagina=2"));
        Assert.Contains("Choose your tickets at the salon.", paginaDos);
        Assert.Contains("class=\"is-ocupada\" id=\"papeleta-105\"", paginaDos);
        Assert.Contains($"/en{ruta}/tablero?pagina=1", paginaDos);
        Assert.DoesNotContain($"NombrePrivado{marca}", paginaDos);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"{ruta}/tablero?pagina=3")).StatusCode);
        using var fotoDescargada = await publico.GetAsync(fotoPublica);
        Assert.Equal(HttpStatusCode.OK, fotoDescargada.StatusCode);
        Assert.Equal("image/jpeg", fotoDescargada.Content.Headers.ContentType!.MediaType);
        Assert.True(fotoDescargada.Headers.CacheControl!.NoStore);

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/QuitarFoto/{id}", Formulario(await TokenAsync(admin, detalle),
            ("fotoId", fotos[0].ToString())))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync(fotoPublica)).StatusCode);
        Assert.Contains($"src=\"{ruta}/foto/{fotos[1]}\"", await publico.GetStringAsync("/sorteos"));
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/TerminarAnuncio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("anuncioId", anuncios[0].ToString(CultureInfo.InvariantCulture))))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"{ruta}/tablero")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publico.GetAsync($"{ruta}/foto/{fotos[1]}")).StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/Eliminar/{id}", Formulario(await TokenAsync(admin, detalle)))).StatusCode);
        Assert.Empty(Directory.GetFiles(carpeta));
        Directory.Delete(carpeta);
    }

    /// <summary>Un sorteo abierto con un servicio de premio, para las pruebas del tablero y del anuncio.</summary>
    [Fact]
    public async Task El_aviso_resume_el_sorteo_y_como_participar_se_escribe_en_el_panel_y_se_abre_en_la_web()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        using var publico = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (id, detalle) = await SorteoConPremioAsync(admin, marca);
        var tinte = await ServicioAsync($"Tinte {marca}");
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarPremio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("premio", $"Servicio-{tinte}"), ("cantidad", "1")))).StatusCode);
        var editar = $"/admin/Sorteos/Editar/{id}";
        Assert.Contains("name=\"ComoParticipar\"", await admin.GetStringAsync(editar));
        // El aviso enseña el sorteo más próximo: con la fecha de ayer, este va primero aunque otras pruebas anuncien los suyos
        (string, string)[] Campos(params (string, string)[] extra) =>
            [("Titulo", $"Sorteo {marca}"), ("TituloEn", $"Giveaway {marca}"), ("FechaSorteo", DateTime.Today.AddDays(-1).ToString("yyyy-MM-ddT18:00")), .. extra];

        // Se escribe en el panel, en los dos idiomas, y respeta los saltos de línea
        var sinIngles = await admin.PostAsync(editar, Formulario(await TokenAsync(admin, editar), Campos(("ComoParticipar", "En el salón"))));
        Assert.Equal(HttpStatusCode.OK, sinIngles.StatusCode);
        Assert.Contains("Escribe también cómo participar en inglés.", WebUtility.HtmlDecode(await sinIngles.Content.ReadAsStringAsync()));
        var guardado = await admin.PostAsync(editar, Formulario(await TokenAsync(admin, editar), Campos(
            ("ComoParticipar", $"Elige tu número {marca} en el salón.\r\nCada número cuesta 3 €."),
            ("ComoParticiparEn", $"Pick your number {marca} at the salon.\r\nEach number costs €3."))));
        Assert.Equal(HttpStatusCode.Redirect, guardado.StatusCode);
        Assert.Contains($"Elige tu número {marca} en el salón.\nCada número cuesta 3 €.", WebUtility.HtmlDecode(await admin.GetStringAsync(detalle)));
        Assert.Contains($"Pick your number {marca} at the salon.", WebUtility.HtmlDecode(await admin.GetStringAsync(editar)));
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/Anunciar/{id}", Formulario(await TokenAsync(admin, detalle),
            ("TextoAnuncio", $"Participa {marca}"), ("TextoAnuncioEn", $"Join {marca}"),
            ("DesdeAnuncio", DateTime.Today.ToString("yyyy-MM-dd")), ("HastaAnuncio", DateTime.Today.AddDays(3).ToString("yyyy-MM-dd"))))).StatusCode);

        // El aviso flotante es un resumen: el primer premio y cuántos más, la fecha y el enlace a la hoja, con su script
        var portada = WebUtility.HtmlDecode(await publico.GetStringAsync("/"));
        var aviso = Regex.Match(portada, "<aside class=\"aviso-sorteo.*?</aside>", RegexOptions.Singleline).Value;
        Assert.Contains($"Sorteo {marca}", aviso);
        Assert.Contains($"Corte {marca} y 1 premio más", aviso);
        Assert.DoesNotContain($"Tinte {marca}", aviso);
        var hoja = Regex.Match(aviso, "data-como-participar=\"(como-participar-(\\d+))\"");
        Assert.True(hoja.Success);
        var anuncioId = hoja.Groups[2].Value;
        Assert.Contains($"<dialog class=\"hoja-sorteo\" id=\"{hoja.Groups[1].Value}\"", portada);
        Assert.Contains($"Elige tu número {marca} en el salón.", portada);
        Assert.Contains("/js/como-participar.js", portada);

        // En la página de sorteos, el botón va en la tarjeta; sin JavaScript lleva al apartado del tablero que lo explica
        var pagina = WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos"));
        Assert.Contains($"data-como-participar=\"{hoja.Groups[1].Value}\"", pagina);
        Assert.Contains($"href=\"/sorteos/{anuncioId}/tablero#reglas-sorteo\"", pagina);
        Assert.Contains($"id=\"{hoja.Groups[1].Value}\"", pagina);
        Assert.Contains("/js/como-participar.js", pagina);
        var ingles = WebUtility.HtmlDecode(await publico.GetStringAsync("/en/sorteos"));
        Assert.Contains("How to enter", ingles);
        Assert.Contains($"Pick your number {marca} at the salon.", ingles);
        Assert.Contains($"Elige tu número {marca} en el salón.", WebUtility.HtmlDecode(await publico.GetStringAsync($"/sorteos/{anuncioId}/tablero")));

        // Sin texto, ni botón ni hoja
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync(editar, Formulario(await TokenAsync(admin, editar), Campos()))).StatusCode);
        var sinTexto = WebUtility.HtmlDecode(await publico.GetStringAsync("/sorteos"));
        Assert.DoesNotContain("data-como-participar", sinTexto);
        Assert.DoesNotContain("/js/como-participar.js", sinTexto);
        Assert.DoesNotContain("data-como-participar", WebUtility.HtmlDecode(await publico.GetStringAsync("/")));

        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/TerminarAnuncio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("anuncioId", anuncioId)))).StatusCode);
    }

    private async Task<(string Id, string Detalle)> SorteoConPremioAsync(HttpClient admin, string marca)
    {
        var servicio = await ServicioAsync($"Corte {marca}");
        var creado = await admin.PostAsync("/admin/Sorteos/Nuevo", Formulario(await TokenAsync(admin, "/admin/Sorteos/Nuevo"),
            ("Titulo", $"Sorteo {marca}"), ("TituloEn", $"Giveaway {marca}"), ("FechaSorteo", DateTime.Today.AddDays(5).ToString("yyyy-MM-ddT18:00"))));
        Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);
        var detalle = creado.Headers.Location!.OriginalString.Split('#')[0];
        var id = detalle[(detalle.LastIndexOf('/') + 1)..];
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync($"/admin/Sorteos/AgregarPremio/{id}", Formulario(await TokenAsync(admin, detalle),
            ("premio", $"Servicio-{servicio}"), ("cantidad", "1")))).StatusCode);
        return (id, detalle);
    }

    private async Task<int> ServicioAsync(string nombre)
    {
        await using var db = fixture.Bd.Contexto();
        var servicio = Servicio.Crear(nombre, 25m, Sexo.Mujer, DateTime.Now, nombre + " (en)");
        db.Add(servicio);
        await db.SaveChangesAsync();
        return servicio.Id;
    }

    private async Task<int> ClienteAsync(string nombre, string telefono)
    {
        await using var db = fixture.Bd.Contexto();
        var cliente = Cliente.Crear(nombre, "Pérez", null, telefono, Sexo.Mujer, DateTime.Now);
        db.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    private async Task<int> ProductoAsync()
    {
        await using var db = fixture.Bd.Contexto();
        var categoria = CategoriaProducto.Crear("Costes " + Guid.NewGuid().ToString("N")[..8], DateTime.Now);
        var producto = Producto.Crear(new FichaProducto("COS-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), null, "Mascarilla de coste", null, null, 20m, 10m, 1), categoria, DateTime.Now);
        db.Add(producto);
        await db.SaveChangesAsync();
        return producto.Id;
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
