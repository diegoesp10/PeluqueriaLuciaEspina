using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.RegularExpressions;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

public sealed class AgendaWebTests
{
    private sealed class Reloj : TimeProvider { public override DateTimeOffset GetUtcNow() => new(2026,10,10,8,0,0,TimeSpan.Zero); }
    private static string Antifalsificacion(string html) => WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    /// <summary>Un día laborable dentro de la ventana de la web, sea cuando sea que se ejecuten las pruebas.</summary>
    private static DateOnly DiaLibre()
    {
        var ahora=TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var dia=DateOnly.FromDateTime(ahora.DateTime).AddDays(2); while(dia.DayOfWeek==DayOfWeek.Sunday) dia=dia.AddDays(1);
        return dia;
    }
    private static Task<HttpResponseMessage> PedirAsync(HttpClient cliente,string html,DateOnly dia,Dictionary<string,string>? cambios=null)
    {
        var datos=new Dictionary<string,string>{["__RequestVerificationToken"]=Antifalsificacion(html),
            ["Formulario.SolicitudId"]=Regex.Match(html,"name=\"Formulario.SolicitudId\"[^>]*value=\"([^\"]+)\"").Groups[1].Value,
            ["Formulario.Dia"]=dia.ToString("yyyy-MM-dd"),["Formulario.Hora"]=Regex.Match(html,"name=\"Formulario.Hora\" value=\"([^\"]+)\"").Groups[1].Value,
            ["Formulario.Nombre"]="Ana",["Formulario.Apellido"]="Prueba",["Formulario.Sexo"]="Mujer",["Formulario.Telefono"]="612345678",["Formulario.Consentimiento"]="true"};
        foreach(var (clave,valor) in cambios ?? []) datos[clave]=valor;
        return cliente.PostAsync("/citas",new FormUrlEncodedContent(datos));
    }
    /// <summary>Publicado en la web: con él, el cliente confirma la cita en el momento.</summary>
    private static async Task<int> ServicioWebAsync(BaseDeDatosPrueba bd)
    {
        await using var db=bd.Contexto();
        var servicio=PeluqueriaLucia.Domain.Catalogo.Servicio.Crear("Corte de prueba",18m,PeluqueriaLucia.Domain.Comun.Sexo.Mujer,DateTime.Now);
        servicio.ConfigurarPublicacion(await db.Set<PeluqueriaLucia.Domain.Publico.CategoriaTratamiento>().OrderBy(c=>c.Id).Select(c=>c.Id).FirstAsync(),null,
            PeluqueriaLucia.Domain.Publico.TipoPrecioPublico.Consultar,30,0,true,false);
        db.Add(servicio); await db.SaveChangesAsync();
        return servicio.Id;
    }

