# Peluquería Lucía

Web pública y gestión interna de **Lucía Peluquería Ecológica**: reserva de citas, agenda, visitas y cobros, clientes, catálogo de servicios, tienda con su stock, gastos, galería de trabajos, sorteos y opiniones.

- **Versión actual:** 1.0.0. Qué cambia en cada versión: [CHANGELOG.md](CHANGELOG.md). Cada versión publicada está en las [releases](https://github.com/diegoesp10/PeluqueriaLuciaEspina/releases).
- **Tecnología:** ASP.NET Core 10 (MVC y Razor) con SQL Server y EF Core. En producción corre en Azure App Service, con Azure SQL y Key Vault, detrás de Cloudflare.
- **Acceso:** la web es pública, en español y en inglés (`/en/…`). La gestión está en `/admin`, solo en español, y pide contraseña y Authenticator. No hay registro público ni contraseña por defecto.

## Qué hace

### Web pública

| Ruta | Qué hay |
| --- | --- |
| `/` | Presentación del salón: logo, fachada, contacto, mapa y acceso a la reserva. |
| `/servicios` | Servicios y precios publicados desde el catálogo, por categorías. |
| `/citas` | **Reserva de citas** en la agenda propia del salón (ver abajo). |
| `/galeria` | **Galería de resultados**: fotos de trabajos que el salón publica, con el consentimiento de la clienta y sin ningún dato suyo. |
| `/opiniones` | Reseñas con estrellas y fotos opcionales, verificadas con el código de un ticket cobrado y moderadas desde el panel. |
| `/sorteos` | Sorteos en marcha: premios, cómo participar y un tablero con los números. También salen como aviso flotante en la web. |
| `/privacidad`, `/terminos` | Textos legales con el titular, el NIF y el correo de `contenido-publico.json`. |

**Reserva de citas.**

- El calendario solo deja pulsar los días con alguna hora libre para el cuidado elegido.
- Las horas ocupadas salen tachadas y no se pueden elegir.
- Cambiar de día, mes o cuidado no recarga la página, y lo escrito se conserva.
- El formulario pide nombre, apellidos, móvil y, si se quiere, correo. Dice al momento si ya eres cliente (solo sí o no, sin enseñar datos).
- Un **servicio del catálogo dentro del horario** se confirma en el momento con el botón «Confirmar cita», y su hora queda guardada diez minutos.
- **Una consulta, o una cita que pasa de la hora de cierre**, la revisa antes el salón, que envía una propuesta para aceptar.
- La confirmación llega por correo o, sin correo (o si el correo falla), por WhatsApp.

Detalle en [docs/AGENDA.md](docs/AGENDA.md).

**Buscadores e idiomas.** Hay `robots.txt`, `sitemap.xml` en los dos idiomas, URL canónicas y datos estructurados ([docs/SEO.md](docs/SEO.md)). Lo que el salón escribe para la web (servicios, galería, sorteos, respuestas a reseñas) se guarda en español y en inglés ([docs/IDIOMA.md](docs/IDIOMA.md)).

### Panel de gestión (`/admin`)

- **Panel principal**:
  - lo facturado, cobrado y pendiente de hoy, y los gastos del día;
  - cobros y gastos del mes por tipo, y productos por reponer;
  - actividad de la web en la última hora.
- **Avisos por correo** (en el panel principal):
  - con el check **«Confirmación de citas»** marcado, cada cita que un cliente confirma en la web llega por correo con quién, cuándo y qué cuidado;
  - el correo se elige en la misma tarjeta. Hasta entonces se usa el destino privado configurado en el servidor.
- **Agenda** (`/admin/agenda`):
  - calendario mensual con las citas de cada día y las solicitudes de la web;
  - horarios por tramos con su intervalo, y días de cierre;
  - citas dadas en el salón y bloqueos de tiempo, con confirmación directa de lo acordado por teléfono;
  - servicios más largos que el tramo y **dualidad de servicio** (otra cita a la vez, por ejemplo mientras actúa un tinte);
  - faltas de asistencia y vinculación de la cita con la ficha del cliente.
- **Comunicaciones**:
  - avisos a clientes por correo, con la plantilla del salón, o por WhatsApp manual;
  - se revisan antes de enviarlos;
  - cada ficha puede tener su canal preferido.
- **Visitas y cobros**:
  - por día, mes, año o histórico, con lo facturado, cobrado (efectivo y tarjeta) y pendiente;
  - cobro en efectivo, tarjeta o mixto, con **calculadora del cambio**;
  - una cita confirmada se cobra desde la agenda;
  - hasta cobrar, se editan los precios, servicios y productos de la visita.
- **Ticket** de caja (factura simplificada) con el NIF fiscal de la configuración privada [del entorno](docs/AZURE.md#configuración-privada-antes-de-la-primera-publicación):
  - se imprime en el navegador, o directo a la **impresora térmica** por USB con WebUSB (ESC/POS, sin diálogo; configuración en `ImpresoraTickets`);
  - la impresora necesita Chrome o Edge en HTTPS, y el driver WinUSB que instala Zadig;
  - la pestaña **Tickets** de «Visitas» los enseña por día, mes o año y los descarga en PDF, de uno en uno o todos los del periodo. Ver [docs/DISENO.md](docs/DISENO.md#tickets-en-pdf).
- **Gastos**:
  - del salón, con tipos editables y forma de pago;
  - salen en el panel, en el listado de visitas y en el Excel. Ver [docs/GASTOS.md](docs/GASTOS.md).
- **Exportación a Excel** del periodo que se ve: resumen, visitas, productos vendidos y gastos, cada cosa en su color.
- **Clientes**: buscador, ficha, historial de visitas, total gastado, preferencia de aviso, sus bonos y sus fotos de la galería.
- **Bonos**:
  - paquetes de servicios del catálogo, con huecos que se pueden elegir después;
  - se dan desde la ficha al precio sugerido (lo que costarían por separado) o a otro, y se cobran con su visita;
  - en cada visita se paga con ellos y llevan la cuenta de lo que queda de cada servicio;
  - la ficha, la lista de clientes (filtro «Con bono»), la agenda y la visita lo muestran; al generar la visita se descuentan ahí mismo;
  - en la reserva web, el cliente ve lo que le queda al poner su móvil y su correo. Ver [docs/BONOS.md](docs/BONOS.md).
- **Catálogo de servicios**:
  - fotos, duración, categoría pública, textos en los dos idiomas y publicación en la web;
  - cambiar un precio no altera las visitas ya hechas;
  - un servicio con visitas se archiva en vez de borrarse.
- **Productos de la tienda**:
  - referencia, código de barras (también con lector), categorías, fotos y stock;
  - el historial de movimientos explica siempre el stock;
  - coste de compra con su historial;
  - se venden o se usan en las visitas, y el stock se descuenta al cobrar. Ver [docs/PRODUCTOS.md](docs/PRODUCTOS.md).
- **Galería**:
  - trabajos con fotos de antes, después y resultado, consentimiento de la clienta, textos en los dos idiomas y publicación en la web;
  - en la web solo se enseña el resultado. Ver [docs/GALERIA.md](docs/GALERIA.md).
- **Sorteos**:
  - un lote de premios (servicios, productos de la tienda y productos de sorteo, como una cena o unas entradas) y participantes con su número;
  - ganador al azar con ruleta, o elegido por el salón;
  - aviso al ganador, entrega del premio e historial;
  - anuncios en la web entre fechas y tablero a pantalla completa. Ver [docs/SORTEOS.md](docs/SORTEOS.md).
- **Reseñas**: revisión, publicación, retirada y respuesta a las opiniones. Ver [docs/CONTENIDO-Y-MFA.md](docs/CONTENIDO-Y-MFA.md#opiniones-con-ticket).
- **Contacto de la web**: los teléfonos que se ven en la web y en los avisos.
- **Seguridad**: sesiones activas y cierre de las demás, cambio de contraseña, cambio de Authenticator con códigos de recuperación, intentos de acceso y llamadas por IP. Ver [docs/SEGURIDAD.md](docs/SEGURIDAD.md).

## Versiones y cambios

La aplicación lleva versión desde la **1.0.0**. Cada versión que llega a producción queda publicada como release de GitHub (`vX.Y.Z`), con sus notas y el paquete publicado. Los bugs corregidos y los cambios se apuntan en [CHANGELOG.md](CHANGELOG.md).

- **Qué número subir** (versionado semántico):
  - **1.0.1** si solo corrige errores;
  - **1.1.0** si añade o cambia algo compatible con lo anterior;
  - **2.0.0** si es un cambio grande que obliga a trabajar distinto o a cambiar los datos.
- **Mientras se trabaja en `develop`:** cada cambio o bug corregido se anota en la sección **Sin publicar** del CHANGELOG, en su apartado (*Añadido*, *Cambiado*, *Corregido*, *Eliminado*, *Seguridad*).
- **Para publicar una versión:**
  1. En el CHANGELOG, **Sin publicar** pasa a ser `## [X.Y.Z] - AAAA-MM-DD` y se deja otra vacía encima.
  2. Se sube `<Version>` en `Directory.Build.props` a esa misma X.Y.Z.
  3. Se abre la PR de `develop` a `main`. Su comprobación **«Comprobar versión y notas»** dice si saldrá una release y enseña las notas.
- **Al fusionar en `main`:**
  - «Pruebas y despliegue en Azure» publica la web y comprueba `/salud`;
  - si todo va bien, [`.github/workflows/release.yml`](.github/workflows/release.yml) crea la release `vX.Y.Z` en ese commit, con la sección del CHANGELOG como notas y el paquete Linux x64.
- **Si la versión ya estaba publicada**, no se crea ninguna; una PR que no sube versión publica la web igual.
- **Si la release falló** con el despliegue bien hecho, se lanza a mano: *Actions → Release → Run workflow* sobre `main`.
- **Los errores y mejoras se anotan como issues**, con los formularios *Error* y *Mejora*, que piden la versión. El repositorio es **público**: nunca se escriben datos de clientes ni contraseñas.

## Arquitectura

Capas al estilo de una arquitectura limpia. Cada capa solo conoce a la de debajo:

```
src/
  PeluqueriaLucia.Domain/          Entidades y reglas del negocio (clientes, visitas, agenda, productos, gastos, galería,
                                   sorteos…). Sin dependencias.
  PeluqueriaLucia.Application/     Casos de uso (servicios de aplicación) y los contratos que necesitan: repositorios,
                                   almacén de fotos, exportador, correo. Devuelven Resultado, no excepciones.
  PeluqueriaLucia.Infrastructure/  EF Core + SQL Server, migraciones, fotos en disco, Excel (ClosedXML) y credenciales.
  PeluqueriaLucia.Web/             ASP.NET Core MVC: web pública y área Admin protegida, vistas Razor, CSS y JS propios.
                                   Program.cs solo arranca; Startup.cs registra las capas y Configuracion/ tiene el detalle.
  Comunicaciones.Correo/           Biblioteca independiente de envío SMTP (MailKit).
  Comunicaciones.WhatsApp/         Biblioteca independiente de enlaces de WhatsApp manual.
tests/
  PeluqueriaLucia.Tests/           Dominio, integración contra SQL Server (incluidas las migraciones), flujos HTTP con
                                   WebApplicationFactory y pruebas de JavaScript con node --test.
```

Decisiones importantes:

- **Base de datos con datos reales.**
  - Las tablas conservan sus nombres de la versión anterior (`ServiciosClientes`, `ServiciosGenericos`…) y las entidades se mapean a ellas.
  - Las migraciones solo añaden y se aplican a mano antes de publicar. Ver [docs/DESPLIEGUE.md](docs/DESPLIEGUE.md) y [docs/AZURE.md](docs/AZURE.md).
- **Sin dependencias de internet en la página.** Estilos, iconos, fuentes y scripts (incluidos Lenis y GSAP) van dentro de la aplicación, sin CDN.
- **Carga rápida.**
  - CSS y JS se sirven comprimidos (Brotli), con caché de un año gracias a la huella en la URL.
  - Al arrancar se prepara la conexión con la base de datos, y la publicación va compilada con ReadyToRun.
  - El panel y sus fotos se sirven con `Cache-Control: no-store`.
- **Acceso al panel.**
  - Cada acceso crea un token aleatorio de 256 bits en una cookie cifrada y HttpOnly; SQL guarda solo su hash.
  - Cada petición comprueba caducidad y revocación.
  - Hay protección CSRF, bloqueo de cuenta y límites por IP, también en los formularios públicos.
- **Sin secretos en el repositorio.** La conexión SQL y el SMTP se leen de Key Vault en Azure, o del Administrador de credenciales de Windows en local. Ver [docs/CONEXION-Y-ERRORES.md](docs/CONEXION-Y-ERRORES.md).
- **Importes independientes del idioma de Windows.** Los formularios aceptan `12,50` y `12.50`, y la aplicación fija `es-ES` para fechas e importes.

## Diseño

Una identidad compartida para la web, el acceso y el panel:

- morado en tono Visual Studio, con fondos lila claros de día y berenjena de noche;
- tipografía Source Serif 4 en toda la aplicación;
- superficies agrupadas y controles segmentados al estilo Apple, adaptados a la marca del salón;
- modo día, noche o automático.

Los tokens y componentes comunes están en `wwwroot/css/tokens.css` y `componentes.css`. Criterios para nuevas pantallas en [docs/DISENO.md](docs/DISENO.md). Avisos legales en [NOTICE.md](NOTICE.md).

## Desarrollo

Requisitos:

- **SDK de .NET 10**, fijado en `global.json`. Es el mismo que usa GitHub Actions.
- **SQL Server local.** En Development, sin credencial guardada, usa `localhost`, base `PeluqueriaLuciaDb` y autenticación de Windows.

```powershell
dotnet tool restore
dotnet ef database update --project src/PeluqueriaLucia.Infrastructure --startup-project src/PeluqueriaLucia.Web
dotnet run --project src/PeluqueriaLucia.Web -- administrador
dotnet run --project src/PeluqueriaLucia.Web
```

- **`administrador`** pide usuario y contraseña en consola, sin mostrarla. Crea el usuario o restablece su contraseña revocando sus sesiones.
- **Primer acceso:** escanea el QR con Microsoft Authenticator (**Añadir cuenta → Otra cuenta**), confirma el código y guarda los diez códigos de recuperación.
- **Recuperación excepcional desde el servidor:** `dotnet run --project src/PeluqueriaLucia.Web -- recuperar-mfa`. Ver [docs/CONTENIDO-Y-MFA.md](docs/CONTENIDO-Y-MFA.md).
- **Otros comandos:** `configurar-conexion` guarda la cadena SQL ([docs/CONEXION-Y-ERRORES.md](docs/CONEXION-Y-ERRORES.md)), y el correo SMTP se configura como indica [docs/AGENDA.md](docs/AGENDA.md).
- **Cuidado con la base local:** puede tener clientes reales, y enviar un aviso desde ella escribe de verdad.

Pruebas: crean y borran bases temporales aisladas en SQL Server (otro servidor con `PELUQUERIA_PRUEBAS_SQL`). GitHub Actions solo compila, así que se pasan en local antes de cada PR:

```powershell
dotnet test tests/PeluqueriaLucia.Tests -c Release
node --test tests/PeluqueriaLucia.Tests/Web/*.test.cjs
```

Los datos del salón para la web (nombre, dirección, teléfono, mapa y comodidades) y los del titular para los textos legales (`Titular`, `Nif`, `Correo`: rellénalos si aún están vacíos) se editan en `src/PeluqueriaLucia.Web/contenido-publico.json`; los textos en inglés de las vistas, en `Publico/textos.en.json`.

### Cambios en la base de datos

1. Cambia la entidad y su configuración en `Infrastructure/Persistencia` (`Configuraciones.cs` o el archivo de su módulo, como `AgendaConfiguracion.cs`).
2. Crea la migración:

   ```powershell
   dotnet ef migrations add NombreDelCambio --project src/PeluqueriaLucia.Infrastructure --startup-project src/PeluqueriaLucia.Web --output-dir Persistencia/Migraciones
   ```

3. **Revisa el código generado.**
   - Nada de `DropTable`, `DropColumn` ni `RenameColumn` sobre datos existentes.
   - Una columna nueva obligatoria lleva valor por defecto o un `UPDATE` que la rellene. Ese `UPDATE` va dentro de `EXEC(N'…')`, para que se compile cuando las columnas nuevas ya existen.
4. Ejecuta `dotnet test`:
   - `El_modelo_coincide_con_las_migraciones` falla si se te olvida el paso 2;
   - `MigracionTests` comprueba la actualización desde la versión anterior.
5. Anótala en el CHANGELOG. Antes de fusionar en `main` se aplica en Azure SQL: si falta, `/salud` lo dice y el despliegue falla.

## Publicación en Azure

La web se publica en Azure App Service (Linux) con Azure SQL y Key Vault, detrás de Cloudflare. [`.github/workflows/azure.yml`](.github/workflows/azure.yml) hace esto:

- **En cada PR a `main`** compila toda la solución. `main` solo acepta PR con esa comprobación en verde.
- **Al fusionar**, publica con identidad federada (sin contraseñas) y comprueba en `/salud` que la base responde y tiene todas las migraciones.
- **Si el despliegue va bien**, [`release.yml`](.github/workflows/release.yml) publica la release de la versión.

Configuración, migraciones contra Azure y dominio en [docs/AZURE.md](docs/AZURE.md).

## Documentación

| Documento | Trata de |
| --- | --- |
| [AGENDA.md](docs/AGENDA.md) | Reserva pública, agenda, horarios, avisos por correo y WhatsApp, aviso al salón, cobro de citas. |
| [AZURE.md](docs/AZURE.md) | Recursos de Azure, configuración, migraciones en producción y dominio. |
| [BONOS.md](docs/BONOS.md) | Bonos de servicios: crearlos, darlos, gastarlos y su base de datos. |
| [CONEXION-Y-ERRORES.md](docs/CONEXION-Y-ERRORES.md) | Conexión SQL, credenciales de Windows, reconstrucción del catálogo y páginas de error. |
| [CONTENIDO-Y-MFA.md](docs/CONTENIDO-Y-MFA.md) | Authenticator, catálogo público y opiniones con ticket. |
| [DESPLIEGUE.md](docs/DESPLIEGUE.md) | Despliegue en un equipo propio con IIS y copias de seguridad. |
| [DISENO.md](docs/DISENO.md) | Identidad visual, componentes y movimiento. |
| [GALERIA.md](docs/GALERIA.md) | Galería de resultados y consentimiento. |
| [GASTOS.md](docs/GASTOS.md) | Gastos, tipos y su reflejo en el panel y el Excel. |
| [IDIOMA.md](docs/IDIOMA.md) | Web en dos idiomas y contenido bilingüe. |
| [IMPORTACION-BACKUP.md](docs/IMPORTACION-BACKUP.md) | Importar un backup de la versión anterior. |
| [PRODUCTOS.md](docs/PRODUCTOS.md) | Tienda, stock, costes y fotos. |
| [SEGURIDAD.md](docs/SEGURIDAD.md) | Acceso, sesiones y límites del panel. |
| [SEO.md](docs/SEO.md) | Buscadores, sitemap y alta en Search Console. |
| [SORTEOS.md](docs/SORTEOS.md) | Sorteos, premios, participantes y tablero. |
