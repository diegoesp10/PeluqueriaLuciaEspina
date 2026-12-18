using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Seguridad;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Infrastructure.Exportacion;
using PeluqueriaLucia.Infrastructure.Persistencia;

namespace PeluqueriaLucia.Tests.Integracion;

public sealed class VisitasDeCitasTests : IAsyncLifetime
{
    private static readonly DateTime Inicio = DateTime.Today.AddHours(16);
    private BaseDeDatosPrueba _bd = null!;

    public async Task InitializeAsync() => _bd = await BaseDeDatosPrueba.CrearAsync();

    public async Task DisposeAsync() => await _bd.DisposeAsync();

    [Fact]
    public async Task Cobrar_una_cita_abre_su_visita_una_sola_vez_y_al_cobrarla_la_cita_queda_completada()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var cita = await CitaAsync(clienteId, corte);
        Assert.Equal([cita], (await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio))).Select(c => c.Id));

        var abierta = await Visitas().AbrirDesdeCitaAsync(cita);
        var otraVez = await Visitas().AbrirDesdeCitaAsync(cita);

        Assert.True(abierta.Exito, abierta.Error?.Mensaje);
        Assert.Equal(abierta.Valor, otraVez.Valor);
        Assert.Empty(await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio)));
        var visita = (await Visitas().ObtenerAsync(abierta.Valor))!;
        Assert.Equal((cita, Inicio, clienteId), (visita.ReservaId!.Value, visita.Fecha, visita.ClienteId!.Value));
        Assert.Equal([("Corte", 18m)], visita.Lineas.Select(l => (l.Nombre, l.Precio)));

        // El precio se cambia en el momento de cobrar
        var cobro = await Visitas().CobrarAsync(visita.Id, FormaPago.Efectivo, null, null,
            precios: new PreciosVisita(new Dictionary<int, decimal> { [visita.Lineas[0].Id] = 20m }, new Dictionary<int, decimal>()));

        Assert.True(cobro.Exito, cobro.Error?.Mensaje);
        Assert.Equal(20m, (await Visitas().ObtenerAsync(visita.Id))!.TotalEfectivo);
        Assert.Equal((int)EstadoCita.Completada, await _bd.EscalarAsync<int>($"SELECT Estado FROM ReservasCitas WHERE Id = '{cita}'"));
        Assert.Equal(1, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));
    }

    [Fact]
    public async Task Si_el_cliente_ya_tenia_una_visita_ese_dia_se_enlaza_esa_y_no_se_crea_otra()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var ayer = (await Visitas().RegistrarAsync(new NuevaVisita(clienteId, Inicio.AddDays(-1), FormaPago.Efectivo, [corte]))).Valor;
        var aparte = (await Visitas().RegistrarAsync(new NuevaVisita(clienteId, Inicio.AddMinutes(-10), FormaPago.Efectivo, [corte]))).Valor;
        await Visitas().CobrarAsync(aparte, FormaPago.Tarjeta, null, null);
        var cita = await CitaAsync(clienteId, corte);
        Assert.Empty(await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio)));

        var abierta = await Visitas().AbrirDesdeCitaAsync(cita);

        Assert.Equal(aparte, abierta.Valor);
        Assert.Equal(cita, (await Visitas().ObtenerAsync(aparte))!.ReservaId);
        Assert.Null((await Visitas().ObtenerAsync(ayer))!.ReservaId);
        Assert.Equal(2, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));
        // Ya estaba cobrada: la cita queda completada
        Assert.Equal((int)EstadoCita.Completada, await _bd.EscalarAsync<int>($"SELECT Estado FROM ReservasCitas WHERE Id = '{cita}'"));
    }

    [Fact]
    public async Task Una_cita_sin_servicio_del_catalogo_abre_su_visita_vacia_para_anadir_los_servicios()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var cita = await CitaAsync(clienteId, null, servicio: "Consulta en la peluquería");

        var id = (await Visitas().AbrirDesdeCitaAsync(cita)).Valor;
        var vacia = await Visitas().CobrarAsync(id, FormaPago.Efectivo, null, null);
        var anadido = await Visitas().AgregarServicioAsync(id, corte, 25m);
        var cobro = await Visitas().CobrarAsync(id, FormaPago.Efectivo, null, null);

        Assert.False(vacia.Exito);
        Assert.True(anadido.Exito, anadido.Error?.Mensaje);
        Assert.True(cobro.Exito, cobro.Error?.Mensaje);
        Assert.Equal(25m, (await Visitas().ObtenerAsync(id))!.TotalEfectivo);
    }

    [Fact]
    public async Task Solo_se_cobran_las_citas_confirmadas()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var pendiente = await CitaAsync(clienteId, corte, EstadoCita.Pendiente);
        var cancelada = await CitaAsync(clienteId, corte, EstadoCita.Cancelada);

        Assert.Contains("confirmadas", (await Visitas().AbrirDesdeCitaAsync(pendiente)).Error?.Mensaje);
        Assert.Contains("confirmadas", (await Visitas().AbrirDesdeCitaAsync(cancelada)).Error?.Mensaje);
        Assert.Contains("no existe", (await Visitas().AbrirDesdeCitaAsync(Guid.NewGuid())).Error?.Mensaje);
        Assert.Empty(await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio)));
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));
    }

    [Fact]
    public async Task Una_cita_dada_sin_ficha_recibe_la_de_su_telefono_o_una_nueva_por_completar()
    {
        var (_, corte) = await ClienteYServicioAsync();
        int conTelefono;
        await using (var db = _bd.Contexto())
        {
            var ficha = Cliente.Crear("Marta", "Ruiz", null, "611 222 333", Sexo.Mujer, DateTime.Now);
            db.Add(ficha);
            await db.SaveChangesAsync();
            conTelefono = ficha.Id;
        }
        var deMarta = await CitaAsync(null, corte, nombre: "Marta", telefono: "+34611222333");
        var deDiego = await CitaAsync(null, corte, nombre: "diego", inicio: Inicio.AddHours(1));
        Assert.Equal(2, (await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio))).Count);

        var visitaMarta = (await Visitas().AbrirDesdeCitaAsync(deMarta)).Valor;
        var visitaDiego = (await Visitas().AbrirDesdeCitaAsync(deDiego)).Valor;

        Assert.Equal(conTelefono, (await Visitas().ObtenerAsync(visitaMarta))!.ClienteId);
        Assert.Equal(conTelefono, await _bd.EscalarAsync<int>($"SELECT ClienteId FROM ReservasCitas WHERE Id = '{deMarta}'"));
        var diego = (await Visitas().ObtenerAsync(visitaDiego))!.Cliente!;
        Assert.Equal(("diego", true, null, null), (diego.Nombre, diego.PendienteCompletar, diego.Email, diego.Telefono));
        Assert.Equal(diego.Id, await _bd.EscalarAsync<int>($"SELECT ClienteId FROM ReservasCitas WHERE Id = '{deDiego}'"));
        Assert.Empty(await Visitas().CitasPorCobrarAsync(DateOnly.FromDateTime(Inicio)));
    }

    [Fact]
    public async Task Una_cita_no_se_completa_sin_cobrarla()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var admin = await AdministradorAsync();
        var cita = await CitaAsync(clienteId, corte, inicio: Inicio.AddDays(-1));

        var completar = await Agenda().GestionarAsync(new GestionarCita(cita, await VersionAsync(cita), EstadoCita.Completada, 30, true, null, admin), default);

        Assert.Contains("Completar y cobrar", completar.Error?.Mensaje);
        Assert.Equal((int)EstadoCita.Confirmada, await _bd.EscalarAsync<int>($"SELECT Estado FROM ReservasCitas WHERE Id = '{cita}'"));
        var visita = (await Visitas().AbrirDesdeCitaAsync(cita)).Valor;
        Assert.Equal((int)EstadoCita.Confirmada, await _bd.EscalarAsync<int>($"SELECT Estado FROM ReservasCitas WHERE Id = '{cita}'"));
        await Visitas().CobrarAsync(visita, FormaPago.Efectivo, null, null);
        Assert.Equal((int)EstadoCita.Completada, await _bd.EscalarAsync<int>($"SELECT Estado FROM ReservasCitas WHERE Id = '{cita}'"));
    }

    [Theory]
    [InlineData("cancelar")]
    [InlineData("falta")]
    [InlineData("eliminar")]
    public async Task Con_su_visita_abierta_la_cita_se_cancela_se_elimina_o_se_marca_falta_y_la_visita_se_quita_con_ella(string accion)
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var admin = await AdministradorAsync();
        var cita = await CitaAsync(clienteId, corte, inicio: Inicio.AddDays(-1));
        await Visitas().AbrirDesdeCitaAsync(cita);

        var resultado = accion switch
        {
            "cancelar" => await Agenda().CancelarAsync(new CancelarCita(cita, await VersionAsync(cita), admin), default),
            "falta" => await ClientesAgenda().RegistrarFaltaAsync(cita, await VersionAsync(cita), null, admin, default),
            _ => await Agenda().EliminarCitaAsync(cita, default),
        };

        Assert.True(resultado.Exito, resultado.Error?.Mensaje);
        if (resultado is Resultado<CitaCancelada> cancelada)
            Assert.Equal(new CitaCancelada(ConAviso: false, ConVisita: true), cancelada.Valor);
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));
        Assert.Equal(accion switch { "cancelar" => [(int)EstadoCita.Cancelada], "falta" => [(int)EstadoCita.NoPresentada], _ => Array.Empty<int>() }, await EstadosAsync());
    }

    [Fact]
    public async Task Una_cita_cobrada_ni_se_cancela_ni_se_elimina()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var admin = await AdministradorAsync();
        var cita = await CitaAsync(clienteId, corte);
        await Visitas().CobrarAsync((await Visitas().AbrirDesdeCitaAsync(cita)).Valor, FormaPago.Efectivo, null, null);

        Assert.False((await Agenda().CancelarAsync(new CancelarCita(cita, await VersionAsync(cita), admin), default)).Exito);
        Assert.False((await Agenda().EliminarCitaAsync(cita, default)).Exito);

        Assert.Equal([(int)EstadoCita.Completada], await EstadosAsync());
        Assert.Equal(1, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));
    }

    [Fact]
    public async Task Cancelar_la_cita_se_lleva_el_bono_que_vendia_su_visita_salvo_si_ya_se_ha_gastado_en_otra()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var admin = await AdministradorAsync();
        var visita = await DarBonoAsync(clienteId, corte);
        // La cita del mismo día se cobra en la visita en la que se vendía el bono
        var cita = await CitaAsync(clienteId, corte);
        Assert.Equal(visita, (await Visitas().AbrirDesdeCitaAsync(cita)).Valor);
        var otra = await Visitas().RegistrarAsync(new NuevaVisita(clienteId, Inicio, FormaPago.Efectivo, [corte], ConBono: [corte]));
        Assert.True(otra.Exito, otra.Error?.Mensaje);

        var gastado = await Agenda().CancelarAsync(new CancelarCita(cita, await VersionAsync(cita), admin), default);

        Assert.Contains("ya se ha gastado en otras", gastado.Error?.Mensaje);
        Assert.Equal([(int)EstadoCita.Confirmada], await EstadosAsync());
        Assert.Equal(2, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM ServiciosClientes"));

        Assert.True((await Visitas().EliminarAsync(otra.Valor)).Exito);
        var cancelar = await Agenda().CancelarAsync(new CancelarCita(cita, await VersionAsync(cita), admin), default);

        Assert.True(cancelar.Exito, cancelar.Error?.Mensaje);
        Assert.Equal([(int)EstadoCita.Cancelada], await EstadosAsync());
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT (SELECT COUNT(*) FROM BonosClientes) + (SELECT COUNT(*) FROM ServiciosClientes)"));
    }

    [Fact]
    public async Task Borrar_de_la_agenda_una_cita_cobrada_conserva_su_visita()
    {
        var (clienteId, corte) = await ClienteYServicioAsync();
        var cita = await CitaAsync(clienteId, corte);
        var visita = (await Visitas().AbrirDesdeCitaAsync(cita)).Valor;
        await Visitas().CobrarAsync(visita, FormaPago.Efectivo, null, null);

        // Como haría alguien a mano en la base de datos: la visita cobrada se queda, sin su cita
        await _bd.EjecutarAsync($"DELETE FROM ReservasCitas WHERE Id = '{cita}'");

        var cobrada = (await Visitas().ObtenerAsync(visita))!;
        Assert.True(cobrada.EstaCobrada);
        Assert.Null(cobrada.ReservaId);
    }

    private VisitasService Visitas()
    {
        var db = _bd.Contexto();
        var reloj = TimeProvider.System;
        return new VisitasService(new VisitaRepositorio(db), new ClienteRepositorio(db), new ServicioRepositorio(db), new ProductoRepositorio(db),
            new ExportadorExcelVisitas(reloj), db, reloj, bonos: new BonoClienteRepositorio(db));
    }

    private AgendaService Agenda()
    {
        var db = _bd.Contexto();
        return new(new RepositorioAgenda(db),
            new PeluqueriaLucia.Infrastructure.Seguridad.ProtectorSecretos(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider()), TimeProvider.System, db.Retirada());
    }

    private ClientesAgendaService ClientesAgenda()
    {
        var db = _bd.Contexto();
        return new(new RepositorioAgenda(db), TimeProvider.System, db.Retirada());
    }

    private async Task<List<int>> EstadosAsync()
    {
        await using var db = _bd.Contexto();
        return await db.ReservasCitas.Select(c => (int)c.Estado).ToListAsync();
    }

    private async Task<(int Cliente, int Servicio)> ClienteYServicioAsync()
    {
        await using var db = _bd.Contexto();
        var cliente = Cliente.Crear("Ana", "García", null, null, Sexo.Mujer, DateTime.Now);
        var servicio = Servicio.Crear("Corte", 18m, Sexo.Mujer, DateTime.Now);
        db.AddRange(cliente, servicio);
        await db.SaveChangesAsync();
        return (cliente.Id, servicio.Id);
    }

    /// <summary>Devuelve la visita con la que se cobra el bono.</summary>
    private async Task<int> DarBonoAsync(int clienteId, int servicioId)
    {
        await using var db = _bd.Contexto();
        var bono = Servicio.CrearBono("Bono 2 cortes", Sexo.Mujer, null, [(await db.Servicios.SingleAsync(x => x.Id == servicioId), 2)], DateTime.Now);
        db.Add(bono);
        await db.SaveChangesAsync();
        var dado = BonoCliente.Dar(await db.Clientes.SingleAsync(c => c.Id == clienteId), bono, 30m, DateTime.Now);
        db.Add(dado);
        await db.SaveChangesAsync();
        return dado.VisitaId;
    }

    private async Task<int> AdministradorAsync()
    {
        await using var db = _bd.Contexto();
        var admin = Administrador.Crear("citas", "hash-prueba", DateTime.UtcNow);
        db.Add(admin);
        await db.SaveChangesAsync();
        return admin.Id;
    }

    private async Task<Guid> CitaAsync(int? clienteId, int? servicioId, EstadoCita estado = EstadoCita.Confirmada, string servicio = "Corte", DateTime? inicio = null,
        string nombre = "Ana", string telefono = "")
    {
        await using var db = _bd.Contexto();
        var cuando = inicio ?? Inicio;
        var cita = new ReservaCita
        {
            Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = cuando, Fin = cuando.AddMinutes(30), Nombre = nombre, Apellido = clienteId is null ? "" : "García",
            Telefono = telefono,
            Origen = OrigenCita.Panel, Estado = estado, ClienteId = clienteId, ServicioId = servicioId, ServicioNombre = servicio,
            TelefonoValidado = true, CreadaUtc = DateTime.UtcNow, ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(1), IpHash = "",
        };
        db.ReservasCitas.Add(cita);
        await db.SaveChangesAsync();
        return cita.Id;
    }

    private async Task<string> VersionAsync(Guid cita)
    {
        await using var db = _bd.Contexto();
        return Convert.ToBase64String((await db.ReservasCitas.SingleAsync(c => c.Id == cita)).Version);
    }
}
