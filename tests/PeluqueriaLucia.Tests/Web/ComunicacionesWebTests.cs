using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Tests.Integracion;

namespace PeluqueriaLucia.Tests.Web;

public sealed class ComunicacionesWebTests(SeguridadWebFixture fixture) : IClassFixture<SeguridadWebFixture>
{
    [Fact]
    public async Task Calendario_filtros_borrado_y_comunicaciones_exigen_sesion_y_funcionan()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var anonimo = fabrica.Cliente();
        Assert.Equal(HttpStatusCode.Redirect, (await anonimo.GetAsync("/admin/comunicaciones")).StatusCode);
        foreach (var ruta in new[] { "/admin/comunicaciones/texto", "/admin/comunicaciones/enviar", "/admin/comunicaciones/whatsapp-enviado", "/admin/comunicaciones/cancelar", "/admin/agenda/eliminar", "/admin/agenda/cancelar" })
            Assert.Equal(HttpStatusCode.Redirect, (await anonimo.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>()))).StatusCode);

        // Una cita cancelada y otra confirmada el mismo día, creadas directamente en la base
        var dia = new DateTime(2026, 11, 18, 10, 0, 0);
        Guid cancelada, confirmada;
        await using (var db = fixture.Bd.Contexto())
        {
            ReservaCita Cita(DateTime inicio, EstadoCita estado) => new()
            {
                Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = inicio, Fin = inicio.AddMinutes(30), Nombre = "Prueba calendario", Telefono = "+34612345678",
                Correo = "cal@example.test", Canal = CanalConfirmacion.Correo, Origen = OrigenCita.Panel, Estado = estado, ServicioNombre = "Corte",
                CreadaUtc = DateTime.UtcNow, ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(30), IpHash = "x",
            };
            var a = Cita(dia, EstadoCita.Cancelada); var b = Cita(dia.AddHours(2), EstadoCita.Confirmada);
            db.AddRange(a, b); await db.SaveChangesAsync();
            cancelada = a.Id; confirmada = b.Id;
        }

        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var abiertas = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/agenda?dia=2026-11-18"));
        Assert.Contains("calendario-grid", abiertas);
        // En el móvil se cambia de mes deslizando sobre el calendario (calendario-deslizar.js pulsa estas flechas)
        Assert.Contains("data-deslizar-mes", abiertas);
        Assert.Matches("href=\"/admin/agenda\\?dia=2026-10-01&estado=Abiertas\" data-mes=\"anterior\"", abiertas);
        Assert.Matches("href=\"/admin/agenda\\?dia=2026-12-01&estado=Abiertas\" data-mes=\"siguiente\"", abiertas);
        Assert.Contains("noviembre 2026", abiertas);
        Assert.Contains("12:00", abiertas);
        Assert.Contains("action=\"/admin/agenda/cancelar\"", abiertas);
        var canceladas = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/agenda?dia=2026-11-18&estado=Canceladas"));
        Assert.Contains("action=\"/admin/agenda/eliminar\"", canceladas);
        Assert.DoesNotContain("action=\"/admin/agenda/cancelar\"", canceladas);
        Assert.DoesNotContain("12:00", canceladas);
        Assert.DoesNotContain("Comunicaciones</h2>", canceladas);

        var token = await TokenAsync(admin, "/admin/agenda?dia=2026-11-18&estado=Canceladas");
        // Cancelar vuelve a la pantalla desde la que se pidió; a una dirección de fuera, nunca
        var version = Regex.Match(abiertas, "name=\"version\" value=\"([^\"]+)\"").Groups[1].Value;
        var cancelar = await admin.PostAsync("/admin/agenda/cancelar", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["id"] = confirmada.ToString(), ["version"] = version, ["dia"] = "2026-11-18", ["volver"] = "/admin/Visitas?fecha=2026-11-18", ["__RequestVerificationToken"] = token }));
        Assert.Equal("/admin/Visitas?fecha=2026-11-18", cancelar.Headers.Location?.OriginalString);
        var borrada = await admin.PostAsync("/admin/agenda/eliminar", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["id"] = cancelada.ToString(), ["dia"] = "2026-11-18", ["volver"] = "https://example.test/", ["__RequestVerificationToken"] = token }));
        Assert.StartsWith("/admin/agenda?dia=2026-11-18", borrada.Headers.Location?.OriginalString, StringComparison.OrdinalIgnoreCase);
        await using (var db = fixture.Bd.Contexto())
        {
            Assert.Equal(EstadoCita.Cancelada, (await db.ReservasCitas.FindAsync(confirmada))!.Estado);
            Assert.Null(await db.ReservasCitas.FindAsync(cancelada));
        }

        var comunicaciones = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones"));
        Assert.Contains("<h1>Comunicaciones</h1>", comunicaciones);
        Assert.Contains("href=\"/admin/comunicaciones?filtro=enviados\"", comunicaciones);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/comunicaciones?filtro=todos")).StatusCode);

        // Buscador: por destinatario o texto, sin distinguir mayúsculas ni acentos, y los filtros conservan la búsqueda
        await using (var db = fixture.Bd.Contexto())
        {
            db.Add(new MensajeCita { Id = Guid.NewGuid(), ReservaId = confirmada, Canal = CanalConfirmacion.Correo, Destinatario = "cal@example.test", Estado = EstadoNotificacion.Manual,
                CreadoUtc = DateTime.UtcNow, ProcesadoUtc = DateTime.UtcNow, Texto = "Aviso de prueba del calendario con acentuación" });
            await db.SaveChangesAsync();
        }
        var encontrado = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones?filtro=todos&q=ACENTUACION"));
        Assert.Contains("Aviso de prueba del calendario", encontrado);
        Assert.Contains("1 aviso encontrado", encontrado);
        Assert.Contains("href=\"/admin/comunicaciones?filtro=enviados&q=ACENTUACION\"", encontrado);
        Assert.Contains("data-buscar-al-escribir", encontrado);
        var nada = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones?filtro=todos&q=zzzz-sin-coincidencia"));
        Assert.Contains("No hay avisos que coincidan", nada);
        Assert.DoesNotContain("Aviso de prueba del calendario", nada);
    }

    [Fact]
    public async Task Cita_que_pasa_del_cierre_se_avisa_en_la_agenda_y_sus_horas_se_marcan()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        // Un jueves dentro de unas semanas: lunes a viernes, mañana de 9:45 a 13:00 y tarde de 15:00 a 19:00
        var dia = DateOnly.FromDateTime(DateTime.Today.AddDays(40));
        while (dia.DayOfWeek != DayOfWeek.Thursday) dia = dia.AddDays(1);
        await using (var db = fixture.Bd.Contexto())
        {
            var inicio = dia.ToDateTime(new TimeOnly(10, 0));
            db.Add(new ReservaCita
            {
                Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = inicio, Fin = inicio.AddMinutes(200), Nombre = "Mechas", Apellido = "Largas", Telefono = "+34612345678",
                Correo = "mechas@example.test", Canal = CanalConfirmacion.Correo, Origen = OrigenCita.Web, Estado = EstadoCita.Pendiente, ServicioNombre = "Todo mechas",
                CreadaUtc = DateTime.UtcNow, ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(1), IpHash = "x",
            });
            await db.SaveChangesAsync();
        }

        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var agenda = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/agenda?dia={dia:yyyy-MM-dd}"));
        Assert.Contains("Pasa del cierre", agenda);
        Assert.Contains("Acaba a las 13:20, 20 min después del cierre (13:00).", agenda);
        Assert.Contains("Prepara la propuesta solo si ese día podéis alargar", agenda);

        // 250 min no caben en ningún tramo: las horas libres de los dos se alargan pasado su cierre
        var huecos = System.Text.Json.JsonDocument.Parse(await admin.GetStringAsync($"/admin/agenda/huecos?dia={dia:yyyy-MM-dd}&minutos=250")).RootElement;
        var alargadas = huecos.GetProperty("alargadas").EnumerateArray().ToDictionary(a => a.GetProperty("hora").GetString()!, a => a.GetProperty("cierre").GetString());
        Assert.Equal("19:00", alargadas["15:00"]);
        Assert.DoesNotContain("10:00", alargadas.Keys);
        Assert.Empty(System.Text.Json.JsonDocument.Parse(await admin.GetStringAsync($"/admin/agenda/huecos?dia={dia:yyyy-MM-dd}&minutos=30")).RootElement.GetProperty("alargadas").EnumerateArray());
        var nueva = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/agenda/nueva?dia={dia:yyyy-MM-dd}"));
        Assert.Contains("data-horas-alargue", nueva);
    }

    [Fact]
    public async Task Los_filtros_del_dia_cuentan_sus_citas_y_cada_tarjeta_pliega_su_gestion()
    {
        // Abiertas: una confirmada, una solicitud de la web y un bloqueo. Canceladas: una cancelada y un bloqueo quitado. Completadas: una.
        var dia = new DateTime(2026, 11, 26, 9, 0, 0);
        await using (var db = fixture.Bd.Contexto())
        {
            ReservaCita Cita(int hora, EstadoCita estado, string nombre, OrigenCita origen = OrigenCita.Panel) => new()
            {
                Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = dia.AddHours(hora), Fin = dia.AddHours(hora).AddMinutes(40), Nombre = nombre,
                Telefono = origen == OrigenCita.Bloqueo ? "" : "+34612345678", Correo = "tarjetas@example.test", Canal = CanalConfirmacion.WhatsApp,
                Origen = origen, Estado = estado, ServicioNombre = origen == OrigenCita.Bloqueo ? "" : "Corte", CreadaUtc = DateTime.UtcNow,
                ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(30), IpHash = "x",
            };
            db.AddRange(Cita(0, EstadoCita.Confirmada, "Confirmada tarjetas"), Cita(1, EstadoCita.Pendiente, "Solicitud tarjetas", OrigenCita.Web),
                Cita(2, EstadoCita.Confirmada, "Formación tarjetas", OrigenCita.Bloqueo), Cita(3, EstadoCita.Cancelada, "Cancelada tarjetas"),
                Cita(4, EstadoCita.Cancelada, "Recado quitado tarjetas", OrigenCita.Bloqueo), Cita(5, EstadoCita.Completada, "Completada tarjetas"));
            await db.SaveChangesAsync();
        }

        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var abiertas = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/agenda?dia=2026-11-26"));
        foreach (var (filtro, cuantas) in new[] { ("Abiertas", 3), ("Canceladas", 2), ("Completadas", 1), ("Todas", 6) })
            Assert.Matches($">{filtro} <span class=\"segmento-cuenta\">{cuantas}</span></a>", abiertas);

        // Un bloqueo quitado ya no sale entre las abiertas, sino entre las canceladas
        Assert.Contains("Formación tarjetas", abiertas);
        Assert.DoesNotContain("Recado quitado tarjetas", abiertas);
        var canceladas = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/agenda?dia=2026-11-26&estado=Canceladas"));
        Assert.Contains("Recado quitado tarjetas", canceladas);
        Assert.Contains("<span class=\"pill tint-gray\">Bloqueo quitado</span>", canceladas);

        // Franja y etiqueta del color del estado; la solicitud por revisar sale abierta y la confirmada, plegada
        Assert.Contains("<article class=\"card agenda-cita tint-green\">", abiertas);
        Assert.Contains("<article class=\"card agenda-cita tint-orange\">", abiertas);
        Assert.Contains("<article class=\"card agenda-cita tint-gray agenda-bloqueo\">", abiertas);
        Assert.Matches("<details class=\"agenda-cita-gestion\" open=\"open\">\\s*<summary><svg[^>]*>.*?</svg> Revisar la solicitud</summary>", abiertas);
        Assert.Matches("<details class=\"agenda-cita-gestion\">\\s*<summary><svg[^>]*>.*?</svg> Gestionar la cita</summary>", abiertas);
        // Cada una se cancela desde su tarjeta, con una confirmación que dice de quién es
        Assert.Matches("data-confirmar=\"Confirmada tarjetas, el jueves 26 de noviembre a las 09:00\\.[^\"]*\"[^>]*data-confirmar-titulo=\"¿Cancelar la cita\\?\"", abiertas);
        Assert.Contains("data-confirmar-titulo=\"¿Rechazar la solicitud?\"", abiertas);
        Assert.Contains("data-confirmar-titulo=\"¿Quitar el bloqueo?\"", abiertas);
        Assert.Contains("Aviso por WhatsApp", abiertas);
        Assert.Contains("Confirmada tarjetas</h3>", abiertas);
        Assert.Contains("<p>Corte · 40 min</p>", abiertas);
    }

    [Fact]
    public async Task El_menu_cuenta_en_rojo_las_comunicaciones_por_enviar()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var panel = await admin.GetStringAsync("/admin");
        Assert.Contains("Comunicaciones <span class=\"nav-globo\" data-comunicaciones-contador></span></a>", panel);
        Assert.Contains("<span class=\"tab-contador\" data-comunicaciones-contador></span>", panel);

        var antes = await PorEnviarAsync(admin);
        await using (var db = fixture.Bd.Contexto())
        {
            var inicio = new DateTime(2026, 11, 27, 10, 0, 0);
            var cita = new ReservaCita
            {
                Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = inicio, Fin = inicio.AddMinutes(30), Nombre = "Contador", Telefono = "+34612345678",
                Correo = "contador@example.test", Canal = CanalConfirmacion.Correo, Origen = OrigenCita.Panel, Estado = EstadoCita.Confirmada,
                ServicioNombre = "Corte", CreadaUtc = DateTime.UtcNow, ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(30), IpHash = "x",
            };
            db.Add(cita);
            // Cuentan los sin enviar, los rechazados y los inciertos; no los enviados, los marcados a mano ni los obsoletos
            foreach (var estado in Enum.GetValues<EstadoNotificacion>())
                db.Add(new MensajeCita { Id = Guid.NewGuid(), ReservaId = cita.Id, Canal = CanalConfirmacion.Correo, Destinatario = "contador@example.test",
                    Estado = estado, CreadoUtc = DateTime.UtcNow, Texto = "Aviso del contador del menú" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(antes + 3, await PorEnviarAsync(admin));
    }

    [Fact]
    public async Task Cancelar_el_envio_de_una_confirmacion_borra_la_cita_y_el_de_una_cancelacion_solo_descarta_el_aviso()
    {
        using var fabrica = new FabricaWeb(fixture.Bd.Cadena);
        using var admin = fabrica.Cliente();
        await EntrarAsync(admin);
        var inicio = DateTime.Today.AddDays(6).AddHours(11);
        var marca = Guid.NewGuid().ToString("N")[..8];
        MensajeCita Aviso(ReservaCita r, CanalConfirmacion canal, EstadoNotificacion estado, string texto) => new()
        {
            Id = Guid.NewGuid(), ReservaId = r.Id, Canal = canal, Destinatario = canal == CanalConfirmacion.Correo ? r.Correo : r.Telefono,
            Estado = estado, CreadoUtc = DateTime.UtcNow, Texto = texto,
        };
        ReservaCita Cita(DateTime hora, EstadoCita estado) => new()
        {
            Id = Guid.NewGuid(), SolicitudId = Guid.NewGuid(), Inicio = hora, Fin = hora.AddMinutes(45), Nombre = "Cancelar " + marca, Telefono = "+34612345678",
            Correo = marca + "@example.test", Canal = CanalConfirmacion.Correo, Origen = OrigenCita.Web, Estado = estado, ServicioNombre = "Color",
            CreadaUtc = DateTime.UtcNow, ActualizadaUtc = DateTime.UtcNow, CaducaUtc = DateTime.UtcNow.AddDays(30), IpHash = "x",
        };
        var confirmada = Cita(inicio, EstadoCita.Confirmada);
        var cancelada = Cita(inicio.AddHours(3), EstadoCita.Cancelada);
        var confirmacion = Aviso(confirmada, CanalConfirmacion.Correo, EstadoNotificacion.Pendiente, $"Tu cita {marca} queda confirmada. ¡Te esperamos!");
        // El correo de la cancelación lo rechazó el servidor y espera su copia por WhatsApp: no sale ninguno de los dos
        var rechazado = Aviso(cancelada, CanalConfirmacion.Correo, EstadoNotificacion.Error, $"Tu cita {marca} se ha cancelado. Llámanos.");
        var respaldo = Aviso(cancelada, CanalConfirmacion.WhatsApp, EstadoNotificacion.Pendiente, rechazado.Texto);
        await using (var db = fixture.Bd.Contexto())
        {
            db.AddRange(confirmada, cancelada, confirmacion, rechazado, respaldo);
            db.Add(new AvisoSalon { Id = Guid.NewGuid(), ReservaId = confirmada.Id, Destinatario = "salon@example.test", Estado = EstadoNotificacion.Pendiente, CreadoUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        // Solo «Enviar correo» o «Cancelar el envío», que pregunta antes en el modal lo que va a pasar
        var pagina = WebUtility.HtmlDecode(await admin.GetStringAsync($"/admin/comunicaciones?q={marca}"));
        Assert.DoesNotContain("Guardar sin enviar", pagina);
        Assert.Contains("formaction=\"/admin/comunicaciones/cancelar\" formnovalidate", pagina);
        var hora = inicio.ToString("'el' dddd d 'de' MMMM 'a las' HH:mm", System.Globalization.CultureInfo.GetCultureInfo("es-ES"));
        Assert.Contains($"data-confirmar=\"Si borras este mensaje de confirmación, se borra la cita {hora} porque no se ha confirmado.", pagina);
        Assert.Contains("data-confirmar-accion=\"Borrar la cita\"", pagina);
        Assert.Contains("El cliente no recibirá este aviso. La cita se queda como está en la agenda.", pagina);
        Assert.Contains("data-confirmar-titulo=\"¿Cancelar el envío?\"", pagina);

        var token = await TokenAsync(admin, "/admin/comunicaciones");
        async Task<HttpResponseMessage> CancelarAsync(Guid id) => await admin.PostAsync("/admin/comunicaciones/cancelar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = id.ToString(), ["texto"] = "", ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, (await CancelarAsync(confirmacion.Id)).StatusCode);
        Assert.Contains($"cita {hora} borrada de la agenda", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones")));
        Assert.Equal(HttpStatusCode.Redirect, (await CancelarAsync(rechazado.Id)).StatusCode);
        Assert.Contains("Envío cancelado: el aviso no se enviará.", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones")));
        // Ya gestionado: no se puede volver a cancelar
        Assert.Equal(HttpStatusCode.Redirect, (await CancelarAsync(rechazado.Id)).StatusCode);
        Assert.Contains("Este aviso ya se ha enviado o gestionado.", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/comunicaciones")));

        await using (var db = fixture.Bd.Contexto())
        {
            // La confirmada se va con sus avisos al cliente y al salón; la cancelada se queda, con sus avisos descartados
            Assert.Null(await db.ReservasCitas.FindAsync(confirmada.Id));
            Assert.False(await db.Set<MensajeCita>().AnyAsync(m => m.ReservaId == confirmada.Id));
            Assert.False(await db.Set<AvisoSalon>().AnyAsync(a => a.ReservaId == confirmada.Id));
            Assert.NotNull(await db.ReservasCitas.FindAsync(cancelada.Id));
            Assert.All(await db.Set<MensajeCita>().Where(m => m.ReservaId == cancelada.Id).ToListAsync(), m => Assert.Equal(EstadoNotificacion.Obsoleto, m.Estado));
        }
    }

    private static async Task<int> PorEnviarAsync(HttpClient admin)
    {
        using var json = System.Text.Json.JsonDocument.Parse(await admin.GetStringAsync("/admin/agenda/avisos"));
        return json.RootElement.GetProperty("comunicaciones").GetInt32();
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
