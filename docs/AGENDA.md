# Agenda y comunicaciones

## Flujo

En `/citas` el calendario solo deja pulsar los días con alguna hora libre para el cuidado elegido (`DiasConHuecoAsync`, tres consultas para los 90 días); los cerrados, completos o fuera de plazo se atenúan, y sin día elegido se abre el primero con hueco. Las flechas de mes solo salen hacia donde haya algún día con hueco: nunca hacia meses ya pasados (`ReservaPagina.MesAnterior` y `MesSiguiente`). La fecha elegida se lee con su día de la semana y solo se cambia en el calendario. El formulario pide, por este orden, nombre o apodo, apellidos, móvil español y correo electrónico (**opcional**: sin él, los avisos van por WhatsApp), además del día, la hora y el consentimiento; ya no se elige canal. Al escribirlos, la web dice si ya hay ficha (ver «Datos personales en la reserva pública»). La disponibilidad se comprueba otra vez al guardar, bajo un bloqueo SQL compartido por todas las instancias.

**Para quién y qué cuidado.** «¿Para quién es la cita?» (Hombre, Mujer, Otro) es el sexo de la reserva: el formulario de datos ya no lo pregunta y lo envía en un campo oculto (`Formulario.Sexo`). Es obligatorio; sin elegirlo, la solicitud no sale y se avisa junto a esa pregunta. También filtra la lista: con Hombre o Mujer se ven los servicios de ese público y siempre los unisex (público «Otro»: manicura, maquillaje…); con Otro, todos. Viaja como `?para=` y los enlaces del calendario lo conservan. La lista se busca escribiendo (`select-buscable.js`, sin mayúsculas ni acentos) y, si el cuidado no está, la última fila ofrece «Preguntar por «lo escrito»». Elegir un cuidado carga su disponibilidad sin pulsar «Ver disponibilidad» y sin recargar la página (`agenda-publica.js` y `agenda-reserva.js`, ver «Reserva sin recargas»). Lo escrito viaja como `?otro=` (hasta 80 caracteres, en una sola línea) y la reserva se guarda sin servicio del catálogo, con la duración de una consulta (30 minutos) y el nombre «Consulta: lo escrito», que es lo que ve el salón en la agenda y en los avisos. Sin JavaScript se usa el desplegable de siempre y un campo de texto para la consulta.

**Cita de un cuidado del catálogo dentro del horario: el cliente la confirma en el momento.** Al enviar el formulario, la cita queda pendiente de aceptación con la hora guardada **10 minutos** (`AgendaService.MinutosParaConfirmar`) y el navegador va a su página de confirmación (`/citas/confirmar/{token}`). Allí ve el servicio, el día, la hora y a dónde irá el aviso («Te enviaremos la confirmación a …», «… al correo de tu ficha» o «… por WhatsApp al …»), y pulsa «Confirmar cita»; si no la confirma a tiempo, la hora queda libre. «Cambiar mis datos» cancela esa cita (sigue contando en el límite por IP) y le devuelve al formulario con lo que había escrito. Enviar dos veces el mismo formulario no duplica la cita: devuelve la misma con un enlace nuevo; si se volvió atrás y se cambió la hora, pide recargar.

**Consultas y horas «alargadas»: las revisa antes el salón.** Un cuidado que no está en la lista («Consulta: …») o una hora en la que el servicio acaba pasado el cierre se guardan como solicitud, que reserva provisionalmente la duración durante 24 horas, y el cliente ve «Solicitud recibida». El administrador fija la duración en `/admin/agenda`. «Preparar propuesta» crea un enlace privado y deja la cita pendiente de aceptación; todavía no está confirmada. El enlace caduca a las 24 horas o al comenzar la cita, lo que suceda primero. Un cambio de duración genera una nueva propuesta e invalida el enlace anterior. Las solicitudes y propuestas caducadas dejan de bloquear el horario.

Abrir el enlace no acepta la cita: evita confirmaciones accidentales por lectores automáticos de correo. El cliente revisa servicio, fecha, hora y duración y pulsa «Confirmar cita». El POST exige antifalsificación y comprueba vigencia y disponibilidad en una transacción. La aceptación se registra con fecha UTC, consume el token, cambia a Confirmada, une la cita a su ficha (o crea una nueva; ver «Fichas automáticas») y prepara en Comunicaciones el aviso «Tu cita queda confirmada…»: por correo si la cita trae uno válido (o, sin él, el de su ficha) y el SMTP está configurado; si no, o si la ficha prefiere WhatsApp, por WhatsApp al móvil. Si el servidor de correo **rechaza** un aviso (dirección mal escrita), se prepara el mismo mensaje por WhatsApp; si luego se reintenta el correo y sale, ese WhatsApp queda obsoleto. Ni enviar el mensaje ni marcar WhatsApp como enviado equivale a aceptar la cita.

Los enlaces contienen 256 bits aleatorios; la reserva guarda solo su hash. La cola guarda el token cifrado con Data Protection. La página no muestra nombres ni notas internas, y el correo o el móvil del aviso solo los ve el navegador que acaba de pedir la cita (TempData `cita-por-confirmar`, para corregir un correo mal escrito): un enlace reenviado no los enseña, y nunca se muestra el correo de la ficha. No admite caché ni reenvía el enlace en Referer. El dominio del enlace procede de configuración del servidor, nunca de la cabecera Host.

## Bibliotecas reutilizables y capas