    [Fact]
    public async Task Formulario_pide_nombre_apellidos_movil_y_correo_opcional_sin_canal()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        var html=await navegador.GetStringAsync("/citas");
        Assert.Contains("name=\"para\" value=\"Mujer\"",html);Assert.Contains("name=\"para\" value=\"Hombre\"",html);Assert.Contains("name=\"para\" value=\"Otro\"",html);Assert.Contains("data-sexo-cita",html);
        var orden=new[]{"Formulario.Nombre","Formulario.Apellido","Formulario.Telefono","Formulario.Correo"}.Select(c=>html.IndexOf($"name=\"{c}\"",StringComparison.Ordinal)).ToArray();
        Assert.All(orden,i=>Assert.True(i>0)); Assert.Equal(orden.Order(),orden);
        Assert.DoesNotMatch("name=\"Formulario.Correo\"[^>]*required",html); Assert.DoesNotContain("Formulario.Canal",html);
        Assert.Contains("data-ficha-estado",html); Assert.Contains("/js/reconocer-cliente.js",html); Assert.DoesNotContain("contacto-publico.js",html);
    }
    [Fact]
    public async Task Reconocer_cliente_solo_dice_si_o_no_y_exige_antifalsificacion()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        await using var db=bd.Contexto();db.Add(PeluqueriaLucia.Domain.Clientes.Cliente.Crear("Ana privada","Gómez Privada","privado@example.test","+34612345678",PeluqueriaLucia.Domain.Comun.Sexo.Mujer,DateTime.UtcNow));await db.SaveChangesAsync();
        var html=await navegador.GetStringAsync("/citas"); Assert.DoesNotContain("Ana privada",html); Assert.DoesNotContain("privado@example.test",html);
        var token=Antifalsificacion(html);
        async Task<string> Reconocer(string telefono,string? apellido=null,string? correo=null,bool antifalsificacion=true)
        {
            var datos=new Dictionary<string,string>{["telefono"]=telefono,["apellido"]=apellido??"",["correo"]=correo??""};
            if(antifalsificacion) datos["__RequestVerificationToken"]=token;
            var respuesta=await navegador.PostAsync("/citas/cliente",new FormUrlEncodedContent(datos));
            if(respuesta.StatusCode!=HttpStatusCode.OK) return respuesta.StatusCode.ToString();
            Assert.Contains("no-store",respuesta.Headers.CacheControl!.ToString());
            return await respuesta.Content.ReadAsStringAsync();
        }
        Assert.Equal("BadRequest",await Reconocer("612345678","Gómez Privada",antifalsificacion:false));
        // Móvil y apellidos (sin importar mayúsculas ni tildes) o móvil y correo de la misma ficha: solo «sí», ningún dato
        Assert.Equal("{\"reconocido\":true}",await Reconocer("612 345 678","gomez  PRIVADA"));
        Assert.Equal("{\"reconocido\":true}",await Reconocer("+34612345678",correo:"PRIVADO@example.test"));
        // Solo el móvil, otros apellidos o el correo con otro móvil: «no», igual que si no hubiera ficha
        Assert.Equal("{\"reconocido\":false}",await Reconocer("612345678"));
        Assert.Equal("{\"reconocido\":false}",await Reconocer("612345678","Pérez"));
        Assert.Equal("{\"reconocido\":false}",await Reconocer("699999999","Gómez Privada","privado@example.test"));
    }
    [Fact]
    public async Task Servicio_del_catalogo_se_confirma_en_la_web_y_solo_quien_la_pide_ve_a_donde_va_el_aviso()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();using var otro=fabrica.Cliente();
        var servicio=await ServicioWebAsync(bd); var dia=DiaLibre();
        var html=await navegador.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}&servicioId={servicio}");
        var pedida=await PedirAsync(navegador,html,dia,new(){["Formulario.ServicioId"]=servicio.ToString(),["Formulario.Correo"]="ana@example.test"});
        Assert.Equal(HttpStatusCode.Redirect,pedida.StatusCode);
        var enlace=pedida.Headers.Location!.ToString(); Assert.Matches("^/citas/confirmar/[A-F0-9]{64}$",enlace);
        Assert.Equal(5,await bd.EscalarAsync<int>("SELECT Estado FROM ReservasCitas"));
        var pagina=await navegador.GetStringAsync(enlace);
        Assert.Contains("Confirmar cita",pagina); Assert.Contains("Cambiar mis datos",pagina);
        // Las pruebas no tienen SMTP: la confirmación irá por WhatsApp, y el navegador que la ha pedido ve a qué número
        Assert.Contains("por WhatsApp al 612 345 678",pagina);
        // El mismo enlace abierto en otro navegador (reenviado, por ejemplo) no enseña el contacto ni deja cambiar los datos
        var ajena=await otro.GetStringAsync(enlace);
        Assert.Contains("Confirmar cita",ajena); Assert.DoesNotContain("612 345 678",ajena); Assert.DoesNotContain("ana@example.test",ajena); Assert.DoesNotContain("Cambiar mis datos",ajena);
        var confirmada=await navegador.PostAsync(enlace,new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Antifalsificacion(pagina)}));
        Assert.Equal("/citas/aceptada",confirmada.Headers.Location!.ToString());
        Assert.Contains("data-cita-recibida",await navegador.GetStringAsync("/citas/aceptada"));
        await using var db=bd.Contexto();
        var r=await db.ReservasCitas.AsNoTracking().SingleAsync();
        Assert.Equal(PeluqueriaLucia.Domain.Agenda.EstadoCita.Confirmada,r.Estado); Assert.NotNull(r.ClienteId);
        var aviso=await db.MensajesCitas.AsNoTracking().SingleAsync();
        Assert.Equal((PeluqueriaLucia.Domain.Agenda.CanalConfirmacion.WhatsApp,"+34612345678"),(aviso.Canal,aviso.Destinatario)); Assert.Contains("queda confirmada",aviso.Texto);
        Assert.Equal(HttpStatusCode.Gone,(await navegador.GetAsync(enlace)).StatusCode);
    }
    [Fact]
    public async Task Cambiar_mis_datos_cancela_la_cita_sin_confirmar_y_vuelve_al_formulario()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        var servicio=await ServicioWebAsync(bd); var dia=DiaLibre();
        var html=await navegador.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}&servicioId={servicio}");
        var enlace=(await PedirAsync(navegador,html,dia,new(){["Formulario.ServicioId"]=servicio.ToString()})).Headers.Location!.ToString();
        var pagina=await navegador.GetStringAsync(enlace);
        var cambio=await navegador.PostAsync(enlace+"/cambiar",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=Antifalsificacion(pagina)}));
        Assert.Equal(HttpStatusCode.Redirect,cambio.StatusCode); Assert.Equal("/citas",cambio.Headers.Location!.ToString());
        Assert.Equal(3,await bd.EscalarAsync<int>("SELECT Estado FROM ReservasCitas"));
        Assert.Equal(HttpStatusCode.Gone,(await navegador.GetAsync(enlace)).StatusCode);
        // La hora vuelve a estar libre y se puede pedir de nuevo
        html=await navegador.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}&servicioId={servicio}");
        Assert.Equal(HttpStatusCode.Redirect,(await PedirAsync(navegador,html,dia,new(){["Formulario.ServicioId"]=servicio.ToString()})).StatusCode);
        Assert.Equal(2,await bd.EscalarAsync<int>("SELECT COUNT(*) FROM ReservasCitas"));
    }
    [Fact]
    public void Los_meses_solo_cambian_hacia_donde_hay_dias_con_hueco()
    {
        DateOnly[] huecos=[new(2026,12,21),new(2026,12,28),new(2027,2,3),new(2027,2,1)];
        PeluqueriaLucia.Web.Models.ReservaPagina En(DateOnly dia)=>new(new(),[],new(dia,30,[]),new(2026,12,18),huecos.ToHashSet());

        Assert.Equal((null,new DateOnly(2027,2,1)),(En(new(2026,12,21)).MesAnterior,En(new(2026,12,21)).MesSiguiente));
        Assert.Equal((new DateOnly(2026,12,21),null),(En(new(2027,2,3)).MesAnterior,En(new(2027,2,3)).MesSiguiente));
    }
    [Fact]
    public void En_el_movil_sobran_las_semanas_pasadas_y_la_ultima_se_completa_con_el_mes_siguiente()
    {
        PeluqueriaLucia.Web.Models.ReservaPagina En(DateOnly dia,DateOnly hoy)=>new(new(),[],new(dia,30,[]),hoy,new HashSet<DateOnly>());

        // Un domingo sigue siendo de su semana, que empieza el lunes
        foreach(var hoy in new DateOnly[]{new(2026,12,21),new(2026,12,27)})
        {
            Assert.True(En(hoy,hoy).EsDeSemanaPasada(new(2026,12,20)));
            Assert.False(En(hoy,hoy).EsDeSemanaPasada(new(2026,12,21)));
        }
        // Diciembre de 2026 acaba en jueves; enero de 2027, en domingo; febrero de 2027, también en domingo
        Assert.Equal([new(2027,1,1),new(2027,1,2),new(2027,1,3)],En(new(2026,12,28),new(2026,12,28)).DiasQueCompletanElMes);
        Assert.Empty(En(new(2027,1,4),new(2026,12,28)).DiasQueCompletanElMes);
        Assert.Empty(En(new(2027,2,4),new(2026,12,28)).DiasQueCompletanElMes);
        Assert.Equal(6,En(new(2027,5,4),new(2026,12,28)).DiasQueCompletanElMes.Count());
    }
    [Fact]
    public async Task Las_horas_se_separan_en_manana_y_tarde_y_el_mes_se_cambia_deslizando()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        var dia=DiaLibre();
        foreach(var (ruta,manana,tarde) in new[]{("/citas","Mañana","Tarde"),("/en/citas","Morning","Afternoon")})
        {
            var html=WebUtility.HtmlDecode(await navegador.GetStringAsync($"{ruta}?dia={dia:yyyy-MM-dd}"));
            var horas=Regex.Matches(html,"name=\"Formulario.Hora\" value=\"([^\"]+)\"").Select(h=>TimeOnly.Parse(h.Groups[1].Value)).ToList();
            Assert.Equal(horas.Any(h=>h.Hour<14)?1:0,Regex.Count(html,$"<span class=\"agenda-horas-parte\">{manana}</span>"));
            Assert.Equal(horas.Any(h=>h.Hour>=14)?1:0,Regex.Count(html,$"<span class=\"agenda-horas-parte\">{tarde}</span>"));
            Assert.Contains("data-deslizar-mes",html); Assert.Contains("/js/calendario-deslizar.js",html);
        }
    }
    [Fact]
    public async Task La_cabecera_tapa_en_el_movil_lo_que_queda_por_encima_de_ella()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        // Safari colorea la barra de estado del iPhone con el fondo del propio elemento fijo: no puede quedar transparente
        var publico=await navegador.GetStringAsync("/css/publico.css");
        Assert.Contains(".cabecera-publica { background-color:var(--bg); }",publico);
        Assert.Contains(".cabecera-publica::before { top:-120px; background:var(--bg);",publico);
        Assert.Matches(new Regex(@"\.topbar::before \{[^}]*inset: -120px 0 0;[^}]*background: var\(--bg\);"),await navegador.GetStringAsync("/css/layout.css"));
    }
    [Fact]
    public async Task Calendario_solo_deja_pulsar_los_dias_con_hueco()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        var dia=DiaLibre(); var cerrado=dia.AddDays(1); while(cerrado.DayOfWeek==DayOfWeek.Sunday) cerrado=cerrado.AddDays(1);
        await using(var db=bd.Contexto()){ db.CierresAgenda.Add(new PeluqueriaLucia.Domain.Agenda.CierreAgenda{Dia=cerrado,Motivo="Festivo"}); await db.SaveChangesAsync(); }
        var html=await navegador.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}");
        Assert.Contains($"href=\"/citas?dia={dia:yyyy-MM-dd}&amp;servicioId=\"",html);
        // El día cerrado se ve atenuado y no se puede pulsar; tampoco los días ya pasados
        Assert.DoesNotContain($"dia={cerrado:yyyy-MM-dd}&amp;",html); Assert.Contains("agenda-dia deshabilitado",html);
        Assert.DoesNotContain($"dia={DateTime.Today.AddDays(-1):yyyy-MM-dd}&amp;",html);
        // Sin día elegido, la página abre el primero con hueco
        Assert.Matches("class=\"agenda-dia seleccionado( hoy)?\" href=",await navegador.GetStringAsync("/citas"));
    }
    [Fact]
    public async Task Hora_ocupada_se_ve_tachada_sin_texto_y_no_se_puede_elegir()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync();await using var fabrica=new FabricaWeb(bd.Cadena);using var navegador=fabrica.Cliente();
        var dia=DiaLibre(); var html=await navegador.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}");
        var hora=Regex.Match(html,"name=\"Formulario.Hora\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.Equal(HttpStatusCode.Redirect,(await PedirAsync(navegador,html,dia)).StatusCode);
        // Solo se ve la hora (la tacha el CSS); «ocupado» lo dice el lector de pantalla, en el idioma de la página
        foreach(var (ruta,ocupado) in new[]{($"/citas?dia={dia:yyyy-MM-dd}","ocupado"),($"/en/citas?dia={dia:yyyy-MM-dd}","taken")})
        {
            var pagina=await navegador.GetStringAsync(ruta);
            Assert.Contains($"<label class=\"agenda-hora-ocupada\"><input type=\"radio\" disabled aria-label=\"{hora}, {ocupado}\" /><span>{hora}</span></label>",pagina);
            Assert.DoesNotContain($"name=\"Formulario.Hora\" value=\"{hora}\"",pagina);
            Assert.DoesNotContain("Ocupado",pagina); Assert.DoesNotContain("Taken",pagina);
        }
    }
    [Fact]
    public Task Enlace_publico_exige_post_antifalsificacion_y_no_expone_contacto() => ResponderPropuestaAsync("", "Estado=1 AND AceptadaUtc IS NOT NULL", "Cita confirmada");
    [Fact]
    public Task Decir_que_no_puede_exige_post_antifalsificacion_cancela_la_cita_y_ofrece_otra_hora() => ResponderPropuestaAsync("/declinar", "Estado=3 AND ConfirmacionHash IS NULL", "Elegir otra hora");

    private static async Task ResponderPropuestaAsync(string respuestaCliente, string queda, string texto)
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync(); await using var fabrica = new FabricaWeb(bd.Cadena, reloj: new Reloj());
        using var cliente = fabrica.Cliente();
        string enlace;
        await using (var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateAsyncScope(fabrica.Services))
        {
            var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<PeluqueriaLucia.Infrastructure.Persistencia.PeluqueriaDbContext>(scope.ServiceProvider);
            var agenda = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<PeluqueriaLucia.Application.Agenda.IAgendaService>(scope.ServiceProvider);
            var secretos = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<PeluqueriaLucia.Application.Abstracciones.IProtectorSecretos>(scope.ServiceProvider);
            var admin = PeluqueriaLucia.Domain.Seguridad.Administrador.Crear("enlace", "hash-prueba", DateTime.UtcNow); db.Add(admin); await db.SaveChangesAsync();
            var solicitud = await agenda.SolicitarAsync(new(Guid.NewGuid(),new(2026,10,12),new(10,0),"612345678","Ana",null,"ip","ana@example.test","Prueba",PeluqueriaLucia.Domain.Comun.Sexo.Mujer),default);
            var r = (await agenda.ListarAsync(new(2026,10,12),new(2026,10,12),default)).Single();
            Assert.True(solicitud.Exito);
            Assert.True((await agenda.GestionarAsync(new(r.Id,Convert.ToBase64String(r.Version),PeluqueriaLucia.Domain.Agenda.EstadoCita.Confirmada,30,true,null,admin.Id),default)).Exito);
            var m = (await agenda.MensajesAsync(default)).Single();
            enlace = "/citas/confirmar/" + secretos.Leer(m.TokenProtegido!,"confirmacion-cita");
        }
        var respuesta = await cliente.GetAsync(enlace); Assert.Equal(HttpStatusCode.OK,respuesta.StatusCode);
        Assert.Equal("no-referrer",respuesta.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("no-store",respuesta.Headers.CacheControl!.ToString());
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("Confirmar cita",html); Assert.Contains($"action=\"{enlace}/declinar\"",html); Assert.DoesNotContain("ana@example.test",html); Assert.DoesNotContain("612345678",html); Assert.DoesNotContain("612 345 678",html);
        Assert.Equal(1,await bd.EscalarAsync<int>("SELECT COUNT(*) FROM ReservasCitas WHERE Estado=5"));
        Assert.Equal(HttpStatusCode.BadRequest,(await cliente.PostAsync(enlace+respuestaCliente,new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        var token = WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var respondida=await cliente.PostAsync(enlace+respuestaCliente,new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=token}));
        Assert.Equal(HttpStatusCode.Redirect,respondida.StatusCode);
        Assert.Contains(texto,WebUtility.HtmlDecode(await cliente.GetStringAsync(respondida.Headers.Location)));
        Assert.Equal(1,await bd.EscalarAsync<int>($"SELECT COUNT(*) FROM ReservasCitas WHERE {queda}"));
        Assert.Equal(HttpStatusCode.Gone,(await cliente.GetAsync(enlace)).StatusCode);
    }
    [Fact]
    public async Task Publico_puede_solicitar_sin_ver_telefonos_y_admin_requiere_sesion()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync(); await using var fabrica=new FabricaWeb(bd.Cadena); using var cliente=fabrica.Cliente();
        var ahora=TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var dia=DateOnly.FromDateTime(ahora.DateTime).AddDays(2); while(dia.DayOfWeek==DayOfWeek.Sunday) dia=dia.AddDays(1);
        var html=await cliente.GetStringAsync("/citas?dia="+dia.ToString("yyyy-MM-dd"));
        Assert.DoesNotMatch("(?i)\\bstyle\\s*=", html);
        Assert.Contains("<li hidden>", html);
        var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var id=Regex.Match(html,"name=\"Formulario.SolicitudId\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var hora=Regex.Match(html,"name=\"Formulario.Hora\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token); Assert.NotEmpty(id); Assert.NotEmpty(hora);
        var invalida = await cliente.PostAsync("/citas", new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["__RequestVerificationToken"] = token, ["Formulario.SolicitudId"] = id,
            ["Formulario.Dia"] = dia.ToString("yyyy-MM-dd"), ["Formulario.Hora"] = hora,
            ["Formulario.Telefono"] = "incorrecto", ["Formulario.Consentimiento"] = "true"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        var errores = await invalida.Content.ReadAsStringAsync();
        Assert.Contains("validation-summary-errors", errores);
        Assert.DoesNotMatch("(?i)\\bstyle\\s*=", errores);
        Assert.Contains("style-src 'self'", invalida.Headers.GetValues("Content-Security-Policy").Single());
        var r=await cliente.PostAsync("/citas",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=token,["Formulario.SolicitudId"]=id,["Formulario.Dia"]=dia.ToString("yyyy-MM-dd"),["Formulario.Hora"]=hora,["Formulario.Nombre"]="Ana",["Formulario.Apellido"]="Prueba",["Formulario.Sexo"]="Mujer",["Formulario.Correo"]="ana@example.test",["Formulario.Telefono"]="612345678",["Formulario.Consentimiento"]="true"}));
        Assert.Equal(HttpStatusCode.Redirect,r.StatusCode); Assert.Equal("/citas/recibida",r.Headers.Location!.ToString());
        Assert.Equal(1,await bd.EscalarAsync<int>("SELECT COUNT(*) FROM ReservasCitas"));
        var disponibilidad=await cliente.GetStringAsync("/citas/disponibilidad?dia="+dia.ToString("yyyy-MM-dd"));
        Assert.DoesNotContain("612345678",disponibilidad);
        Assert.Equal(HttpStatusCode.Redirect,(await cliente.GetAsync("/admin/agenda")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await cliente.GetAsync("/admin/agenda/avisos")).StatusCode);
        foreach(var ruta in new[]{"/admin/agenda/falta","/admin/agenda/corregir-falta","/admin/agenda/vincular-cliente","/admin/Clientes/Reconocer"})
            Assert.Equal(HttpStatusCode.Redirect,(await cliente.PostAsync(ruta,new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await cliente.PostAsync("/citas",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
    }

    [Fact]
    public async Task Publico_filtra_los_cuidados_por_publico_y_puede_preguntar_por_uno_que_no_esta()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync(); await using var fabrica=new FabricaWeb(bd.Cadena); using var cliente=fabrica.Cliente();
        var ahora=TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var dia=DateOnly.FromDateTime(ahora.DateTime).AddDays(2); while(dia.DayOfWeek==DayOfWeek.Sunday) dia=dia.AddDays(1);
        var html=WebUtility.HtmlDecode(await cliente.GetStringAsync($"/citas?dia={dia:yyyy-MM-dd}&otro=Alisado%20de%20keratina&para=Hombre"));
        Assert.Contains("data-buscable-libre=\"otro\"",html); Assert.Contains("/js/select-buscable.js",html); Assert.Contains("/js/agenda-publica.js",html);
        Assert.Matches("<option value=\"\\d+\" data-sexo=\"Hombre\"",html); Assert.Matches("<option value=\"\\d+\" data-sexo=\"Mujer\"",html); Assert.Matches("<option value=\"\\d+\" data-sexo=\"Otro\"",html);
        Assert.Contains("name=\"para\" value=\"Hombre\" checked=\"checked\"",html);
        // «¿Para quién es la cita?» es el sexo de la reserva: el formulario ya no lo pregunta otra vez
        Assert.Contains("name=\"Formulario.Sexo\" value=\"Hombre\" data-sexo-cita",html); Assert.DoesNotMatch("type=\"radio\"[^>]*name=\"Formulario.Sexo\"",html);
        Assert.Contains("name=\"para\" value=\"Otro\"",html); Assert.DoesNotContain("name=\"para\" value=\"\"",html);
        Assert.Matches("name=\"Formulario.ServicioOtro\" value=\"Alisado de keratina\"",html);
        Assert.Contains("&otro=Alisado%20de%20keratina&para=Hombre",html);
        var token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var id=Regex.Match(html,"name=\"Formulario.SolicitudId\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var hora=Regex.Match(html,"name=\"Formulario.Hora\" value=\"([^\"]+)\"").Groups[1].Value;
        var r=await cliente.PostAsync("/citas",new FormUrlEncodedContent(new Dictionary<string,string>{["__RequestVerificationToken"]=token,["Formulario.SolicitudId"]=id,
            ["Formulario.Dia"]=dia.ToString("yyyy-MM-dd"),["Formulario.Hora"]=hora,["Formulario.ServicioOtro"]="Alisado de keratina",["Formulario.Nombre"]="Pablo",["Formulario.Apellido"]="Prueba",
            ["Formulario.Sexo"]="Hombre",["Formulario.Correo"]="",["Formulario.Telefono"]="612345670",["Formulario.Consentimiento"]="true"}));
        Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);
        Assert.Equal("Consulta: Alisado de keratina",await bd.EscalarAsync<string>("SELECT ServicioNombre FROM ReservasCitas"));
    }

    [Fact]
    public async Task La_reserva_pone_el_titulo_y_los_paneles_en_una_sola_escena()
    {
        await using var bd=await BaseDeDatosPrueba.CrearAsync(); await using var fabrica=new FabricaWeb(bd.Cadena); using var cliente=fabrica.Cliente();
        var html=WebUtility.HtmlDecode(await cliente.GetStringAsync($"/citas?dia={DiaLibre():yyyy-MM-dd}"));
        // Título corto en una línea, sin el sello de al lado, y justo debajo el calendario y el formulario: en escritorio la
        // escena mide lo que queda de pantalla bajo la cabecera (agenda.css) y se ve entera al llegar
        Assert.Matches(new Regex("<div class=\"agenda-escena\">\\s*<header class=\"seccion-publica agenda-intro\">.*?</header>\\s*<section class=\"seccion-publica agenda-publica\">",RegexOptions.Singleline),html);
        Assert.Contains("Tu próximo cuidado, <em>a un paso.</em></h1>",html);
        Assert.DoesNotContain("agenda-sello",html);
        // El alto de la cabecera lo mide app.js (--alto-cabecera) sobre la cabecera marcada
        Assert.Contains("<header class=\"cabecera-publica\" data-cabecera>",html); Assert.Contains("/js/app.js",html);
    }
}
