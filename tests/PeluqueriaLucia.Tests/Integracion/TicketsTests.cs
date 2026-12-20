using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Infrastructure.Persistencia;

namespace PeluqueriaLucia.Tests.Integracion;

public sealed class TicketsTests : IAsyncLifetime
{
    private static readonly DateTime Alta = new(2026, 10, 1, 9, 0, 0);
    private BaseDeDatosPrueba _bd = null!;

    public async Task InitializeAsync() => _bd = await BaseDeDatosPrueba.CrearAsync();

    public async Task DisposeAsync() => await _bd.DisposeAsync();

    private TicketsService Tickets() => new(new VisitaRepositorio(_bd.Contexto()));

    private async Task<int[]> VisitasAsync(params (DateTime Fecha, bool Cobrada)[] visitas)
    {
        await using var db = _bd.Contexto();
        var servicio = Servicio.Crear("Corte", 18m, Sexo.Mujer, Alta);
        var cliente = Cliente.Crear("Ana", "García", null, null, Sexo.Mujer, Alta);
        db.AddRange(servicio, cliente);
        await db.SaveChangesAsync();
        var creadas = new List<Visita>();
        foreach (var (fecha, cobrada) in visitas)
        {
            var visita = Visita.Registrar(cliente, fecha, FormaPago.Tarjeta, [servicio]);
            if (cobrada)
                visita.Cobrar(FormaPago.Tarjeta, null, null);
            db.Add(visita);
            await db.SaveChangesAsync();
            creadas.Add(visita);
        }
        return [.. creadas.Select(v => v.Id)];
    }

    [Fact]
    public async Task Solo_las_visitas_cobradas_del_periodo_tienen_ticket()
    {
        var ids = await VisitasAsync(
            (new DateTime(2026, 10, 13, 10, 0, 0), true),
            (new DateTime(2026, 10, 13, 12, 0, 0), false),
            (new DateTime(2026, 10, 13, 23, 59, 0), true),
            (new DateTime(2026, 10, 2, 9, 0, 0), true),
            (new DateTime(2026, 11, 1, 0, 0, 0), true));
        var mes = FiltroVisitas.Mes(2026, 10);

        // En pantalla, lo último arriba; en el PDF, por orden de caja
        var pagina = await Tickets().ListarAsync(mes, 1);
        Assert.Equal(3, pagina.TotalElementos);
        Assert.Equal([ids[2], ids[0], ids[3]], pagina.Elementos.Select(v => v.Id));
        Assert.Equal([ids[3], ids[0], ids[2]], (await Tickets().DelPeriodoAsync(mes)).Select(v => v.Id));
        Assert.Equal([ids[0], ids[2]], (await Tickets().DelPeriodoAsync(FiltroVisitas.Dia(new DateOnly(2026, 10, 13)))).Select(v => v.Id));
        Assert.Equal(4, (await Tickets().DelPeriodoAsync(FiltroVisitas.Todo)).Count);

        var resumen = await Tickets().ResumirAsync(mes);
        Assert.Equal((3, 54m, 54m, 0m), (resumen.Visitas, resumen.Cobrado, resumen.Tarjeta, resumen.Pendiente));
    }

    [Fact]
    public async Task Una_visita_sin_cobrar_no_tiene_ticket()
    {
        var ids = await VisitasAsync((new DateTime(2026, 10, 13, 10, 0, 0), false), (new DateTime(2026, 10, 13, 11, 0, 0), true));

        Assert.Null(await Tickets().ObtenerAsync(ids[0]));
        Assert.Equal("García", (await Tickets().ObtenerAsync(ids[1]))!.Cliente!.Apellido);
        Assert.Null(await Tickets().ObtenerAsync(999_999));
    }
}
