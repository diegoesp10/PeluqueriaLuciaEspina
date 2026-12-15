using Comunicaciones.Correo;
using Comunicaciones.WhatsApp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Publico;
using PeluqueriaLucia.Domain.Seguridad;
using PeluqueriaLucia.Infrastructure.Persistencia;
using PeluqueriaLucia.Infrastructure.Seguridad;

namespace PeluqueriaLucia.Tests.Integracion;

/// <summary>«Confirmación de citas»: el correo al salón de cada cita que un cliente confirma en la web.</summary>
public sealed class AvisosSalonTests
{
    private sealed class Reloj : TimeProvider
    { public DateTimeOffset Ahora = new(2026,10,10,8,0,0,TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Ahora; }
    private sealed class Url : IUrlPublica { public Uri? Obtener() => new("https://salon.example.test/"); }
    private const string Destino = "salon@example.test";
    private sealed class Ajustes : IAjustesComunicaciones { public bool EnvioAutomatico => true; public string CorreoAvisos => Destino; }
    private sealed class Correo : IEnviadorCorreo
    {
        public bool Configurado { get; set; } = true;
        public ResultadoEnvio Resultado { get; set; } = ResultadoEnvio.Aceptado;
        public List<CorreoSaliente> Enviados { get; } = [];
        public Task<ResultadoEnvio> EnviarAsync(CorreoSaliente correo, CancellationToken ct = default)
        { Enviados.Add(correo); return Task.FromResult(Resultado); }
    }
    private sealed class Contexto(PeluqueriaDbContext db)
    {
        public Reloj Reloj { get; } = new();
        public Correo Correo { get; } = new();
        public ProtectorSecretos Protector { get; } = new(new EphemeralDataProtectionProvider());
        public AgendaService Agenda => new(new RepositorioAgenda(db), Protector, Reloj);
        public ComunicacionesCitas Comunicaciones => new(new RepositorioAgenda(db), Protector, Correo, new WhatsAppManual(), new Url(), Reloj, new Ajustes());
        public AvisosSalonService Avisos => new(new RepositorioAgenda(db), Correo, Reloj, new Url(), ajustes: new Ajustes());

        /// <summary>Cita de un servicio del catálogo pedida y confirmada por el cliente en la web.</summary>
        public async Task<Guid> ConfirmarEnLaWebAsync(TimeOnly hora, string? correo = "ana@example.test", string telefono = "612345678")
        {
            var servicio = Servicio.Crear("Corte y peinado", 18m, Sexo.Mujer, DateTime.Now);
            servicio.ConfigurarPublicacion(await db.Set<CategoriaTratamiento>().OrderBy(c => c.Id).Select(c => c.Id).FirstAsync(), null, TipoPrecioPublico.Fijo, 45, 0, true, false);
            db.Add(servicio); await db.SaveChangesAsync();
            var pedida = await Agenda.SolicitarAsync(new(Guid.NewGuid(), new(2026,10,12), hora, telefono, "Ana", null, "ip", correo, "García López", Sexo.Mujer) { ServicioId = servicio.Id }, default);
            Assert.True(pedida.Exito, pedida.Error?.Mensaje);
            Assert.True((await Comunicaciones.AceptarAsync(pedida.Valor!.Token!, default)).Exito);
            return pedida.Valor.Id;
        }
    }

    [Fact]
    public async Task Sin_destinatario_configurado_los_avisos_empiezan_desactivados()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync();
        await using var db = bd.Contexto();
        var servicio = new AvisosSalonService(new RepositorioAgenda(db), new Correo(), new Reloj());
        var ajuste = await servicio.ConsultarAsync(default);
        Assert.False(ajuste.Activo);
        Assert.Empty(ajuste.Correo);
    }

    [Fact]
    public async Task Al_confirmar_en_la_web_llega_al_salon_quien_la_pide_cuando_y_que_cuidado()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        // Sin guardar nada en el panel, viene activado y al correo del salón
        var inicial = await c.Avisos.ConsultarAsync(default);
        Assert.Equal((true, Destino, null, 0), (inicial.Activo, inicial.Correo, inicial.Ultimo, inicial.Esperando));
        var id = await c.ConfirmarEnLaWebAsync(new(10,0));
        var aviso = Assert.Single(await db.AvisosSalon.AsNoTracking().ToListAsync());
        Assert.Equal((id, Destino, EstadoNotificacion.Pendiente), (aviso.ReservaId, aviso.Destinatario, aviso.Estado));
        // No pasa por Comunicaciones: allí solo está el aviso al cliente
        Assert.Single(await db.MensajesCitas.AsNoTracking().ToListAsync());

