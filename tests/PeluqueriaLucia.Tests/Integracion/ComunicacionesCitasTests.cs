using Comunicaciones.Correo;
using Comunicaciones.WhatsApp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Seguridad;
using PeluqueriaLucia.Infrastructure.Persistencia;
using PeluqueriaLucia.Infrastructure.Seguridad;

namespace PeluqueriaLucia.Tests.Integracion;

public sealed class ComunicacionesCitasTests
{
    private sealed class Reloj : TimeProvider
    { public DateTimeOffset Ahora = new(2026,10,10,8,0,0,TimeSpan.Zero); public override DateTimeOffset GetUtcNow() => Ahora; }
    private sealed class Url : IUrlPublica { public Uri? Obtener() => new("https://salon.example.test/"); }
    private sealed class Ajustes : IAjustesComunicaciones { public bool EnvioAutomatico { get; set; } = true; }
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
        public AgendaService Agenda => new(new RepositorioAgenda(db), Protector, Reloj, db.Retirada());
        public Ajustes Ajustes { get; } = new();
        public ComunicacionesCitas Comunicaciones => new(new RepositorioAgenda(db), Protector, Correo, new WhatsAppManual(), new Url(), Reloj, Ajustes);
        public async Task<(Guid Id, string Token)> ProponerAsync(CanalConfirmacion canal, string? apellido=null, PeluqueriaLucia.Domain.Comun.Sexo? sexo=null)
        {
            var admin = Administrador.Crear("comunicaciones", "hash-prueba", Reloj.Ahora.UtcDateTime);
            db.Add(admin); await db.SaveChangesAsync();
            // El canal sale del correo: con él, por correo; sin él, por WhatsApp
            var reserva = await Agenda.SolicitarAsync(new(Guid.NewGuid(), new(2026,10,12), new(10,0), "612345678", "Ana", null, "ip",
                canal == CanalConfirmacion.Correo ? "ana@example.test" : null, apellido ?? "Prueba", sexo ?? PeluqueriaLucia.Domain.Comun.Sexo.Otro), default);
            Assert.True(reserva.Exito, reserva.Error?.Mensaje);
            var r = await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == reserva.Valor!.Id);
            Assert.Equal(canal, r.Canal);
            Assert.True((await Agenda.GestionarAsync(new(r.Id, Convert.ToBase64String(r.Version), EstadoCita.Confirmada, 30, true, null, admin.Id), default)).Exito);
            var m = await db.MensajesCitas.AsNoTracking().SingleAsync();
            return (r.Id, Protector.Leer(m.TokenProtegido!, "confirmacion-cita")!);
        }
    }
    [Theory]
    [InlineData(CanalConfirmacion.Correo)]
    [InlineData(CanalConfirmacion.WhatsApp)]
    public async Task Consultar_no_acepta_y_aceptar_solo_funciona_una_vez(CanalConfirmacion canal)
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (id, token) = await c.ProponerAsync(canal);
        Assert.NotNull(await c.Comunicaciones.ConsultarPropuestaAsync(token, default));
        Assert.Empty(await db.Clientes.ToListAsync());
        Assert.Equal(EstadoCita.PendienteAceptacion, (await db.ReservasCitas.AsNoTracking().SingleAsync()).Estado);
        Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        Assert.False((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(EstadoCita.Confirmada, r.Estado); Assert.NotNull(r.AceptadaUtc); Assert.Null(r.ConfirmacionHash);
        var cliente = Assert.Single(await db.Clientes.ToListAsync());
        Assert.Equal(cliente.Id, r.ClienteId); Assert.Equal("Ana", cliente.Apodo); Assert.True(cliente.PendienteCompletar);
    }
    [Fact]
    public async Task Decir_que_no_a_la_propuesta_la_cancela_libera_la_hora_y_el_enlace_deja_de_servir()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (id, token) = await c.ProponerAsync(CanalConfirmacion.Correo);

        Assert.True((await c.Comunicaciones.DeclinarAsync(token, default)).Exito);
        Assert.False((await c.Comunicaciones.DeclinarAsync(token, default)).Exito);
        Assert.False((await c.Comunicaciones.AceptarAsync(token, default)).Exito);

        var r = await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(EstadoCita.Cancelada, r.Estado); Assert.Null(r.ConfirmacionHash); Assert.Contains("no puede a esa hora", r.NotaInterna);
        Assert.All(await db.MensajesCitas.AsNoTracking().ToListAsync(), m => Assert.Equal(EstadoNotificacion.Obsoleto, m.Estado));
        Assert.True((await c.Agenda.SolicitarAsync(new(Guid.NewGuid(), new(2026,10,12), new(10,0), "698765432", "Eva", null, "ip-2", "eva@example.test", "Prueba",
            PeluqueriaLucia.Domain.Comun.Sexo.Mujer), default)).Exito);
    }
    [Fact]
    public async Task Reutiliza_solo_coincidencia_de_ambos_contactos_sin_sobrescribir_ficha()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var existente = PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Nombre real", "Apellidos", "ANA@example.test", "0034 612 345 678", PeluqueriaLucia.Domain.Comun.Sexo.Mujer, DateTime.UtcNow);
        db.Add(existente); await db.SaveChangesAsync(); var clienteId = existente.Id;
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.Correo);
        Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        var cliente = Assert.Single(await db.Clientes.AsNoTracking().ToListAsync());
        Assert.Equal("Nombre real", cliente.Nombre); Assert.False(cliente.PendienteCompletar);
        Assert.Equal(clienteId, (await db.ReservasCitas.AsNoTracking().SingleAsync()).ClienteId);
    }
    [Fact]
    public async Task Apellidos_y_sexo_de_solicitud_se_guardan_solo_al_aceptar()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var db=bd.Contexto();var c=new Contexto(db);
        var (_,token)=await c.ProponerAsync(CanalConfirmacion.Correo,"García",PeluqueriaLucia.Domain.Comun.Sexo.Mujer);
        Assert.Empty(await db.Clientes.ToListAsync()); Assert.True((await c.Comunicaciones.AceptarAsync(token,default)).Exito);
        var cliente=await db.Clientes.AsNoTracking().SingleAsync();Assert.Equal("García",cliente.Apellido);Assert.Equal(PeluqueriaLucia.Domain.Comun.Sexo.Mujer,cliente.Sexo);Assert.True(cliente.PendienteCompletar);
    }
    [Fact]
    public async Task Reconocimiento_administrativo_exige_ambos_contactos_y_devuelve_datos_de_ficha()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var db=bd.Contexto();var c=new Contexto(db);
        var cliente=PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Ana","García","ANA@example.test","0034 612 345 678",PeluqueriaLucia.Domain.Comun.Sexo.Mujer,DateTime.UtcNow);
        db.Add(cliente);await db.SaveChangesAsync();
        var servicio=new PeluqueriaLucia.Application.Clientes.ClientesService(new ClienteRepositorio(db),db,c.Reloj);
        Assert.Null(await servicio.ReconocerAsync("612345678","otro@example.test"));
        Assert.Null(await servicio.ReconocerAsync("623456789","ana@example.test"));
        var ficha=await servicio.ReconocerAsync("+34 612345678","ana@example.test");
        Assert.NotNull(ficha);Assert.Equal(cliente.Id,ficha.Id);Assert.Equal("García",ficha.Apellido);Assert.Equal(PeluqueriaLucia.Domain.Comun.Sexo.Mujer,ficha.Sexo);
    }
    [Fact]
    public async Task Completar_ficha_conserva_apodo_y_una_cita_impide_eliminar_cliente()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_,token) = await c.ProponerAsync(CanalConfirmacion.Correo); Assert.True((await c.Comunicaciones.AceptarAsync(token,default)).Exito);
        var cliente = await db.Clientes.AsNoTracking().SingleAsync();
        var servicio = new PeluqueriaLucia.Application.Clientes.ClientesService(new ClienteRepositorio(db),db,c.Reloj);
        Assert.False((await servicio.EliminarAsync(cliente.Id)).Exito);
        Assert.True((await servicio.ActualizarAsync(cliente.Id,new("Ana","García",cliente.Email,cliente.Telefono,PeluqueriaLucia.Domain.Comun.Sexo.Mujer,cliente.Apodo))).Exito);
        cliente = await db.Clientes.AsNoTracking().SingleAsync(); Assert.False(cliente.PendienteCompletar); Assert.Equal("Ana",cliente.Apodo); Assert.Equal("García",cliente.Apellido);
    }
    [Fact]
    public async Task Dos_aceptaciones_concurrentes_del_mismo_contacto_crean_una_sola_ficha()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_, token1) = await c.ProponerAsync(CanalConfirmacion.Correo);
        var admin = await db.Administradores.AsNoTracking().SingleAsync();
        var solicitud = await c.Agenda.SolicitarAsync(new(Guid.NewGuid(),new(2026,10,12),new(10,30),"612345678","Otro apodo",null,"otra-ip","ana@example.test","Prueba",PeluqueriaLucia.Domain.Comun.Sexo.Otro),default);
        Assert.True(solicitud.Exito,solicitud.Error?.Mensaje);
        var segunda = await db.ReservasCitas.AsNoTracking().SingleAsync(x=>x.Id==solicitud.Valor!.Id);
        Assert.True((await c.Agenda.GestionarAsync(new(segunda.Id,Convert.ToBase64String(segunda.Version),EstadoCita.Confirmada,30,true,null,admin.Id),default)).Exito);
        var m = await db.MensajesCitas.AsNoTracking().SingleAsync(x=>x.ReservaId==segunda.Id);
        var token2 = c.Protector.Leer(m.TokenProtegido!,"confirmacion-cita")!;
        await using var otroDb = bd.Contexto();
        var otraComunicacion = new ComunicacionesCitas(new RepositorioAgenda(otroDb),c.Protector,c.Correo,new WhatsAppManual(),new Url(),c.Reloj,c.Ajustes);
        var resultados = await Task.WhenAll(c.Comunicaciones.AceptarAsync(token1,default),otraComunicacion.AceptarAsync(token2,default));
        Assert.All(resultados,x=>Assert.True(x.Exito,x.Error?.Mensaje));
        Assert.Single(await db.Clientes.AsNoTracking().ToListAsync());
        var ids = await db.ReservasCitas.AsNoTracking().Select(x=>x.ClienteId).ToListAsync(); Assert.NotNull(ids[0]); Assert.Equal(ids[0],ids[1]);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Coincidencia_parcial_confirma_sin_duplicar_y_requiere_revision_administrativa(bool confirmarDirecto)
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var existente = PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Otra", "Persona", "otro@example.test", "612345678", PeluqueriaLucia.Domain.Comun.Sexo.Otro, DateTime.UtcNow);
        db.Add(existente); await db.SaveChangesAsync(); var clienteId = existente.Id;
        var (id, token) = await c.ProponerAsync(CanalConfirmacion.WhatsApp);
        var admin = await db.Administradores.AsNoTracking().SingleAsync();
        if (confirmarDirecto)
        {
            var propuesta = await db.ReservasCitas.AsNoTracking().SingleAsync();
            var confirmacion = await c.Agenda.GestionarAsync(new(id, Convert.ToBase64String(propuesta.Version),
                EstadoCita.Confirmada, 30, true, null, admin.Id, ConfirmarDirecto: true), default);
            Assert.True(confirmacion.Exito, confirmacion.Error?.Mensaje);
        }
        else
        {
            Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        }
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync();
        Assert.Equal(EstadoCita.Confirmada, r.Estado); Assert.Null(r.ClienteId); Assert.True(r.PendienteVinculacion); Assert.Single(await db.Clientes.ToListAsync());
        Assert.Equal(!confirmarDirecto, r.AceptadaUtc.HasValue);
        var servicio = new ClientesAgendaService(new RepositorioAgenda(db), c.Reloj, db.Retirada());
        Assert.False((await servicio.ResolverAsync(id,Convert.ToBase64String(r.Version),clienteId,false,admin.Id,default)).Exito);
        Assert.True((await servicio.ResolverAsync(id,Convert.ToBase64String(r.Version),clienteId,true,admin.Id,default)).Exito);
        var vinculada = await db.ReservasCitas.AsNoTracking().SingleAsync();
        Assert.Equal(clienteId, vinculada.ClienteId);
        Assert.False(vinculada.PendienteVinculacion);
        Assert.Equal(r.AceptadaUtc, vinculada.AceptadaUtc);
    }
    [Fact]
    public async Task Falta_solo_despues_de_cita_sin_duplicados_y_correccion_con_auditoria()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (id, token) = await c.ProponerAsync(CanalConfirmacion.Correo); Assert.True((await c.Comunicaciones.AceptarAsync(token,default)).Exito);
        var servicio = new ClientesAgendaService(new RepositorioAgenda(db), c.Reloj, db.Retirada());
        var adminId = (await db.Administradores.AsNoTracking().SingleAsync()).Id;
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync(); var version=Convert.ToBase64String(r.Version);
        Assert.False((await servicio.RegistrarFaltaAsync(id,version,null,adminId,default)).Exito);
        c.Reloj.Ahora = new DateTimeOffset(2026,10,12,9,0,0,TimeSpan.Zero);
        Assert.True((await servicio.RegistrarFaltaAsync(id,version,"No acudió",adminId,default)).Exito);
        Assert.False((await servicio.RegistrarFaltaAsync(id,version,null,adminId,default)).Exito);
        var cliente = await db.Clientes.AsNoTracking().Include(x=>x.Faltas).SingleAsync(); Assert.Equal(1,cliente.NumeroFaltas);
        var falta = Assert.Single(cliente.Faltas);
        Assert.False((await servicio.CorregirFaltaAsync(falta.Id,"",adminId,default)).Exito);
        Assert.True((await servicio.CorregirFaltaAsync(falta.Id,"Se registró por error",adminId,default)).Exito);
        Assert.False((await servicio.CorregirFaltaAsync(falta.Id,"Otra corrección",adminId,default)).Exito);
        cliente = await db.Clientes.AsNoTracking().Include(x=>x.Faltas).SingleAsync(); Assert.Equal(0,cliente.NumeroFaltas);
        falta = Assert.Single(cliente.Faltas); Assert.NotNull(falta.AnuladaUtc); Assert.Equal(adminId,falta.AnuladaPorId);
        Assert.Equal(EstadoCita.Confirmada,(await db.ReservasCitas.AsNoTracking().SingleAsync()).Estado);
    }
    [Fact]
    public async Task WhatsApp_prepara_enlace_y_marcar_enviado_no_acepta_ni_envia_correo()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.WhatsApp);
        var m = Assert.Single(await c.Comunicaciones.ListarAsync(default));
        Assert.Equal("wa.me", m.WhatsApp!.Host); Assert.Contains(token, Uri.UnescapeDataString(m.WhatsApp.Query));
        Assert.True((await c.Comunicaciones.MarcarWhatsAppAsync(m.Id, default)).Exito);
        await c.Comunicaciones.ProcesarColaAsync(default);
        Assert.Empty(c.Correo.Enviados);
        Assert.Equal(EstadoCita.PendienteAceptacion, (await db.ReservasCitas.AsNoTracking().SingleAsync()).Estado);
        Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
    }
    [Fact]
    public async Task Sin_smtp_no_envia_y_un_resultado_incierto_no_se_repite()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        await c.ProponerAsync(CanalConfirmacion.Correo); c.Correo.Configurado = false;
        await c.Comunicaciones.ProcesarColaAsync(default); Assert.Empty(c.Correo.Enviados);
        Assert.Equal(EstadoNotificacion.Pendiente, (await db.MensajesCitas.AsNoTracking().SingleAsync()).Estado);
        c.Correo.Configurado = true; c.Correo.Resultado = ResultadoEnvio.Incierto;
        await c.Comunicaciones.ProcesarColaAsync(default); await c.Comunicaciones.ProcesarColaAsync(default);
        Assert.Single(c.Correo.Enviados);
        var m = await db.MensajesCitas.AsNoTracking().SingleAsync(); Assert.Equal(EstadoNotificacion.Incierto, m.Estado);
        Assert.False((await c.Comunicaciones.ReintentarCorreoAsync(m.Id, default)).Exito);
    }
    [Fact]
    public async Task Caducidad_libera_hueco_e_impide_enviar_o_aceptar()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.Correo);
        c.Reloj.Ahora = c.Reloj.Ahora.AddHours(25);
        Assert.Null(await c.Comunicaciones.ConsultarPropuestaAsync(token, default));
        Assert.False((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        Assert.Contains(new TimeOnly(10,0), (await c.Agenda.DisponibilidadAsync(new(2026,10,12), null, default)).Horas);
        await c.Comunicaciones.ProcesarColaAsync(default); Assert.Empty(c.Correo.Enviados);
        Assert.Equal(EstadoNotificacion.Obsoleto, (await db.MensajesCitas.AsNoTracking().SingleAsync()).Estado);
    }
    [Fact]
    public async Task Cambio_de_duracion_invalida_el_enlace_anterior()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (id, token) = await c.ProponerAsync(CanalConfirmacion.Correo);
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.True((await c.Agenda.GestionarAsync(new(id, Convert.ToBase64String(r.Version), EstadoCita.Confirmada, 45, true, null, r.AdministradorId!.Value), default)).Exito);
        Assert.False((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        await c.Comunicaciones.ProcesarColaAsync(default);
        var nuevo = Assert.Single(c.Correo.Enviados); Assert.Contains("45 minutos", nuevo.Texto); Assert.DoesNotContain(token, nuevo.Texto);
    }
    [Fact]
    public async Task Aplicacion_exige_movil_y_un_correo_valido_solo_si_se_escribe()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var d = new SolicitarCita(Guid.NewGuid(), new(2026,10,12), new(10,0), "612345678", "Ana", null, "ip", "ana@", "Prueba", PeluqueriaLucia.Domain.Comun.Sexo.Mujer);
        Assert.Equal("Correo", (await c.Agenda.SolicitarAsync(d, default)).Error?.Campo);
        Assert.Equal("Telefono", (await c.Agenda.SolicitarAsync(d with { Telefono = "985 111 222", Correo = null }, default)).Error?.Campo);
        Assert.Empty(await db.ReservasCitas.ToListAsync());
        // Sin correo vale: los avisos irán por WhatsApp al móvil
        Assert.True((await c.Agenda.SolicitarAsync(d with { Correo = "  " }, default)).Exito);
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync();
        Assert.Equal(("", CanalConfirmacion.WhatsApp), (r.Correo, r.Canal));
    }
    [Fact]
    public async Task Sin_envio_automatico_el_correo_espera_y_se_envia_a_mano_con_el_texto_retocado()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        c.Ajustes.EnvioAutomatico = false;
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.Correo);
        await c.Comunicaciones.ProcesarColaAsync(default);
        Assert.Empty(c.Correo.Enviados);
        var aviso = Assert.Single(await c.Comunicaciones.ListarAsync(default));
        Assert.True(aviso.Editable); Assert.EndsWith(token, aviso.Texto); Assert.DoesNotContain(token, aviso.TextoBase);

        Assert.False((await c.Comunicaciones.EnviarCorreoAsync(aviso.Id, "corto", default)).Exito, "un texto de menos de 10 caracteres no vale");
        var enviado = await c.Comunicaciones.EnviarCorreoAsync(aviso.Id, "Hola Ana, te propongo la cita del lunes a las 10. Acéptala con el enlace.", default);
        Assert.True(enviado.Exito, enviado.Error?.Mensaje);
        var correo = Assert.Single(c.Correo.Enviados);
        Assert.StartsWith("Hola Ana, te propongo", correo.Texto); Assert.Contains(token, correo.Texto); Assert.Contains("Hola Ana, te propongo", correo.Html!);
        var m = await db.MensajesCitas.AsNoTracking().SingleAsync();
        Assert.Equal(EstadoNotificacion.AceptadoServidor, m.Estado); Assert.StartsWith("Hola Ana, te propongo", m.Texto);
        Assert.False((await c.Comunicaciones.EnviarCorreoAsync(aviso.Id, null, default)).Exito, "ya enviado: no se repite");
        Assert.False((await c.Comunicaciones.ActualizarTextoAsync(aviso.Id, "Otro texto cualquiera", default)).Exito);
    }
    [Fact]
    public async Task El_texto_de_whatsapp_se_puede_retocar_y_el_enlace_lo_recoge_y_un_rechazo_se_reenvia()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        c.Ajustes.EnvioAutomatico = false;
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.WhatsApp);
        var aviso = Assert.Single(await c.Comunicaciones.ListarAsync(default));
        Assert.True((await c.Comunicaciones.ActualizarTextoAsync(aviso.Id, "¡Hola! Aquí tienes tu propuesta de cita.", default)).Exito);
        var retocado = Assert.Single(await c.Comunicaciones.ListarAsync(default));
        Assert.Contains("Aquí tienes tu propuesta", Uri.UnescapeDataString(retocado.WhatsApp!.Query)); Assert.Contains(token, Uri.UnescapeDataString(retocado.WhatsApp.Query));

        var segunda = await c.Agenda.SolicitarAsync(new(Guid.NewGuid(), new(2026,10,12), new(11,0), "623456789", "Eva", null, "ip-2", "eva@example.test", "Prueba", PeluqueriaLucia.Domain.Comun.Sexo.Otro), default);
        var r = await db.ReservasCitas.AsNoTracking().SingleAsync(x => x.Id == segunda.Valor!.Id);
        var admin = await db.Administradores.AsNoTracking().SingleAsync();
        Assert.True((await c.Agenda.GestionarAsync(new(r.Id, Convert.ToBase64String(r.Version), EstadoCita.Confirmada, 30, true, null, admin.Id), default)).Exito);
        var correoId = (await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.ReservaId == r.Id)).Id;
        c.Correo.Resultado = ResultadoEnvio.Rechazado;
        Assert.False((await c.Comunicaciones.EnviarCorreoAsync(correoId, null, default)).Exito);
        Assert.Equal(EstadoNotificacion.Error, (await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.Id == correoId)).Estado);
        c.Correo.Resultado = ResultadoEnvio.Aceptado;
        Assert.True((await c.Comunicaciones.EnviarCorreoAsync(correoId, null, default)).Exito);
        Assert.Equal(EstadoNotificacion.AceptadoServidor, (await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.Id == correoId)).Estado);
    }

    [Theory]
    [InlineData(CanalConfirmacion.Correo)]
    [InlineData(CanalConfirmacion.WhatsApp)]
    public async Task Aceptar_prepara_el_aviso_de_cita_confirmada_por_correo_o_por_whatsapp(CanalConfirmacion canal)
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_, token) = await c.ProponerAsync(canal);
        var destino = canal == CanalConfirmacion.Correo ? "ana@example.test" : "+34612345678";
        var propuesta = await c.Comunicaciones.ConsultarPropuestaAsync(token, default);
        Assert.Equal((canal, destino), (propuesta!.Aviso, propuesta.Destino));
        Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        var aviso = await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.TokenProtegido == null);
        Assert.Equal((canal, destino, EstadoNotificacion.Pendiente), (aviso.Canal, aviso.Destinatario, aviso.Estado));
        Assert.Contains("queda confirmada", aviso.Texto);
    }
    [Fact]
    public async Task Sin_correo_en_la_cita_avisa_al_correo_de_su_ficha_sin_ensenarlo()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var ficha = PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Ana", "Prueba", "ficha@example.test", "612345678", PeluqueriaLucia.Domain.Comun.Sexo.Mujer, DateTime.UtcNow);
        db.Add(ficha); await db.SaveChangesAsync();
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.WhatsApp);
        var propuesta = await c.Comunicaciones.ConsultarPropuestaAsync(token, default);
        Assert.Equal((CanalConfirmacion.Correo, (string?)null), (propuesta!.Aviso, propuesta.Destino));
        Assert.True((await c.Comunicaciones.AceptarAsync(token, default)).Exito);
        var aviso = await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.TokenProtegido == null);
        Assert.Equal((CanalConfirmacion.Correo, "ficha@example.test"), (aviso.Canal, aviso.Destinatario));
        Assert.Equal(ficha.Id, (await db.ReservasCitas.AsNoTracking().SingleAsync()).ClienteId);
    }
    [Fact]
    public async Task Correo_rechazado_prepara_el_mismo_aviso_por_whatsapp_y_si_luego_sale_se_retira()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        var (_, token) = await c.ProponerAsync(CanalConfirmacion.Correo);
        c.Correo.Resultado = ResultadoEnvio.Rechazado;
        await c.Comunicaciones.ProcesarColaAsync(default); await c.Comunicaciones.ProcesarColaAsync(default);
        var correo = await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.Canal == CanalConfirmacion.Correo);
        Assert.Equal(EstadoNotificacion.Error, correo.Estado);
        var respaldo = await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.Canal == CanalConfirmacion.WhatsApp);
        Assert.Equal((EstadoNotificacion.Pendiente, "+34612345678", correo.Texto, correo.TokenProtegido), (respaldo.Estado, respaldo.Destinatario, respaldo.Texto, respaldo.TokenProtegido));
        Assert.Contains(token, Uri.UnescapeDataString(Assert.Single(await c.Comunicaciones.ListarAsync(default), x => x.Id == respaldo.Id).WhatsApp!.Query));
        // Si el correo se reintenta y sale, el WhatsApp ya no hace falta: el cliente no recibe el aviso dos veces
        Assert.True((await c.Comunicaciones.ReintentarCorreoAsync(correo.Id, default)).Exito);
        c.Correo.Resultado = ResultadoEnvio.Aceptado; await c.Comunicaciones.ProcesarColaAsync(default);
        Assert.Equal(EstadoNotificacion.Obsoleto, (await db.MensajesCitas.AsNoTracking().SingleAsync(x => x.Id == respaldo.Id)).Estado);
    }
    [Fact]
    public async Task Reconocer_en_la_web_exige_el_movil_y_los_apellidos_o_el_correo_de_una_sola_ficha()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var db = bd.Contexto(); var c = new Contexto(db);
        db.Add(PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Ana", "García López", "ana@example.test", "612345678", PeluqueriaLucia.Domain.Comun.Sexo.Mujer, DateTime.UtcNow));
        await db.SaveChangesAsync();
        var clientes = new ClientesAgendaService(new RepositorioAgenda(db), c.Reloj, db.Retirada());
        Assert.True(await clientes.ReconocerAsync("+34 612 345 678", null, "garcia  lópez", default));
        Assert.True(await clientes.ReconocerAsync("612345678", "ANA@example.test", null, default));
        Assert.False(await clientes.ReconocerAsync("612345678", null, null, default));
        Assert.False(await clientes.ReconocerAsync("612345678", "otra@example.test", "Pérez", default));
        Assert.False(await clientes.ReconocerAsync("623456789", "ana@example.test", "García López", default));
        Assert.False(await clientes.ReconocerAsync("985111222", null, "García López", default));
        // Dos fichas con el mismo móvil y apellidos: es dudoso, y se responde igual que si no hubiera ninguna
        db.Add(PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Eva", "García López", null, "612345678", PeluqueriaLucia.Domain.Comun.Sexo.Mujer, DateTime.UtcNow));
        await db.SaveChangesAsync();
        Assert.False(await clientes.ReconocerAsync("612345678", null, "García López", default));
    }
}