- `Comunicaciones.Correo`: biblioteca de clases independiente para SMTP; contratos `IEnviadorCorreo`, `IConfiguracionSmtp`, `CorreoSaliente` y `ConfiguracionSmtp`. Utiliza MailKit con STARTTLS obligatorio o TLS directo y validación normal de certificados. No referencia otros proyectos de la solución, MVC, Entity Framework ni clases de la peluquería.
- `Comunicaciones.WhatsApp`: biblioteca de clases independiente; `IWhatsAppManual` / `WhatsAppManual` preparan un enlace seguro `https://wa.me/` con texto codificado. No conoce reservas ni base de datos, no usa una API de pago ni envía automáticamente.
- `PeluqueriaLucia.Application`: gestiona horarios, reservas, propuestas, aceptación, composición de mensajes, cola y reintentos; llama a las bibliotecas mediante interfaces.
- `PeluqueriaLucia.Infrastructure`: implementa `IRepositorioAgenda`, las transacciones SQL y los adaptadores para obtener SMTP y la URL pública del anfitrión.
- `PeluqueriaLucia.Web`: formularios, controladores y el trabajador que solicita procesar la cola. `Program.cs` solo delega en `ArranqueAplicacion`; los comandos de configuración tienen sus propias clases.

Las bibliotecas tienen sus propios TargetFramework, Nullable e ImplicitUsings. Para reutilizarlas basta copiarlas o referenciar sus proyectos, aportar `IConfiguracionSmtp` y construir `EnviadorCorreoSmtp`; `WhatsAppManual` no requiere configuración. Su configuración puede proceder del almacén de secretos de cualquier otra aplicación.

## SMTP pendiente de configurar

No se ha configurado ninguna cuenta ni se han enviado correos reales. Para guardar SMTP bajo la misma identidad Windows que ejecutará la aplicación:

```powershell
dotnet run --project src/PeluqueriaLucia.Web -- configurar-correo
```

Solicita servidor, puerto, seguridad (`StartTls` o `Tls`), usuario, contraseña oculta y remitente. Se guarda en el Administrador de credenciales de Windows, destino `PeluqueriaLucia/CorreoSmtp`, fuera de appsettings, User Secrets y Git. Configurar no conecta al proveedor ni activa el envío. Algunos proveedores necesitan contraseña de aplicación u OAuth; cuando se elija la cuenta se comprobará su método de autenticación antes de activar.

En el entorno del proceso/IIS, configurar y reiniciar:

```powershell
$env:PELUQUERIA_URL_PUBLICA='https://tu-dominio.es/'
$env:PELUQUERIA_CORREO_ACTIVO='true'
```

La URL debe ser HTTPS, de raíz, sin usuario, parámetros ni fragmentos; es necesaria tanto para correo como para WhatsApp. El panel muestra lo que falta configurar. Sin SMTP activo los correos permanecen pendientes; las propuestas ya caducadas se descartan cuando se procesa la cola. Revisa las propuestas vigentes antes de activar, porque se enviarán los correos pendientes aún válidos.

El trabajador procesa la cola cada 15 segundos. Cada mensaje se reclama transaccionalmente antes de salir, evitando que varias instancias lo envíen a la vez. `AceptadoServidor` significa aceptación SMTP, no entrega, lectura ni aceptación de la cita. Un fallo durante el envío o una caída del proceso pasa a Incierto y no se reintenta automáticamente. Los correos rechazados pueden reintentarse explícitamente desde el panel mientras la propuesta siga vigente. Revisa los casos inciertos en el proveedor antes de contactar de nuevo.

## WhatsApp manual

En Comunicaciones, «Abrir mensaje en WhatsApp» abre el teléfono del cliente con el mensaje y el enlace preparados. El equipo pulsa enviar dentro de WhatsApp y después «Ya lo he enviado en WhatsApp» en el panel. La aplicación no determina si el número tiene WhatsApp ni comprueba la entrega. Si el cliente no puede usar ese canal, el equipo debe acordar cómo contactar con él. El único cambio automático de canal es el de un correo que el servidor rechaza: se prepara el mismo aviso por WhatsApp (ver «Flujo»). No hay coste de una API integrado.

## Migración y datos anteriores

Aplicar con la aplicación parada o antes de reiniciarla con la versión nueva:

```powershell
dotnet ef database update --project src/PeluqueriaLucia.Infrastructure --startup-project src/PeluqueriaLucia.Web
```

`CorreoWhatsAppYAceptacion` añade correo, canal, hash y aceptación a las reservas; convierte `MensajesCitas` en `NotificacionesCitas`, conserva destinatarios y texto del historial anterior y marca todos sus registros Obsoleto para impedir envíos. Archiva la tabla de respuestas anterior como `ComunicacionesHistoricas`, conservando los datos sin mantener código de SMS ni endpoints del proveedor. Las migraciones históricas permanecen intactas para reconstruir la base. Antes de actualizar una base con datos, guardar una copia SQL; para revertir con datos operativos, restaurar la copia en lugar de aplicar Down, que elimina datos nuevos.

Las reservas anteriores conservan su estado y no se inventa su correo ni su aceptación. Para proponer otra duración de una reserva antigua sin correo, contactar con el cliente y registrar una nueva solicitud con sus datos completos. Las visitas, administradores, MFA, sesiones y los 42 servicios del catálogo se conservan.

## Horarios y acceso

En `/admin/agenda/horarios` se gestionan tramos y cierres. Revisar el horario inicial con el equipo antes de abrir reservas reales. Los huecos se ofrecen cada 15 minutos, con 30 minutos de antelación y hasta 90 días. Las horas son locales `Europe/Madrid`; auditoría UTC. No se permiten intervalos ambiguos por cambio de hora ni citas que atraviesen medianoche. No se cierra un día con reservas activas sin gestionarlas antes.