        await c.Avisos.ProcesarAsync(default);
        var correo = Assert.Single(c.Correo.Enviados);
        Assert.Equal(Destino, correo.Destinatario);
        Assert.Equal("Cita confirmada: Ana García López · lunes 12 de octubre, 10:00", correo.Asunto);
        foreach (var linea in new[]
        {
            "Ana García López ha pedido y confirmado en la web su cita del lunes 12 de octubre a las 10:00, para Corte y peinado.",
            "Cliente: Ana García López", "Para: Mujer", "Ficha: Ficha nueva, creada con esta cita: complétala en Clientes.",
            "Móvil: 612 345 678", "Correo: ana@example.test", "Día: Lunes 12 de octubre de 2026", "Hora: 10:00 – 10:45 (45 min)",
            "Cuidado: Corte y peinado", "Precio: 18,00 €", "Aviso al cliente: Por correo", "Pedida: 10/10/2026 a las 10:00 en la web",
            "Ver en la agenda: https://salon.example.test/admin/agenda?dia=2026-10-12",
        })
            Assert.Contains(linea, correo.Texto);
        Assert.Contains("Nueva cita en la agenda", correo.Html);
        Assert.Contains("href=\"tel:+34612345678\"", correo.Html);
        Assert.Contains("href=\"https://salon.example.test/admin/agenda?dia=2026-10-12\"", correo.Html);
        Assert.Equal(EstadoNotificacion.AceptadoServidor, (await db.AvisosSalon.AsNoTracking().SingleAsync()).Estado);
        // Una sola vez
        await c.Avisos.ProcesarAsync(default);
        Assert.Single(c.Correo.Enviados);
        var consulta = await c.Avisos.ConsultarAsync(default);
        Assert.Equal((EstadoNotificacion.AceptadoServidor, Destino, 0), (consulta.Ultimo!.Estado, consulta.Ultimo.Destinatario, consulta.Esperando));
    }

    [Fact]
    public async Task Cliente_que_ya_tenia_ficha_trae_su_historial_y_sin_correo_lo_dice()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var ficha = PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Ana", "García López", null, "612345678", Sexo.Mujer, DateTime.UtcNow);
        db.Add(ficha); await db.SaveChangesAsync();
        await c.ConfirmarEnLaWebAsync(new(11,0), correo: null);
        await c.Avisos.ProcesarAsync(default);
        var texto = Assert.Single(c.Correo.Enviados).Texto;
        Assert.Contains("Ficha: Ya tenía ficha (Ana García López) · sin visitas anotadas", texto);
        Assert.Contains("Correo: No ha dejado correo", texto);
        Assert.Contains("Aviso al cliente: Por WhatsApp: envíaselo desde Comunicaciones", texto);
    }

    [Fact]
    public async Task Al_aceptar_la_propuesta_del_salon_tambien_avisa_pero_no_al_confirmarla_el_salon()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var admin = Administrador.Crear("avisos-salon", "hash-prueba", c.Reloj.Ahora.UtcDateTime); db.Add(admin); await db.SaveChangesAsync();
        async Task<ReservaCita> PedirAsync(TimeOnly hora, string telefono)
        {
            var pedida = await c.Agenda.SolicitarAsync(new(Guid.NewGuid(), new(2026,10,12), hora, telefono, "Luis", null, "ip", "luis@example.test", "Pérez", Sexo.Hombre), default);
            Assert.True(pedida.Exito, pedida.Error?.Mensaje);
            return await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == pedida.Valor!.Id);
        }
        // El salón la confirma él mismo (acordada por teléfono): ya la conoce, no hay aviso
        var directa = await PedirAsync(new(12,0), "623456789");
        Assert.True((await c.Agenda.GestionarAsync(new(directa.Id, Convert.ToBase64String(directa.Version), EstadoCita.Confirmada, 30, true, null, admin.Id, ConfirmarDirecto: true), default)).Exito);
        Assert.Equal(EstadoCita.Confirmada, (await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == directa.Id)).Estado);
        Assert.Empty(await db.AvisosSalon.ToListAsync());
        // El salón propone y el cliente acepta en la web: sí
        var propuesta = await PedirAsync(new(10,0), "612345678");
        Assert.True((await c.Agenda.GestionarAsync(new(propuesta.Id, Convert.ToBase64String(propuesta.Version), EstadoCita.Confirmada, 30, true, null, admin.Id), default)).Exito);
        var mensaje = await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.ReservaId == propuesta.Id && x.TokenProtegido != null);
        Assert.True((await c.Comunicaciones.AceptarAsync(c.Protector.Leer(mensaje.TokenProtegido!, "confirmacion-cita")!, default)).Exito);
        Assert.Equal(propuesta.Id, (await db.AvisosSalon.AsNoTracking().SingleAsync()).ReservaId);
        await c.Avisos.ProcesarAsync(default);
        var texto = Assert.Single(c.Correo.Enviados).Texto;
        Assert.StartsWith("Luis Pérez ha aceptado la propuesta del salón para su cita del lunes 12 de octubre a las 10:00, para Consulta", texto);
        Assert.Contains("Para: Hombre", texto);
    }

    [Fact]
    public async Task Panel_guarda_el_check_y_el_correo_y_desactivado_no_avisa()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var mal = await c.Avisos.GuardarAsync(true, "salon@correo", default);
        Assert.Equal("Correo", mal.Error?.Campo);
        Assert.False((await c.Avisos.GuardarAsync(true, "  ", default)).Exito);
        Assert.Empty(await db.AjustesAvisoConfirmaciones.ToListAsync());

        Assert.True((await c.Avisos.GuardarAsync(true, "  recepcion@example.test ", default)).Exito);
        var guardado = await db.AjustesAvisoConfirmaciones.AsNoTracking().SingleAsync();
        Assert.Equal(("recepcion@example.test", true), (guardado.Correo, guardado.Activo));
        await c.ConfirmarEnLaWebAsync(new(10,0));
        Assert.Equal("recepcion@example.test", (await db.AvisosSalon.AsNoTracking().SingleAsync()).Destinatario);

        // Cambiar el correo antes de que salga lo lleva al nuevo; desactivarlo lo retira
        Assert.True((await c.Avisos.GuardarAsync(true, "lucia@example.test", default)).Exito);
        Assert.Equal("lucia@example.test", (await db.AvisosSalon.AsNoTracking().SingleAsync()).Destinatario);
        // Desactivado, el correo no se pide (el panel lo esconde) y se conserva para cuando se vuelva a activar
        Assert.True((await c.Avisos.GuardarAsync(false, null, default)).Exito);
        var ajuste = await c.Avisos.ConsultarAsync(default);
        Assert.Equal((false, "lucia@example.test"), (ajuste.Activo, ajuste.Correo));
        Assert.Equal(EstadoNotificacion.Obsoleto, (await db.AvisosSalon.AsNoTracking().SingleAsync()).Estado);
        await c.ConfirmarEnLaWebAsync(new(11,0), telefono: "623456789");
        Assert.Single(await db.AvisosSalon.ToListAsync());
        await c.Avisos.ProcesarAsync(default);
        Assert.Empty(c.Correo.Enviados);
    }

    [Fact]
    public async Task Aviso_que_ya_no_sirve_no_sale_y_sin_servidor_de_correo_espera()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var cancelada = await c.ConfirmarEnLaWebAsync(new(10,0));
        var pasada = await c.ConfirmarEnLaWebAsync(new(11,0), telefono: "623456789");
        var buena = await c.ConfirmarEnLaWebAsync(new(12,0), telefono: "634567890");
        Assert.Equal(3, await db.AvisosSalon.CountAsync());

        // Sin servidor de correo, esperan
        c.Correo.Configurado = false;
        await c.Avisos.ProcesarAsync(default);
        Assert.Empty(c.Correo.Enviados);
        Assert.Equal(3, (await c.Avisos.ConsultarAsync(default)).Esperando);

        // Se cancela una antes de que salga el aviso, y la hora de otra llega sin haberlo enviado
        var r = await db.ReservasCitas.SingleAsync(x => x.Id == cancelada);
        r.Estado = EstadoCita.Cancelada; await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        c.Correo.Configurado = true; c.Reloj.Ahora = new(2026,10,12,9,5,0,TimeSpan.Zero); // 11:05 en el salón
        await c.Avisos.ProcesarAsync(default);
        var estados = await db.AvisosSalon.AsNoTracking().ToDictionaryAsync(x => x.ReservaId, x => x.Estado);
        Assert.Equal(EstadoNotificacion.Obsoleto, estados[cancelada]);
        Assert.Equal(EstadoNotificacion.Obsoleto, estados[pasada]);
        Assert.Equal(EstadoNotificacion.AceptadoServidor, estados[buena]);
        Assert.Contains("12:00", Assert.Single(c.Correo.Enviados).Asunto);
    }

    [Fact]
    public async Task Correo_rechazado_queda_como_error_y_eliminar_la_cita_se_lleva_sus_avisos()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var id = await c.ConfirmarEnLaWebAsync(new(10,0));
        c.Correo.Resultado = ResultadoEnvio.Rechazado;
        await c.Avisos.ProcesarAsync(default);
        var ultimo = (await c.Avisos.ConsultarAsync(default)).Ultimo;
        Assert.Equal(EstadoNotificacion.Error, ultimo?.Estado);
        // Un error no se reintenta solo: se ve en el panel
        await c.Avisos.ProcesarAsync(default);
        Assert.Single(c.Correo.Enviados);

        var r = await db.ReservasCitas.SingleAsync(x => x.Id == id);
        r.Estado = EstadoCita.Cancelada; await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.True((await c.Agenda.EliminarCitaAsync(id, default)).Exito);
        Assert.Empty(await db.AvisosSalon.ToListAsync());
    }
}
