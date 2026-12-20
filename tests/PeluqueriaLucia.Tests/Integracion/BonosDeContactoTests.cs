using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Infrastructure.Exportacion;
using PeluqueriaLucia.Infrastructure.Persistencia;

namespace PeluqueriaLucia.Tests.Integracion;

/// <summary>Qué bono está activo y qué le queda, igual en el panel que en la web pública.</summary>
public sealed class BonosDeContactoTests : IAsyncLifetime
{
    private const string Movil = "612345678";
    private const string Correo = "ana@example.test";
    private BaseDeDatosPrueba _bd = null!;

    public async Task InitializeAsync() => _bd = await BaseDeDatosPrueba.CrearAsync();

    public async Task DisposeAsync() => await _bd.DisposeAsync();

    [Fact]
    public async Task Con_el_movil_y_el_correo_de_la_misma_ficha_salen_los_servicios_que_le_quedan()
    {
        var (corte, lavado) = await ServiciosAsync();
        var ana = await ClienteAsync("Ana", Movil, Correo);
        await DarAsync(ana, (corte, 2), (lavado, 1));
        await DarAsync(ana, (corte, 3));
        await GastarAsync(ana, corte);
        await GastarAsync(ana, lavado);

        // Suma sus bonos, sin lo gastado; el móvil y el correo, escritos de cualquier manera
        var quedan = Assert.Single(await Bonos().PorGastarDeContactoAsync("+34 612 345 678", " ANA@Example.test "));
        Assert.Equal(("Corte", "Cut", 4), (quedan.Nombre, quedan.NombreEn, quedan.Quedan));
        Assert.Equal((4, 2), (await PanelQuedanAsync(ana), (await Bonos().DeClienteAsync(ana)).Count(b => b.Activo)));
    }

    [Fact]
    public async Task Un_solo_dato_otra_ficha_sin_bono_o_bono_agotado_no_devuelven_nada()
    {
        var (corte, _) = await ServiciosAsync();
        var ana = await ClienteAsync("Ana", Movil, Correo);
        await DarAsync(ana, (corte, 1));
        await ClienteAsync("Eva", "698765432", "eva@example.test");
        Assert.Single(await Bonos().PorGastarDeContactoAsync(Movil, Correo));

        foreach (var (telefono, correo) in new (string?, string?)[]
                 {
                     (Movil, null), (null, Correo), (Movil, ""), ("", Correo), (Movil, "no-es-un-correo"), ("985111222", Correo),
                     (Movil, "otra@example.test"), ("699999999", Correo), (Movil, "eva@example.test"), ("698765432", Correo), ("698765432", "eva@example.test"),
                 })
            Assert.Empty(await Bonos().PorGastarDeContactoAsync(telefono, correo));

        await GastarAsync(ana, corte);
        Assert.Empty(await Bonos().PorGastarDeContactoAsync(Movil, Correo));
        Assert.True(Assert.Single(await Bonos().DeClienteAsync(ana)).Agotado);
    }

    [Fact]
    public async Task Compartir_el_movil_no_lo_impide_pero_dos_fichas_con_los_dos_datos_si()
    {
        var (corte, _) = await ServiciosAsync();
        var ana = await ClienteAsync("Ana", Movil, Correo);
        await DarAsync(ana, (corte, 5));
        await ClienteAsync("Hija", Movil, "hija@example.test");
        Assert.Equal(5, Assert.Single(await Bonos().PorGastarDeContactoAsync(Movil, Correo)).Quedan);
        Assert.Empty(await Bonos().PorGastarDeContactoAsync(Movil, "hija@example.test"));

        await ClienteAsync("Ana repetida", Movil, Correo);
        Assert.Empty(await Bonos().PorGastarDeContactoAsync(Movil, Correo));
    }