| Ruta | Función |
|---|---|
| GET/POST `/citas` | Solicitud pública, consentimiento, antifalsificación y límites por IP/teléfono; `?para=Hombre\|Mujer\|Otro` es para quién es la cita y `?otro=` lleva la consulta escrita |
| GET `/citas/disponibilidad` | Solo horas y duración |
| POST `/citas/cliente` | Si `telefono` y `apellido` (o `correo`) son de una sola ficha: solo `{"reconocido":true\|false}`; antifalsificación y 20 consultas por IP cada 15 minutos |
| POST `/citas/bono` | Si `telefono` **y** `correo` son los dos de una sola ficha con un bono activo: `{"quedan":N,"servicios":[{"nombre","quedan"}]}`; en cualquier otro caso, `{"quedan":0,"servicios":[]}`. Antifalsificación y 20 consultas por IP cada 15 minutos, aparte de las de `/citas/cliente` |
| GET/POST `/citas/confirmar/{token}` | Revisión y confirmación privada; GET no modifica |
| POST `/citas/confirmar/{token}/cambiar` | Cancela la cita web aún sin confirmar y vuelve al formulario |
| POST `/citas/confirmar/{token}/declinar` | «No puedo a esa hora»: el cliente rechaza la propuesta del salón; queda cancelada, con una nota que lo dice, y la hora libre |
| GET `/admin/agenda`, `/admin/agenda/avisos` | Panel protegido por sesión con MFA |
| GET `/admin/agenda/huecos?dia=&minutos=` | Horas libres (y ocupadas) de un día para una cita de esa duración, y `alargadas` (`hora`, `cierre`): las que acaban pasado el cierre; lo usa el selector de horas de Nueva cita |
| POST `/admin/agenda/gestionar` | Validación y propuesta con control de versión |
| ~~POST `/admin/agenda/whatsapp-enviado`~~ (ahora en Comunicaciones) | Registro manual del envío, sin aceptar la cita |
| POST `/admin/comunicaciones/texto` | Guarda el texto retocado de un WhatsApp aún no enviado |
| POST `/admin/comunicaciones/enviar` | Envía ahora un correo pendiente o rechazado (con el texto retocado, si se envía) |
| POST `/admin/comunicaciones/whatsapp-enviado` | Marca un WhatsApp como enviado desde el teléfono |
| POST `/admin/comunicaciones/cancelar` | No envía un aviso pendiente o rechazado (ni su copia por WhatsApp); si es la confirmación de una cita por llegar, borra la cita |
| POST `/admin/agenda/cancelar` | Cancela (o rechaza, si es una solicitud por revisar) una cita sin cobrar, con su visita abierta; con control de versión |
| POST `/admin/agenda/eliminar` | Elimina de la agenda cualquier cita sin cobrar, con su visita abierta y sus avisos, sin avisar al cliente |

Todos los botones públicos de reserva llevan a la agenda propia; la web no enlaza a plataformas de reservas externas.


## Fichas automáticas e inasistencias

El formulario exige nombre o apodo, correo y móvil. La ficha no se crea al solicitar, preparar o enviar un aviso: únicamente al aceptar el enlace mediante POST. La aceptación y la vinculación se guardan juntas en la transacción exclusiva de agenda. La coincidencia exige ambos contactos; admite mayúsculas en correo y los formatos habituales del teléfono español. Una ficha existente conserva sus datos, aunque el visitante use otro apodo.

Sin coincidencias se crea una ficha con apodo, contactos y `PendienteCompletar=true`. Aparece al principio de Clientes y en los avisos de Agenda. Editar y guardar nombre y apellidos completa la ficha. Las coincidencias parciales o ambiguas permiten aceptar la cita, pero requieren que el administrador revise los contactos y seleccione la ficha en Agenda. No se fusionan ni sobrescriben clientes automáticamente. Las citas aceptadas antes de esta migración también aparecen para vinculación manual.

Solo administración puede registrar una inasistencia después de finalizar el horario de una cita confirmada y vinculada. Se conserva referencia a cliente, cita, fecha, administrador y nota. El contador deriva de los registros activos; la restricción única evita duplicar una falta por cita. Corregir exige motivo y conserva el registro con fecha y administrador de la rectificación. No hay penalizaciones automáticas ni exposición del contador, notas o historial en las respuestas públicas. Se impide eliminar clientes con citas o visitas vinculadas.

La migración `ClientesDeAgendaYFaltas` añade columnas y tabla sin borrar datos existentes ni modificar ServiciosGenericos. Su reversión elimina estos nuevos datos: para recuperar historial debe usarse una copia SQL verificada.


## Intervalos de inicio y reconocimiento en administración

En Agenda → Horarios y días de cierre, cada tramo semanal tiene un `IntervaloMinutos` editable de 1 a 600 minutos. Las horas se ofrecen desde su apertura a ese ritmo; los horarios existentes conservan 15 minutos hasta que se cambien. El intervalo no modifica la duración de las citas ya reservadas. Administración puede fijar duraciones de 5 a 600 minutos, sin obligarlas a ser múltiplos de 15 ni del intervalo.

El motor comprueba todo el intervalo `[Inicio, Fin)`: un trabajo de 10:00 a 11:00 bloquea cualquier propuesta que se solape y permite comenzar a las 11:00 si el servicio completo cabe en horario y no hay otra reserva (o, si el servicio es más largo que el tramo entero, ver «Servicios más largos que el tramo»). Las solicitudes vigentes y las propuestas pendientes de aceptación también retienen su duración. Las horas bloqueadas aparecen como «Ocupado», sin datos personales. Un cambio de duración que choque con otra reserva se rechaza; no cancela citas ajenas automáticamente.

Nuevo cliente comienza por teléfono y correo. Su coincidencia exacta reconoce una única ficha y autocompleta nombre, apellidos, sexo y apodo. Guardar verifica ambos contactos de nuevo en el servidor y actualiza esa ficha, evitando duplicados. La consulta es un POST protegido por sesión administrativa, MFA y antifalsificación: es la única que devuelve datos de la ficha. Las de la web no rellenan nada: `/citas/cliente` solo responde sí o no, y `/citas/bono`, los servicios que le quedan de sus bonos.


