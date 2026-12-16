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

### Corregido

- Reserva de cita: en pantallas grandes, la lista del buscador de servicios salía en dos columnas estrechas y partía los
  nombres a mitad de palabra; ahora es una lista de una columna bajo el campo, con su ancho, también en el móvil (solo
  se abre hacia arriba si debajo no caben unas cuatro opciones). El buscador dice «Busca tu servicio» y, al pasar el ratón,
  muestra la mano como un desplegable (al escribir, el cursor de texto). Al elegir «Consultar en la peluquería», el
  campo la muestra escrita y la lista la marca, como cualquier otro servicio (se sigue enviando sin servicio); desde
  1400 px de ancho la columna del buscador es algo más ancha para que se lea entera y, si un nombre no cabe, acaba en
  «…». Sin migración.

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
