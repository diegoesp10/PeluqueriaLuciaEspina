using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

public sealed class BonosWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    [Fact]
    public async Task Un_bono_se_crea_se_da_se_cobra_y_se_gasta_contando_lo_que_queda()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var marca = Guid.NewGuid().ToString("N")[..6];
        var (clienteId, corte, lavado) = await ClienteYServiciosAsync(marca);
        var nombre = $"Bono cuidado {marca}";

        // Con 4 servicios y solo 3 cortes elegidos queda un hueco: se guarda con aviso y aún no se puede dar
        var creado = await admin.PostAsync("/admin/Bonos/Nuevo", Formulario(await TokenAsync(admin, "/admin/Bonos/Nuevo"),
            ("Nombre", nombre), ("Sexo", "Mujer"), ("Servicios", "4"), ("Componentes[0].ServicioId", Texto(corte)), ("Componentes[0].Cantidad", "3")));
        Assert.Equal(HttpStatusCode.Redirect, creado.StatusCode);
        var catalogo = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Catalogo?q={marca}"));
        Assert.Contains($"«{nombre}» creado, pero le falta 1 servicio por elegir", catalogo);
        Assert.Contains("Falta 1 por elegir", catalogo);
        var bonoId = await BonoAsync(nombre);
        Assert.DoesNotContain($"value=\"{bonoId}\"", WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Clientes/Detalle/{clienteId}")));

        // Al llenar el hueco se completa; el precio sugerido es lo que costarían por separado: 3 × 18 + 10
        var editado = await admin.PostAsync($"/admin/Bonos/Editar/{bonoId}", Formulario(await TokenAsync(admin, $"/admin/Bonos/Editar/{bonoId}"),
            ("Nombre", nombre), ("Sexo", "Mujer"), ("Servicios", "4"), ("Componentes[0].ServicioId", Texto(corte)), ("Componentes[0].Cantidad", "3"),
            ("Componentes[1].ServicioId", Texto(lavado)), ("Componentes[1].Cantidad", "1")));
        Assert.Equal(HttpStatusCode.Redirect, editado.StatusCode);
        var editor = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Bonos/Editar/{bonoId}"));
        Assert.Contains("data-bono-precio>64,00", editor);
        Assert.Contains("4 servicios</span>", editor);
        // Los bonos no se ofrecen como un servicio más en las visitas
        Assert.DoesNotContain(nombre, await admin.GetStringAsync("/admin/Visitas/Nueva"));

        var ficha = $"/admin/Clientes/Detalle/{clienteId}";
        Assert.Contains($"<option value=\"{bonoId}\" data-precio=\"64,00\">", WebUtility.HtmlDecode(await admin.GetStringAsync(ficha)));

        // Se da a 55 € y se cobra con su propia visita
        var dado = await admin.PostAsync("/admin/Bonos/Dar", Formulario(await TokenAsync(admin, ficha),
            ("clienteId", Texto(clienteId)), ("bonoId", Texto(bonoId)), ("precio", "55")));
        Assert.Equal(HttpStatusCode.Redirect, dado.StatusCode);
        var venta = dado.Headers.Location!.OriginalString;
        var ventaId = venta[(venta.LastIndexOf('/') + 1)..];
        var paginaVenta = WebUtility.HtmlDecode(await admin.GetStringAsync(venta));
        Assert.Contains("Bono de 4 servicios: desde hoy puede pagar con él", paginaVenta);
        var lineaVenta = Regex.Match(paginaVenta, @"name=""PreciosServicios\[(\d+)\]"" value=""55,00""").Groups[1].Value;
        Assert.NotEmpty(lineaVenta);
        var cobrada = await admin.PostAsync($"/admin/Visitas/Cobrar/{ventaId}", Formulario(await TokenAsync(admin, venta),
            ($"PreciosServicios[{lineaVenta}]", "55,00"), ("FormaPago", "Efectivo")));
        Assert.Equal(HttpStatusCode.Redirect, cobrada.StatusCode);

        // Otra visita con un corte: se paga con el bono y no se cobra
        var registrada = await admin.PostAsync("/admin/Visitas/Nueva", Formulario(await TokenAsync(admin, "/admin/Visitas/Nueva"),
            ("ClienteId", Texto(clienteId)), ("Fecha", DateTime.Now.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("FormaPago", "Efectivo"),
            ("Servicios", Texto(corte)), ("Accion", "cobrar")));
        var detalle = registrada.Headers.Location!.OriginalString;
        var visitaId = detalle[(detalle.LastIndexOf('/') + 1)..];
        var pendiente = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Con bono · quedan 4", pendiente);
        var pagar = Regex.Match(pendiente, @"formaction=""/admin/Visitas/PagarConBono/\d+\?lineaId=(\d+)&bonoId=(\d+)""");
        Assert.True(pagar.Success);
        Assert.Contains("Pagar con bono · quedan 3", pendiente);

        var pagado = await admin.PostAsync($"/admin/Visitas/PagarConBono/{visitaId}?lineaId={pagar.Groups[1].Value}&bonoId={pagar.Groups[2].Value}",
            Formulario(await TokenAsync(admin, detalle), ($"PreciosServicios[{pagar.Groups[1].Value}]", "18,00"), ("FormaPago", "Efectivo")));
        Assert.Equal(HttpStatusCode.Redirect, pagado.StatusCode);
        var conBono = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains($"Pagado con {nombre}", conBono);
        Assert.DoesNotContain($"PreciosServicios[{pagar.Groups[1].Value}]", conBono);
        Assert.Contains("Cobrar 0,00", conBono);

        // La ficha cuenta lo libre de cada servicio y lo gastado; la lista lo distingue y lo filtra
        var conUso = WebUtility.HtmlDecode(await admin.GetStringAsync(ficha));
        Assert.Contains("Con bono · quedan 3", conUso);
        Assert.Contains("2 de 3 libres", conUso);
        Assert.Contains("1 de 1 libres", conUso);
        Assert.Contains("Gastados · 1", conUso);
        Assert.Contains("Visita sin cobrar", conUso);
        var lista = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Clientes?bono=true&q=Bono{marca}"));
        Assert.Contains("Bono · quedan 3", lista);
        Assert.Contains("avatar-bono", lista);

        var cobro = await admin.PostAsync($"/admin/Visitas/Cobrar/{visitaId}", Formulario(await TokenAsync(admin, detalle), ("FormaPago", "Efectivo")));
        Assert.Equal(HttpStatusCode.Redirect, cobro.StatusCode);
        Assert.Contains("(bono)", WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/Visitas/Ticket/{visitaId}")));

        // Un bono dado y aún sin cobrar se va con su visita; el del catálogo, ya dado, se archiva en vez de borrarse
        var otro = await admin.PostAsync("/admin/Bonos/Dar", Formulario(await TokenAsync(admin, ficha),
            ("clienteId", Texto(clienteId)), ("bonoId", Texto(bonoId)), ("precio", "")));
        var otraVenta = otro.Headers.Location!.OriginalString;
        Assert.Equal(2, await BonosDelClienteAsync(clienteId));
        var borrada = await admin.PostAsync($"/admin/Visitas/Eliminar/{otraVenta[(otraVenta.LastIndexOf('/') + 1)..]}", Formulario(await TokenAsync(admin, otraVenta)));
        Assert.Equal(HttpStatusCode.Redirect, borrada.StatusCode);
        Assert.Equal(1, await BonosDelClienteAsync(clienteId));

        var archivado = await admin.PostAsync($"/admin/Bonos/Eliminar/{bonoId}", Formulario(await TokenAsync(admin, $"/admin/Bonos/Editar/{bonoId}")));
        Assert.Equal(HttpStatusCode.Redirect, archivado.StatusCode);
        Assert.Contains("se ha archivado en lugar de borrarse", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/Catalogo")));
        await using var db = fixture.Bd.Contexto();
        Assert.False(await db.Servicios.Where(s => s.Id == bonoId).Select(s => s.Activo).SingleAsync());
    }

    [Fact]
    public async Task El_bono_activo_se_ve_al_generar_la_visita_y_se_descuenta_ahi_mismo()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var (clienteId, corte, lavado) = await ClienteYServiciosAsync(Guid.NewGuid().ToString("N")[..6]);
        Assert.DoesNotContain("Bono activo", await admin.GetStringAsync($"/admin/Visitas/Nueva?clienteId={clienteId}"));
        Assert.DoesNotContain("<article", await admin.GetStringAsync($"/admin/Visitas/Bonos?clienteId={clienteId}"));
        await DarBonoAsync(clienteId, (corte, 2), (lavado, 1));

        // Igual al abrir la visita desde la ficha que al elegir el cliente en ella
        foreach (var ruta in new[] { $"/admin/Visitas/Nueva?clienteId={clienteId}", $"/admin/Visitas/Bonos?clienteId={clienteId}" })
        {
            var pagina = WebUtility.HtmlDecode(await admin.GetStringAsync(ruta));
            Assert.Contains("Bono activo desde el", pagina);
            Assert.Contains("quedan 2", pagina);
            Assert.Contains("queda 1", pagina);
            Assert.Equal([Texto(corte), Texto(lavado)], Regex.Matches(pagina, "name=\"ConBono\" value=\"(\\d+)\"").Select(m => m.Groups[1].Value));
        }

        // Un error al guardar conserva lo que se iba a descontar
        var sinFecha = await admin.PostAsync("/admin/Visitas/Nueva", Formulario(await TokenAsync(admin, "/admin/Visitas/Nueva"),
            ("ClienteId", Texto(clienteId)), ("Fecha", ""), ("FormaPago", "Efectivo"), ("Servicios", Texto(corte)), ("ConBono", Texto(corte))));
        Assert.Matches($"name=\"ConBono\" value=\"{corte}\" checked", await sinFecha.Content.ReadAsStringAsync());

        var registrada = await admin.PostAsync("/admin/Visitas/Nueva", Formulario(await TokenAsync(admin, "/admin/Visitas/Nueva"),
            ("ClienteId", Texto(clienteId)), ("Fecha", DateTime.Now.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("FormaPago", "Efectivo"),
            ("Servicios", Texto(corte)), ("ConBono", Texto(corte)), ("Accion", "cobrar")));
        Assert.Equal(HttpStatusCode.Redirect, registrada.StatusCode);
        var detalle = registrada.Headers.Location!.OriginalString;
        var pendiente = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Contains("Pagado con Bono de prueba", pendiente);
        Assert.Contains("Cobrar 0,00", pendiente);

        // En la visita ya abierta (también la de una cita) se descuenta otro servicio sin añadirlo antes. El navegador envía
        // también el desplegable «Añadir un servicio», con el mismo nombre y vacío
        var descontar = Regex.Match(pendiente, $"formaction=\"(/admin/Visitas/DescontarBono/\\d+\\?servicioId={lavado})\"");
        Assert.True(descontar.Success);
        var descontado = await admin.PostAsync(descontar.Groups[1].Value, Formulario(await TokenAsync(admin, detalle), ("FormaPago", "Efectivo"), ("ServicioId", "")));
        Assert.Equal(HttpStatusCode.Redirect, descontado.StatusCode);
        var conLavado = WebUtility.HtmlDecode(await admin.GetStringAsync(detalle));
        Assert.Equal(2, Regex.Count(conLavado, "Pagado con Bono de prueba"));
        Assert.Contains("Con bono · queda 1", conLavado);
        Assert.DoesNotContain($"servicioId={lavado}\"", conLavado);

        // Gastado del todo, deja de salir
        await admin.PostAsync($"{detalle.Replace("Detalle", "DescontarBono")}?servicioId={corte}", Formulario(await TokenAsync(admin, detalle), ("FormaPago", "Efectivo"), ("ServicioId", "")));
        Assert.DoesNotContain("Bono activo", await admin.GetStringAsync(detalle));
        Assert.DoesNotContain("Bono activo", await admin.GetStringAsync($"/admin/Visitas/Nueva?clienteId={clienteId}"));

        using var anonimo = fabrica.Cliente();
        Assert.Equal(HttpStatusCode.Redirect, (await anonimo.GetAsync($"/admin/Visitas/Bonos?clienteId={clienteId}")).StatusCode);
    }

    private async Task DarBonoAsync(int clienteId, params (int Servicio, int Cantidad)[] servicios)
    {
        await using var db = fixture.Bd.Contexto();
        var componentes = servicios.Select(s => (db.Servicios.Single(x => x.Id == s.Servicio), s.Cantidad)).ToList();
        var bono = Servicio.CrearBono("Bono de prueba", Sexo.Mujer, null, componentes, DateTime.Now);
        db.Add(bono);
        await db.SaveChangesAsync();
        db.Add(Domain.Bonos.BonoCliente.Dar(db.Clientes.Single(c => c.Id == clienteId), bono, 30m, DateTime.Now));
        await db.SaveChangesAsync();
    }

    private static string Texto(int numero) => numero.ToString(CultureInfo.InvariantCulture);

    private async Task<(int Cliente, int Corte, int Lavado)> ClienteYServiciosAsync(string marca)
    {
        await using var db = fixture.Bd.Contexto();
        var cliente = Cliente.Crear($"Bono{marca}", "Web", null, null, Sexo.Mujer, DateTime.Now);
        var corte = Servicio.Crear($"Corte {marca}", 18m, Sexo.Mujer, DateTime.Now, "Cut");
        var lavado = Servicio.Crear($"Lavado {marca}", 10m, Sexo.Mujer, DateTime.Now, "Wash");
        db.AddRange(cliente, corte, lavado);
        await db.SaveChangesAsync();
        return (cliente.Id, corte.Id, lavado.Id);
    }

    private async Task<int> BonoAsync(string nombre)
    {
        await using var db = fixture.Bd.Contexto();
        return await db.Servicios.Where(s => s.EsBono && s.Nombre == nombre).Select(s => s.Id).SingleAsync();
    }

    private async Task<int> BonosDelClienteAsync(int clienteId)
    {
        await using var db = fixture.Bd.Contexto();
        return await db.BonosClientes.CountAsync(b => b.ClienteId == clienteId);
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