## Servicios más largos que el tramo

Un servicio que no cabe en un tramo del horario ni empezando a su hora de apertura (unas mechas de 235 minutos en una mañana de 9:45 a 13:00) ya no deja el día sin huecos: se ofrecen **todas las horas de ese tramo**, al ritmo de su intervalo, y la cita se alarga pasada la hora de cierre. Sigue sin poder pisar ninguna otra cita (tampoco las de la tarde) ni pasar de medianoche. Si el servicio cabe en otro tramo del mismo día (una tarde de 4 horas), ese tramo se ofrece como siempre, solo con las horas en las que acaba dentro del horario. Son las horas «alargadas» (`DisponibilidadAgenda.Alargadas`, con el cierre que pasan).

- **En la web** salen con borde discontinuo y una nota: «el salón te confirmará si ese día puede alargar». Al elegir una hora, el simulador dice cuándo acabaría («Empieza a las 12:00 y acabaría hacia las 15:55: 175 min después del cierre (13:00)»). Con cualquier cuidado del catálogo, aunque quepa, dice a qué hora acabaría.
- **En la agenda del panel** las citas abiertas que acaban pasado el cierre del tramo en el que empiezan llevan «Pasa del cierre» y el aviso «Acaba a las 15:55, 175 min después del cierre (13:00)». En una solicitud de la web, prepararle la propuesta o confirmarla es **aceptar alargar ese día**; si ese día no se puede, se rechaza o se acorta la duración. El servidor solo exige que una cita de la web empiece dentro del horario y acabe el mismo día.
- **En Nueva cita** esas horas llevan un punto naranja y la nota de que acaban después del cierre; el salón también puede dar la cita a esas horas.

## Reserva sin recargas

En `/citas`, con JavaScript (`agenda-reserva.js`), cambiar de día o de mes, de cuidado o de fecha ya no recarga la página: se pide la página nueva por detrás y solo se cambian el calendario, la fecha y las horas; lo escrito en el formulario no se toca. La dirección se actualiza (`history.replaceState`), así que recargar enseña lo mismo. Mientras llega, el calendario y las horas se atenúan. Las horas se ponen al día solas cada minuto y al volver a la pestaña; si la hora elegida se ha ocupado, se avisa para elegir otra.

Lo escrito (nombre, apellidos, móvil, correo, para quién, día, cuidado y hora) se guarda en `sessionStorage` (`lucia-reserva-cita`): es solo de esa pestaña y se borra al cerrarla o cuando la cita queda confirmada o enviada al salón (`/citas/aceptada`, `/citas/recibida`). Si la página se recarga, o se vuelve a `/citas` desde el menú sin nada elegido o desde «Cambiar mis datos», todo vuelve; lo que trae la página (al volver con errores del envío) manda sobre lo guardado. El consentimiento no se guarda. Sin JavaScript, o si la petición falla, se navega como antes.

En toda la app, la rueda del ratón sobre una lista abierta (los desplegables con buscador, el calendario de fechas) la desplaza a ella y no a la página: el scroll suave de la web pública (Lenis) respeta el scroll propio de esos elementos (`allowNestedScroll` y `data-lenis-prevent`) y al llegar al final de la lista no pasa a la página (`overscroll-behavior: contain`).

## Datos personales en la reserva pública

El formulario exige nombre o apodo, apellidos, móvil y sexo (Mujer, Hombre u Otro); el correo es opcional. Apellidos y sexo se conservan en la solicitud y se copian a una nueva ficha pendiente de revisar únicamente después de aceptar la cita. No sobrescriben fichas existentes.

Conocer un teléfono o un correo no autoriza a consultar datos de clientes. Mientras se escriben los datos, `reconocer-cliente.js` pregunta (`POST /citas/cliente`, al parar de escribir o al salir del campo) en cuanto hay un móvil válido y los apellidos o el correo: el servidor (`ClientesAgendaService.ReconocerAsync`) responde **solo sí o no**, y sí únicamente cuando el móvil y los apellidos (sin distinguir mayúsculas, tildes ni espacios) o el móvil y el correo son de **una sola** ficha. La web lo dice en una línea («Ya eres cliente del salón: guardaremos la cita en tu ficha» o «No te encontramos con estos datos: si es tu primera cita, crearemos tu ficha al confirmarla»), sin rellenar ni enseñar nada de la ficha. Un caso dudoso (varias fichas con ese móvil, o coincide el móvil pero no los apellidos ni el correo) responde lo mismo que si no hubiera ficha, y al confirmar la cita queda pendiente de vincular en el panel. La comprobación tiene su propio límite (20 por IP cada 15 minutos), exige antifalsificación y no admite caché. Los datos de la ficha (nombre, correo, preferencia de aviso) solo se usan en el servidor: la ficha recibe la cita al confirmarla y, si la cita no trae correo, el aviso va al correo de la ficha sin mostrarlo.

Con el móvil **y** el correo, el mismo script pregunta además por sus bonos (`POST /citas/bono`, `BonosService.PorGastarDeContactoAsync`) y enseña cuántos servicios le quedan y cuáles. Los dos datos tienen que ser de la misma ficha, y de una sola. Si falta uno, no coinciden, no hay ficha o no le queda ningún bono, la respuesta es siempre la misma, vacía, y la web no enseña nada: así no se puede saber cuál de los dos datos existe. No devuelve el nombre del cliente, el del bono, precios ni fechas. Quien conozca los dos datos de un cliente sí puede ver qué servicios le quedan; por eso exige los dos y tiene su propio límite (20 por IP cada 15 minutos), con antifalsificación y sin caché.