    [Fact]
    public async Task Descontar_gasta_el_mas_antiguo_paga_lo_que_ya_esta_en_la_visita_y_si_no_lo_anade()
    {
        var (corte, lavado) = await ServiciosAsync();
        var ana = await ClienteAsync("Ana", Movil, Correo);
        var antiguo = await DarAsync(ana, (corte, 1));
        var nuevo = await DarAsync(ana, (corte, 2), (lavado, 1));

        var registrada = await Visitas().RegistrarAsync(new(ana, DateTime.Now, FormaPago.Efectivo, [corte, lavado], ConBono: [corte]));
        Assert.True(registrada.Exito, registrada.Error?.Mensaje);
        Assert.Equal([(corte, antiguo, 0m), (lavado, null, 10m)], await LineasAsync(registrada.Valor));

        // El lavado ya estaba sin pagar; el corte no, y se añade con el bono al que aún le quedan
        Assert.True((await Visitas().DescontarBonoAsync(registrada.Valor, lavado)).Exito);
        Assert.True((await Visitas().DescontarBonoAsync(registrada.Valor, corte)).Exito);
        Assert.Equal([(corte, antiguo, 0m), (lavado, nuevo, 0m), (corte, nuevo, 0m)], await LineasAsync(registrada.Valor));

        var agotado = await Visitas().DescontarBonoAsync(registrada.Valor, lavado);
        Assert.Equal("A este cliente ya no le queda «Lavado» en ningún bono.", agotado.Error?.Mensaje);
        // Con un bono que ya no tiene, la visita nueva no se guarda a medias ni se cobra sin avisar
        var sinBono = await ClienteAsync("Eva", "698765432", "eva@example.test");
        Assert.Contains("ya no le queda «Corte»", (await Visitas().RegistrarAsync(new(sinBono, DateTime.Now, FormaPago.Efectivo, [corte], ConBono: [corte]))).Error?.Mensaje);
        Assert.Equal(0, await _bd.EscalarAsync<int>($"SELECT COUNT(*) FROM ServiciosClientes WHERE ClienteId = {sinBono}"));
    }

    private BonosService Bonos()
    {
        var db = _bd.Contexto();
        return new(new ServicioRepositorio(db), new BonoClienteRepositorio(db), new ClienteRepositorio(db), db, TimeProvider.System);
    }

    private VisitasService Visitas()
    {
        var db = _bd.Contexto();
        return new(new VisitaRepositorio(db), new ClienteRepositorio(db), new ServicioRepositorio(db), new ProductoRepositorio(db),
            new ExportadorExcelVisitas(TimeProvider.System), db, TimeProvider.System, bonos: new BonoClienteRepositorio(db));
    }

    private async Task<int> PanelQuedanAsync(int clienteId) => (await Bonos().QuedanPorClienteAsync([clienteId])).GetValueOrDefault(clienteId);

    private async Task<IEnumerable<(int, int?, decimal)>> LineasAsync(int visitaId) =>
        (await Visitas().ObtenerAsync(visitaId))!.Lineas.OrderBy(l => l.Id).Select(l => (l.ServicioId, l.BonoClienteId, l.Precio));

    private async Task<(int Corte, int Lavado)> ServiciosAsync()
    {
        await using var db = _bd.Contexto();
        var corte = Servicio.Crear("Corte", 18m, Sexo.Mujer, DateTime.Now, "Cut");
        var lavado = Servicio.Crear("Lavado", 10m, Sexo.Mujer, DateTime.Now, "Wash");
        db.AddRange(corte, lavado);
        await db.SaveChangesAsync();
        return (corte.Id, lavado.Id);
    }

    private async Task<int> ClienteAsync(string nombre, string telefono, string correo)
    {
        await using var db = _bd.Contexto();
        var cliente = Cliente.Crear(nombre, "Prueba", correo, telefono, Sexo.Mujer, DateTime.Now);
        db.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    private async Task<int> DarAsync(int clienteId, params (int Servicio, int Cantidad)[] servicios)
    {
        await using var db = _bd.Contexto();
        var componentes = servicios.Select(s => (db.Servicios.Single(x => x.Id == s.Servicio), s.Cantidad)).ToList();
        var bono = Servicio.CrearBono($"Bono {Guid.NewGuid():N}", Sexo.Mujer, null, componentes, DateTime.Now);
        db.Add(bono);
        await db.SaveChangesAsync();
        var dado = BonoCliente.Dar(db.Clientes.Single(c => c.Id == clienteId), bono, 30m, DateTime.Now);
        db.Add(dado);
        await db.SaveChangesAsync();
        return dado.Id;
    }

    private async Task GastarAsync(int clienteId, int servicioId)
    {
        var visita = await Visitas().RegistrarAsync(new(clienteId, DateTime.Now, FormaPago.Efectivo, [servicioId], ConBono: [servicioId]));
        Assert.True(visita.Exito, visita.Error?.Mensaje);
    }
}
