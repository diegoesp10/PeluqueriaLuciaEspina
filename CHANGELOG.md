# Cambios

Todo lo que cambia en la aplicación, versión a versión. Sigue [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/)
y las versiones, [versionado semántico](https://semver.org/lang/es/): **X.Y.Z**.

- **Z** (1.0.**1**): corrección de errores, sin nada nuevo.
- **Y** (1.**1**.0): algo nuevo o un cambio en cómo se usa, compatible con lo anterior.
- **X** (**2**.0.0): un cambio grande que obliga a cambiar la forma de trabajar o los datos existentes.

Cómo se anota (más detalle en el README, «Versiones y cambios»):

1. Cada bug corregido o cambio que se hace en `develop` se apunta en **Sin publicar**, en su apartado: *Añadido*,
   *Cambiado*, *Corregido*, *Eliminado* o *Seguridad*. Una línea por cambio, contada para quien usa la aplicación,
   y si hay migración, se dice.
2. Para publicar, **Sin publicar** pasa a ser `## [X.Y.Z] - AAAA-MM-DD`, se deja otra vez vacía arriba y se sube
   `<Version>` en `Directory.Build.props` a esa misma X.Y.Z.
3. Al fusionar la PR en `main` y publicarse en Azure, GitHub crea la release vX.Y.Z con estas notas.

## [Sin publicar]

### Añadido

- Página de mantenimiento con el estilo del salón mientras la web no responde (por ejemplo, durante una publicación),
  en lugar del «502» de Cloudflare. Se recarga sola cuando la web vuelve y ofrece llamar al salón. La sirve un Worker
  gratuito de Cloudflare que no depende de esta versión: ver `infra/cloudflare/README.md`.
- Bonos al generar la visita: al elegir el cliente en «Nueva visita», o al abrir una visita pendiente (también la de una
  cita), salen sus bonos activos con los servicios que le quedan y «Descontar», que lo deja a 0,00 €. Sin migración.
- Bonos en la reserva web, en español e inglés: con el móvil **y** el correo de su ficha, el cliente ve que tiene un bono
  activo, cuántos servicios le quedan y cuáles. Con uno solo de los dos datos no sale nada. La política de privacidad lo
  explica. Sin migración.
- Propuesta de cita del salón: el cliente puede responder «No puedo a esa hora» desde su enlace; la hora queda libre y la
  cita, en «Canceladas» con una nota que lo explica. En español e inglés. Sin migración.
- Pestaña «Tickets» en «Visitas»: los tickets de las visitas cobradas del día, mes, año o de siempre, con «Descargar PDF»
  para llevárselos todos en un archivo (hojas A4, a tres por fila) y un botón en cada línea para descargar uno solo. No
  llevan el código de opinión del cliente. Sin migración.

### Cambiado

- Cancelar es más fácil: cualquier cita sin cobrar se cancela con un botón a la vista en la agenda, en «Citas por cobrar»
  y en su visita, también si ya tenía la visita abierta, que se quita en el mismo paso (antes había que eliminarla primero).
  La pregunta dice de quién es, qué se quita y si se avisará al cliente; si la cita ya ha pasado, no se le avisa. Sin migración.
- Borrar también: una cita sin cobrar se puede eliminar de la agenda sin cancelarla antes, y una visita sin cobrar, con la
  papelera de su fila en «Visitas» y en la ficha del cliente. Sin migración.
- Galería: los trabajos se recorren con el scroll, uno a uno, hacia delante y hacia atrás, con el antes y el después
  pasando a la vez; pestañas «Todos» y «Antes y después», y una tira de miniaturas para ir a cualquiera. Sin migración.
- Las fotos de la galería, los sorteos, las opiniones y el panel se abren en una ventana dentro de la web, con flechas y
  miniaturas, en lugar de solas sobre un fondo negro. Sin migración.
- Reserva de cita: «Día de tu cita» dice el día de la semana y solo se cambia en el calendario; las flechas de mes solo
  salen si hay días con hueco en esa dirección, y la aceptación de la privacidad reúne todo lo que se leía bajo el botón.
  Sin migración.
- La cabecera de la web se queda siempre arriba al bajar, en todas las páginas y tamaños de pantalla. Sin migración.
- Cobro: si no hay nada que cobrar en efectivo (todo se paga con un bono), ya no sale la calculadora del cambio. Sin migración.
- Reserva de cita en el móvil: calendario nuevo, con días redondos y más claros, sin las semanas ya pasadas; se cambia de
  mes también deslizando el dedo. Al pulsar un día, la página baja hasta sus horas, que salen en columnas iguales
  separadas en mañana y tarde. Sin migración.
- Agenda del panel en el móvil: calendario más compacto, con filas iguales, cuántas citas hay cada día y puntos de color
  para los demás estados; se cambia de mes también deslizando. Los botones de arriba van de dos en dos y los filtros del
  día, en una fila, así que las citas quedan mucho más a mano. En todas las pantallas, un día de cierre dice su motivo. Sin migración.
- Las páginas de la web se funden unas con otras al navegar, como ya hacía el panel. Sin migración.

### Corregido

- Reserva de cita: en pantallas grandes, la lista del buscador de servicios salía en dos columnas estrechas y partía los
  nombres a mitad de palabra; ahora es una lista de una columna bajo el campo, con su ancho, también en el móvil (solo
  se abre hacia arriba si debajo no caben unas cuatro opciones). El buscador dice «Busca tu servicio» y, al pasar el ratón,
  muestra la mano como un desplegable (al escribir, el cursor de texto). Al elegir «Consultar en la peluquería», el
  campo la muestra escrita y la lista la marca, como cualquier otro servicio (se sigue enviando sin servicio); desde
  1400 px de ancho la columna del buscador es algo más ancha para que se lea entera y, si un nombre no cabe, acaba en
  «…». Sin migración.
- Agenda del panel: los días del calendario se montaban unos sobre otros en pantallas medianas. Sin migración.
- En el iPhone, al bajar, el contenido de la página asomaba por encima de la cabecera, detrás de la hora y la batería.
  Ahora la barra de arriba lo tapa entero, en la web y en el panel. Sin migración.
- Agenda del panel: al cambiar de día, de mes o de filtro, la página ya no vuelve arriba del todo. Sin migración.
- Agenda del panel en ordenador y tableta: los contadores de un día con varios estados ya no se salen de su casilla. Si el
  calendario es muy estrecho, sale el primero con su número y los demás como puntos de color. Sin migración.
- Al salir de la galería a otra página, el navegador cancelaba la transición y dejaba un error en la consola
  («ViewTransition opt-in disabled»). Sin migración.

<!--
### Añadido
### Cambiado
### Corregido
### Eliminado
### Seguridad
-->

## [1.0.1] - 2026-12-16

### Cambiado

- Todas las fotos (catálogo, opiniones, productos, sorteos y galería) eligen su carpeta con la misma regla. En Azure van solas a `/home/data/…`, así que la Web App ya no necesita `Imagenes__Carpeta`, `FotosResenas__Carpeta` ni `FotosProductos__Carpeta`: se pueden quitar **después** de publicar esta versión. Fuera de desarrollo, el arranque avisa en el log si alguna carpeta de fotos queda dentro del sitio publicado. Sin migración.

## [1.0.0] - 2026-12-15

Primera versión numerada. Recoge todo lo que hace la aplicación hasta hoy; a partir de aquí, cada versión anota solo lo que cambia.

### Añadido

**Web pública** (español en `/` e inglés en `/en/…`)

- Presentación del salón con logo, fachada, contacto y mapa; servicios y precios publicados desde el catálogo (`/servicios`).
- **Reserva de citas** (`/citas`): el calendario solo deja pulsar los días con alguna hora libre y las horas ocupadas salen tachadas, sin poder elegirlas. Pide nombre, apellidos, móvil y, si se quiere, correo; dice al momento si ya eres cliente (solo sí o no). Un servicio del catálogo dentro del horario se **confirma en el momento** y su hora se guarda diez minutos; una consulta o una cita que pasa del cierre la revisa antes el salón. La confirmación llega por correo o, sin él, por WhatsApp.
- **Galería de resultados** (`/galeria`): fotos de trabajos publicadas con el consentimiento de la clienta y sin ningún dato suyo.
- **Opiniones** (`/opiniones`) con estrellas y fotos, verificadas con el código de un ticket cobrado y moderadas desde el panel.
- **Sorteos** (`/sorteos`): anuncio flotante y página del sorteo con sus premios, cómo participar y un tablero con los números.
- Privacidad y términos (`/privacidad`, `/terminos`), `robots.txt`, `sitemap.xml` en los dos idiomas y datos estructurados para los buscadores.

**Panel de gestión** (`/admin`, contraseña y Authenticator obligatorios)

- **Panel principal**: lo facturado, cobrado y pendiente de hoy, gastos del día y del mes por tipo, productos por reponer, actividad de la web y el check **«Confirmación de citas»**, que envía al correo que se elija (configurable en el servidor o en el panel) cada cita que un cliente confirma en la web: quién, cuándo y qué cuidado.
- **Agenda**: calendario mensual con las citas de cada día en tarjetas compactas con el color de su estado y el número de citas de cada filtro, solicitudes de la web, horarios por tramos con su intervalo, días de cierre, citas dadas en el salón y bloqueos, confirmación directa, servicios más largos que el tramo, dualidad de servicio, faltas de asistencia y fichas que se vinculan al confirmar.
- **Comunicaciones**: avisos a clientes por correo (con plantilla del salón) o WhatsApp manual, que se revisan antes de enviarlos o se cancelan; un correo rechazado pasa solo a WhatsApp. Cancelar la confirmación de una cita por llegar la borra de la agenda, tras avisarlo en un modal. Si una solicitud no se confirma, el correo ofrece llamar o solicitar otra cita en la web.
- **Visitas y cobros**: por día, mes, año o histórico; cobro en efectivo, tarjeta o mixto con calculadora del cambio; las citas confirmadas se cobran desde la agenda; precios editables hasta cobrar.
- **Ticket** de caja (factura simplificada) en el navegador o directo a la impresora térmica por WebUSB.
- **Gastos** con tipos editables, en el panel, en el listado de visitas y en el Excel.
- **Exportación a Excel** del periodo: resumen, visitas, productos vendidos y gastos.
- **Clientes** con buscador, ficha, historial, total gastado, preferencia de aviso (correo o WhatsApp), sus bonos y sus fotos de la galería.
- **Bonos**: paquetes de servicios del catálogo (5 cortes, 3 tintes y 3 cortes…), con huecos que se pueden elegir después. Se dan desde la ficha del cliente al precio sugerido (lo que costarían por separado) o a otro, se cobran con su visita y se gastan pagando con ellos los servicios de cada visita, sin pasarse de lo incluido. La ficha, la lista de clientes (con el filtro «Con bono»), la agenda y la visita muestran lo que le queda de cada servicio.
- **Catálogo** de servicios con fotos, duración, publicación en la web y textos en español e inglés.
- **Productos de la tienda**: referencia, código de barras, categorías, fotos, stock con historial de movimientos, coste de compra con su historial y venta o uso en las visitas.
- **Galería**: trabajos con fotos de antes, después y resultado, consentimiento y publicación en la web.
- **Sorteos**: lote de premios (servicios, productos y productos de sorteo), participantes con número, ganador al azar o elegido, ruleta, aviso al ganador, entrega, anuncios en la web y tablero a pantalla completa.
- **Reseñas**: revisión, publicación, retirada y respuesta.
- **Contacto de la web**: los teléfonos que salen en la web y en los avisos.
- **Avisos de color** tras cada acción: verde con ✓ si se ha hecho, amarillo con triángulo si se ha hecho con algo que revisar y rojo con ✕ si no se ha hecho.
- **Números rojos** en el menú, como en el móvil: solicitudes de cita por revisar en Agenda y comunicaciones por enviar en Comunicaciones.
- **Seguridad**: sesiones activas, cambio de contraseña, cambio de Authenticator con códigos de recuperación, intentos de acceso y llamadas por IP.

### Corregido

- La lista de servicios de la reserva se abre fuera de la tarjeta y se adapta al espacio disponible al mostrar el teclado.

### Seguridad

- El NIF de los tickets y el correo de avisos se configuran fuera del repositorio. La publicación comprueba el paquete y el despliegue comprueba la configuración fiscal.

**Funcionamiento**

- Publicación en Azure App Service con Azure SQL, Key Vault y Cloudflare; despliegue al fusionar en `main`, con comprobación de la base y sus migraciones en `/salud`.
- Releases de GitHub automáticas a partir de esta versión, con estas notas y el paquete publicado.

[Sin publicar]: https://github.com/diegoesp10/PeluqueriaLuciaEspina/compare/v1.0.1...HEAD
[1.0.1]: https://github.com/diegoesp10/PeluqueriaLuciaEspina/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/diegoesp10/PeluqueriaLuciaEspina/releases/tag/v1.0.0