Desde diciembre de 2026 ya no hay código por correo para autocompletar: `VerificacionContactoService`, sus rutas `/citas/contacto/*` y `contacto-publico.js` se han quitado. La entidad `VerificacionContacto` y su tabla se conservan sin uso para no borrar datos de producción; no hace falta migración.

La migración DatosClienteYVerificacionPublica amplía Nombre sin recortar datos y añade Apellido, Sexo y VerificacionesContacto. Las reservas históricas conservan su información anterior y las columnas nuevas vacías; se completan desde administración, sin inventar datos personales.


## Citas del salón, bloqueos y confirmación directa

**Nueva cita** (`/admin/agenda/nueva`) anota las citas dadas por teléfono o en persona. Se busca la ficha por nombre, teléfono o correo; si no tiene ficha basta con un nombre y, opcionalmente, un teléfono (se admiten fijos). Nace confirmada y se marca «Dada en el salón»; el aviso al cliente sigue la preferencia de su ficha (ver «Preferencia de aviso del cliente»). Al elegir el servicio su duración se escribe sola en «Duración» (se puede ajustar; sin servicio vale 30 minutos). La hora **solo se elige entre las libres**: el selector muestra, por mañana y tarde, las horas de inicio del horario de apertura en las que cabe esa duración sin solaparse con otra cita, desde ahora en adelante; las que pisan otra cita salen tachadas y no se pueden elegir. Al cambiar el día, el servicio o la duración, `nueva-cita.js` pide las horas otra vez a `GET /admin/agenda/huecos?dia=AAAA-MM-DD&minutos=N` y avisa si la hora que estaba elegida ya no cabe. El servidor repite la comprobación al guardar («Elige una de las horas libres de ese día.»), así que no se puede anotar una hora fuera del horario ni en un día cerrado o pasado. Las horas extra fuera del horario, si alguna vez hacen falta, se abren ampliando el horario de ese día en **Horarios**.

**Bloquear tiempo** reserva un rato sin cliente (descanso, médico, formación). Su hora se escribe libremente, porque no es una cita, pero tampoco puede solaparse con otra. La web deja de ofrecer esas horas; «Quitar bloqueo» las libera.

En una solicitud de la web, **Confirmar ya (acordada por teléfono)** confirma la cita sin esperar al enlace de aceptación, una vez validado el teléfono. Crea o vincula la ficha igual que la aceptación y deja en Comunicaciones un aviso informativo sin enlace. También sirve para reservas antiguas sin correo.

Las citas confirmadas o completadas con ficha **ya son su visita**: se cobran desde la agenda sin registrarla aparte (ver «Cobrar una cita»).

La migración `OrigenDeLasCitas` añade la columna `Origen` a `ReservasCitas` (0 web, 1 salón, 2 bloqueo). Las reservas existentes quedan como web. No borra ni modifica datos.

## Cobrar una cita

**Completar es cobrar.** Una cita confirmada muestra en la agenda **Completar y cobrar** (ya no hay un «Completar» que la cierre sin cobrar; el servidor también lo rechaza). El botón crea en el servidor la visita de la cita, con su servicio a su precio del catálogo, la deja enlazada (`ServiciosClientes.ReservaId`) y lleva directamente a ella para cobrarla. La cita sigue confirmada hasta que se cobra; al cobrar queda **completada** y la agenda la muestra como «Completada y cobrada». A partir del primer paso el botón dice **Cobrar · importe** y lleva a esa misma visita; cobrada, **Cobrada · importe**, que lleva al ticket. Una cita solo tiene una visita (índice único). Las citas que se completaron antes sin cobrar muestran **Cobrar**.

- Si el cliente ya tenía ese día una visita registrada aparte (en **Nueva visita**), se enlaza esa en lugar de crear otra, así no se cobra dos veces. Si estaba cobrada, la cita pasa a completada.
- Si la cita no tiene un servicio del catálogo con precio (una consulta, un servicio archivado o con el precio por definir), la visita empieza vacía, con *Añadir un servicio* abierto y el servicio de la cita elegido.
- En **Visitas**, la vista de un día lista arriba las **Citas por cobrar**: las confirmadas o completadas de ese día que aún no tienen visita, con el mismo botón.
- Cancelar la cita, marcarla como falta o eliminarla quita también la visita que se abrió para cobrarla, en el mismo paso, con los bonos que vendía (`RetiradaVisitas`). Solo lo impide que ya esté cobrada o que uno de esos bonos se haya gastado en otra visita.
- Una cita dada en el salón sin ficha (solo nombre y, quizá, teléfono) recibe una al cobrarla: la única ficha con ese teléfono o, si no la hay, una nueva **por completar** con su nombre, como las que crea la web (aparece en «fichas pendientes de completar»). Las solicitudes de la web con varias fichas parecidas se vinculan antes a mano.

## La visita hasta cobrarla

La pantalla de una visita pendiente es un único formulario:

- Cada **servicio** y cada **producto vendido** tiene su **precio en un campo**, que se puede cambiar hasta el momento de cobrar (el total y el botón «Cobrar» se actualizan al escribir). Lo usado en el servicio va a 0,00 € y no tiene precio.
- **Añadir un servicio** (con el precio del catálogo propuesto, que se puede cambiar) y **Añadir un producto** (venta o usado en el servicio; ver [PRODUCTOS.md](PRODUCTOS.md)). Cada línea se puede quitar; la visita no puede quedarse vacía (si sobra, se elimina).
- Cualquier botón (añadir, quitar, *Guardar los precios sin cobrar* o **Cobrar**) guarda antes los precios escritos, así no se pierden al añadir algo. Enter en un precio los guarda. Si algún precio no vale, no se cambia ninguno y se dice cuál.
- Una visita cobrada ya no cambia.

## Dualidad de servicio

Algunos servicios dejan tiempo libre mientras se hacen (un tinte que actúa, una mascarilla en reposo). En **Catálogo → Editar servicio**, la casilla **Dualidad de servicio** (solo en el panel; la web pública no la muestra ni la cambia) permite dar otras citas a la misma hora:

- Una cita de un servicio con dualidad **no ocupa la agenda**: otras citas pueden coincidir con ella, y ella puede darse a la hora de otras. Dos citas sin dualidad siguen sin poder solaparse.
- El **tiempo bloqueado ocupa siempre**: ni las citas con dualidad pueden caer en un bloqueo, ni se puede bloquear un rato que tenga citas (con o sin dualidad). Cerrar un día también exige que no tenga ninguna.
- Las horas libres de **Nueva cita** y de la reserva web tienen en cuenta el servicio elegido (`GET /admin/agenda/huecos?…&servicioId=N`); al elegir uno con dualidad lo indica («· dualidad» y un aviso).
- La cita guarda si es dual (`ReservasCitas.Dualidad`) y la agenda la marca con la etiqueta **Dualidad**. Al cambiar la casilla del servicio, cambian también sus citas que aún no han terminado (pendientes o confirmadas); las pasadas conservan cómo se dieron.

La migración `DualidadDeServicios` añade la columna `Dualidad` (`bit`, por defecto 0) a `ServiciosGenericos` y a `ReservasCitas`: nada cambia hasta que se marque un servicio.

## Preferencia de aviso del cliente

Cada ficha de **Clientes** tiene **Avisos de sus citas**: *Sin preferencia*, *Correo* (necesita email) o *WhatsApp* (necesita móvil). Se ve en la ficha y en el listado.

- **Con preferencia, los avisos de sus citas van siempre por ese canal**, se den en el salón o se pidan en la web:
  - **Web**: si quien pide la cita es una ficha reconocida sin dudas (la única con ese móvil, y coincide en los apellidos o el correo), la cita se guarda con su canal preferido aunque deje correo. La propuesta, la confirmación y la cancelación usan la preferencia de la ficha vinculada al gestionarla.
  - **Panel**: en **Nueva cita**, con una ficha con preferencia se ve «Se le avisará por WhatsApp/correo, como indica su ficha» y no se elige nada; al guardar se crea el aviso de confirmación por ese canal.
- **Sin preferencia**: en la web, por correo si lo deja y por WhatsApp si no; en Nueva cita, se elige a mano *Sin aviso*, *Correo* o *WhatsApp* (solo los canales de los que la ficha tiene el dato; sin ficha, WhatsApp necesita un móvil).
- Si una cita del salón se avisó al darla y después se cancela, se avisa también de la cancelación por el mismo canal y el aviso de confirmación que no había salido queda obsoleto. Si la cita ya ha pasado, no se avisa a nadie.
- Los avisos quedan en **Comunicaciones**: el correo se envía desde allí (o solo, con el envío automático) y WhatsApp con su enlace, como el resto.

La migración `VisitasDeCitasYProductosDelServicio` añade a `ServiciosClientes` la columna `ReservaId` (la cita que se cobra con la visita; admite nulos, índice único filtrado y clave ajena con `ON DELETE SET NULL`, así que borrar una cita de la agenda conserva su visita) y a `ProductosVisitas` la columna `Uso` (ver [PRODUCTOS.md](PRODUCTOS.md)). No borra ni modifica datos.

La migración `PreferenciaDeAviso` añade a `Clientes` la columna `CanalPreferido` (`int` que admite nulos: 0 correo, 1 WhatsApp; la restricción `CK_Clientes_CanalPreferido` no admite otros valores). Todas las fichas empiezan sin preferencia.

**En el móvil** (hasta 800 px, `agenda.css`, «Reserva en el móvil») el calendario es una vista propia, con el mismo HTML:

- Días redondos: con fondo los que se pueden pulsar, solo el número los que no, con un aro hoy y rellenos los elegidos.
- Las semanas ya pasadas no ocupan sitio (`ReservaPagina.EsDeSemanaPasada`) y la última se completa con los primeros días del mes siguiente (`DiasQueCompletanElMes`), que también se pueden pulsar.
- Se cambia de mes con las flechas o deslizando el dedo sobre los días (`calendario-deslizar.js`, `[data-deslizar-mes]` y `[data-mes]`, el mismo en el panel). Un gesto que empieza en el borde de la pantalla se deja al navegador (volver atrás).
- Al pulsar un día, si sus horas quedan fuera de la vista, la página baja hasta ellas. Las horas van en columnas iguales, separadas en mañana y tarde (desde las 14:00).

## Calendario del panel y Comunicaciones

`/admin/agenda` es un calendario mensual: cada día muestra cuántas citas tiene (abiertas, completadas, canceladas y bloqueos) y los días de cierre. Al pulsar un día se ven sus citas a la derecha, con el filtro **Abiertas · Canceladas · Completadas · Todas** (`?dia=AAAA-MM-DD&estado=…`), cada uno con el número de citas de ese día que enseña (`AgendaCalendario.Coincide` decide las dos cosas: un bloqueo vigente va con las abiertas y uno quitado, con las canceladas). Las solicitudes pendientes de otros días se listan debajo.

En el móvil los días van sin recuadro y en filas iguales: bajo el número, cuántas citas hay del primer estado que tenga (abiertas, completadas, canceladas o bloqueos, por ese orden) y un punto de color por cada uno de los demás (igual en un portátil pequeño, con el calendario estrecho al lado de las citas). Se cambia de mes con las flechas o deslizando el dedo; cambiar de día o de filtro conserva la posición de la página. Un día de cierre lo dice junto a su fecha, con el motivo.

Cada cita es una tarjeta compacta: la hora a la izquierda (arriba, en una línea, cuando la columna es estrecha: junto al calendario o en el móvil); arriba, quién, el servicio con su duración y la acción principal, **Completar y cobrar**; debajo, el teléfono, el correo y el canal de una cita de la web y el enlace a la ficha con sus faltas; después, etiquetas del estado y de lo que conviene saber (dada en el salón, dualidad, pasa del cierre, ficha incompleta…). Una franja a la izquierda lleva el color del estado (`AgendaCalendario.Tinte`): naranja la solicitud, azul la propuesta, verde la confirmada, morado la completada, rojo la cancelada y gris el bloqueo o la caducada. Lo que se usa menos (duración, nota, confirmar, falta de asistencia, eliminar) va plegado en **Gestionar**; una solicitud de la web por revisar sale ya abierta. Los botones son pequeños, a la medida del texto.

**Cancelar o borrar.** Mientras una cita no esté cobrada, se quita desde donde se vea, siempre con una pregunta que dice de quién es, qué se quita con ella y si se avisará al cliente (`_CancelarCita.cshtml` y `CancelarCitaModelo`):

- **Cancelar cita** (o **Rechazar** una solicitud, o **Quitar bloqueo**), a la vista en su tarjeta, en *Citas por cobrar* de **Visitas** y en el detalle de su visita. Queda en *Canceladas*; si el cliente cuenta con venir, su aviso se prepara en Comunicaciones.
- **Eliminar**: la borra sin avisar a nadie. En una cita abierta está en *Gestionar*, para pruebas y errores; en una cerrada, en su tarjeta. Con una falta registrada se conserva como historial.
- Una **visita sin cobrar** se borra con la papelera de su fila, en **Visitas** y en la ficha del cliente, o en su detalle. Si venía de una cita, la cita sigue en la agenda.

`/admin/comunicaciones` reúne los avisos a clientes, fuera de la agenda: **Pendientes · Enviados · Todos**. Arriba, un buscador filtra mientras se escribe por destinatario o texto del aviso (`?q=`), sin distinguir mayúsculas ni acentos; los tres filtros conservan la búsqueda. Cada aviso pendiente se muestra con su texto en un cuadro editable:

- **Correo:** «Enviar correo» lo manda en ese momento con el texto que haya en el cuadro (el enlace de aceptación se añade solo, al final, y no se edita). Los correos **no salen solos**: esperan a esta revisión. Si se prefiere el envío automático de antes, se activa con `PELUQUERIA_CORREO_AUTOMATICO=true` y la cola los manda cada 15 segundos.
- **WhatsApp:** «Guardar texto» actualiza el mensaje y el botón «Abrir en WhatsApp» lo lleva al teléfono; después, «Ya lo he enviado en WhatsApp».
- **Cancelar el envío** (a la derecha, en rojo), en el correo y en el WhatsApp, pregunta antes en un modal qué va a pasar:
  - si el aviso es la confirmación (o la propuesta) de una cita que aún no ha llegado, el modal avisa de que se borra la cita, porque el cliente no sabría que la tiene. Al aceptar, la cita se borra con sus avisos al cliente y al salón, y su hora queda libre; una visita ya registrada desde ella se conserva;
  - si la cita ya está cancelada o ya ha pasado, solo se descarta el aviso (queda «Obsoleto») y la cita se queda como estaba;
  - en los dos casos tampoco sale la copia por WhatsApp de un correo rechazado.
- Un correo rechazado por el servidor queda editable para reenviarlo. Un envío incierto no se repite desde la app.

## Plantilla de los avisos

Los avisos hablan en nombre de la peluquería, no «del equipo»: «Tu cita en Lucía Peluquería Ecológica queda confirmada el viernes 16 de octubre a las 15:00, para…», con los teléfonos de **Contacto de la web** para cambios («llámanos al 659 306 659 o al 985 757 692»), también en WhatsApp. Una solicitud sin servicio se guarda como «Consulta en la peluquería».

El correo usa `PlantillaCorreoCita` (HTML de correo con tablas y estilos en línea, que respetan Gmail, Outlook y Apple Mail): cabecera morada con el logo incrustado (`cid:`, se ve aunque el lector bloquee imágenes externas), el texto revisado en Comunicaciones, una ficha con día, hora, servicio y dirección (con enlace al mapa), el botón que corresponda («Revisar y aceptar mi cita» en una propuesta; si se ha cancelado o rechazado, «Llamar al…» y, debajo, «o» y un botón de contorno **Solicita otra cita** que lleva a `/citas` de la web; sin teléfono, ese pasa a ser el principal), los teléfonos para cambios y un pie con los datos del salón. El asunto cambia con el tipo de aviso: «Tu cita en Lucía Peluquería Ecológica está confirmada», «Tu propuesta de cita en…», «Sobre tu solicitud de cita en…». Va también en texto plano, con el enlace y el contacto al final. Nombre, dirección y mapa salen de `contenido-publico.json`; el logo, de `wwwroot/Img/Icono.jpg`.

## Confirmación de citas: aviso al salón

En el panel principal (`/admin`), la tarjeta **Avisos por correo** tiene el check **«Confirmación de citas»**. Marcado, cada vez que un **cliente confirma su cita en la web** (la pide y la confirma en el momento, o acepta la propuesta que le ha enviado el salón) llega un correo al salón con todo lo necesario para prepararla:

- **Quién:** nombre y apellidos, para quién es la cita (hombre, mujer u otro), su ficha (nueva y por completar, ya existente con sus visitas y faltas, o por revisar si se parece a otra), móvil (enlace para llamar) y correo, si lo dejó.
- **Cuándo:** día, hora de inicio y de fin con la duración, y cuándo la pidió.
- **Qué cuidado:** el servicio, su precio en la web y si admite dualidad; por dónde se avisa al cliente (por correo o por WhatsApp desde Comunicaciones).
- Un botón **«Ver la cita en la agenda»** abre `/admin/agenda?dia=…` (necesita `PELUQUERIA_URL_PUBLICA`).

Las citas que el propio salón crea o confirma desde el panel («Confirmar ya») no se avisan: ya las conoce.

- **Correo de destino:** se edita en la misma tarjeta y solo se ve con el check marcado. Se usa `Negocio__CorreoAvisos` hasta que se guarda una preferencia en el panel. Si falta un destino válido, los avisos empiezan desactivados. Al quitar el check, el correo se conserva para cuando se vuelva a marcar, y los avisos que aún no hubieran salido se retiran. Al cambiar el correo, los pendientes van al nuevo.
- **Envío:** no pasa por Comunicaciones ni espera revisión. La misma cola de correo que los avisos a clientes (`EnvioCorreosCitas`, cada 15 segundos con `PELUQUERIA_CORREO_ACTIVO=true` y SMTP configurado) lo envía en cuanto puede; no depende de `PELUQUERIA_CORREO_AUTOMATICO`. Se compone al enviarlo, con los datos que la cita tenga entonces. Si para entonces la cita se ha cancelado o ya ha empezado, no se envía. Un rechazo queda como error y un envío incierto no se repite, para no duplicarlo. La tarjeta muestra el último envío (o su error) y cuántos esperan.
- **Datos:** tablas `AjustesAvisoConfirmaciones` (una fila, `Id = 1`; sin fila vale lo de por defecto) y `AvisosSalon` (la cola, con borrado en cascada al eliminar la cita), creadas por la migración aditiva `AvisosDeConfirmacionAlSalon`. Código: `AvisosSalonService` (aplicación), `PlantillaCorreoCita.ComponerAvisoSalon` (la misma imagen que los avisos a clientes) y `PanelController.Confirmaciones`.

## Correo con Gmail en producción y en desarrollo

Una cuenta de envío de ejemplo es `salon@example.test`. Gmail no admite la contraseña normal desde aplicaciones: hace falta una **contraseña de aplicación**, y para eso la cuenta necesita la verificación en dos pasos (https://myaccount.google.com/security, con el móvil del salón).

Hay **dos contraseñas de aplicación**, creadas en https://myaccount.google.com/apppasswords: `Peluqueria Prod` para la Web App y `Peluqueria Dev` para el PC de desarrollo. Así se puede revocar una sin romper la otra, y la de producción nunca está en un PC. Google enseña cada una una sola vez, en bloques de cuatro letras; los espacios no forman parte de ella.

**Producción.** Se hace desde tu PC, no en el servidor: en una terminal, en la carpeta del proyecto y con la sesión de Azure abierta (`az login`), ejecuta el script. No depende de publicar: la versión que esté en la Web App ya lee el secreto de Key Vault, así que el correo funciona en cuanto termina. El script pide la contraseña `Peluqueria Prod` oculta (Enter la deja vacía y conserva la que ya está en Key Vault, para rehacer el resto del secreto sin crear otra), la guarda en Key Vault (secreto `correo-smtp`), comprueba que se ha guardado tal cual, desactiva las versiones anteriores y reinicia la Web App, porque las referencias a Key Vault se guardan en caché. El JSON va en ASCII puro, con las tildes escapadas (`í`): la CLI de Azure lee el fichero con la codificación de Windows y, en UTF-8, el remitente llegaba como «LucÃ­a PeluquerÃ­a EcolÃ³gica».

```powershell
powershell -ExecutionPolicy Bypass -File scripts/actualizar-correo-azure.ps1 -Almacen kv-salon-ejemplo -Grupo rg-salon-ejemplo -WebApp app-salon-ejemplo -Cuenta salon@example.test
```

La Web App lee el secreto con su identidad (rol *Key Vault Secrets User*) a través de estas variables de entorno, que ya están puestas:

| Nombre | Valor |
|---|---|
| `PELUQUERIA_CORREO_SMTP` | `@Microsoft.KeyVault(SecretUri=https://kv-salon-ejemplo.vault.azure.net/secrets/correo-smtp/)` |
| `PELUQUERIA_CORREO_ACTIVO` | `true` |

**Desarrollo.** Con la depuración parada (el comando compila en `bin\Debug`), guarda `Peluqueria Dev` en el almacén de credenciales de Windows, cifrada para tu usuario y fuera del repositorio:

```powershell
dotnet run --project src/PeluqueriaLucia.Web -- configurar-correo
```

Respuestas: `smtp.gmail.com`, `587`, `StartTls`, `salon@example.test`, la contraseña (oculta, con o sin espacios) y otra vez `salon@example.test`. Los perfiles `http` y `https` de `launchSettings.json` ya activan el correo (`PELUQUERIA_CORREO_ACTIVO=true`) y dan una URL pública para los enlaces de aceptación (`PELUQUERIA_URL_PUBLICA=https://localhost:7178/`, que solo responde con el perfil `https`). Sin la credencial guardada no se envía nada. **Cuidado:** la base local tiene clientes reales y «Enviar correo» les escribe de verdad; prueba solo con avisos dirigidos a tu propio correo. Las pruebas automáticas sustituyen el envío por uno falso.

**Comprobar.** Gestiona una cita de prueba con tu propio correo, ve a **Comunicaciones** y pulsa «Enviar correo». Si el panel dice «El servidor de correo ha rechazado el envío», Gmail no acepta la contraseña (revocada, mal copiada o sin verificación en dos pasos): crea otra y repite el paso del entorno afectado.

Límites de Gmail: unos 500 correos al día por cuenta, de sobra para el salón. Cambiar la contraseña de la cuenta de Google revoca todas las contraseñas de aplicación: después hay que crear y guardar las dos de nuevo.
