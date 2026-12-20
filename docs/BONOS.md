# Bonos

Un **bono** es un paquete de servicios del catálogo (5 cortes; 3 tintes y 3 cortes…) que se da a un cliente, se cobra una vez y se va gastando en sus visitas. El bono es un servicio más del catálogo, marcado como bono (`ServiciosGenericos.EsBono`). Así su venta es una línea normal de una visita y la caja, el ticket, el Excel y el panel la cuentan sin nada aparte.

## En el catálogo

- **Catálogo → Nuevo bono**: nombre, para quién y sus servicios, cada uno con las veces que lo incluye. Un mismo servicio repetido suma sus veces.
- **Número de servicios**:
  - si se deja vacío, el bono tiene los servicios que se elijan;
  - si se pone un número mayor, los que faltan salen como **huecos por elegir**, que se llenan después editándolo;
  - mientras le falte alguno, el bono se guarda (con aviso amarillo) pero no se puede dar;
  - el editor pinta los huecos (llenos los elegidos, discontinuos los que faltan y en rojo los que sobran) y el precio sugerido mientras se escribe.
- **Precio sugerido**: lo que costarían sus servicios por separado, a los precios de hoy del catálogo.
- **Visibilidad**: los bonos salen en su propia sección del catálogo. No se publican en la web, no se dan en la agenda ni se añaden a una visita como un servicio más.
- **Borrado**: un bono que ya se ha dado se archiva en vez de borrarse, y los clientes lo conservan. Un servicio que está en un bono tampoco se borra: se archiva.

## Dar un bono

En la **ficha del cliente**, «Dar un bono»:

1. Se elige un bono completo y sale su precio sugerido, que se puede cambiar.
2. «Dar y cobrar» crea una visita nueva con la línea del bono a ese precio y lleva a ella para cobrarla como cualquier otra.
3. El bono guarda los servicios que incluía ese día: si después se cambia en el catálogo, los bonos ya dados no cambian.
4. Desde ese momento ya se puede pagar con él, aunque su visita aún no esté cobrada.

Mientras su visita esté pendiente:

- quitar su línea o borrar la visita también quita el bono al cliente;
- si el bono ya se ha empezado a gastar, no se puede quitar ni borrar.

## Gastarlo

Un bono está **activo** mientras le quede algún servicio (`ResumenBono.Activo`, la única definición): no caduca y vale desde que se da.

Los bonos activos del cliente salen solos, con los servicios que quedan y cuántos, en dos sitios:

- **Nueva visita**: bajo el cliente, al elegirlo (o si ya viene elegido desde su ficha). **Descontar** marca el servicio en la lista a 0,00 €. Pulsarlo otra vez lo deshace. Se gasta al guardar la visita.
- **Visita pendiente**, también la de una cita: encima de los servicios. **Descontar** paga con el bono ese servicio si está en la visita sin pagar; si no está, lo añade ya pagado.

Si el mismo servicio está en dos bonos, solo se descuenta del más antiguo: en el otro sale «Después». Un servicio archivado en el catálogo no se puede descontar y sale «Archivado».

Además, en la lista de servicios, cada uno que incluye un bono del cliente lleva el botón **«Pagar con bono · quedan N»**:

- **Pagar con bono**: el servicio pasa a 0,00 € y cuenta como gastado. Si tiene varios bonos con ese servicio, se usa el más antiguo.
- **Cobrarlo aparte**: hasta cobrar la visita, el servicio vuelve a su precio del catálogo y el bono lo recupera.
- **En el ticket**: el servicio sale con «(bono)».
- **No se pasa de lo incluido**: no deja gastar más servicios de cada tipo de los que incluye el bono.

Lo gastado no se guarda en un contador aparte: se cuenta en las líneas de las visitas pagadas con el bono (`BonoClienteId`). Por eso borrar una visita pendiente devuelve al bono lo que se había pagado con él.

## Dónde se ve

- **Ficha del cliente** (sección «Bonos»):
  - cada bono con lo que le queda;
  - de cada servicio, sus huecos libres y gastados;
  - lo que costó y si su venta está cobrada;
  - la lista de lo gastado, con enlace a cada visita.
- **Lista de clientes**: aro morado en el avatar y «Bono · quedan N». El filtro **Con bono** deja solo los que tienen servicios por gastar.
- **Agenda**: la tarjeta de la cita lleva «Bono · quedan N».
- **Nueva visita y visita pendiente**: los bonos activos, con «Descontar» (ver «Gastarlo»).
- **Visita**: «Con bono · quedan N» junto al nombre del cliente.
- **Reserva web** (`/citas` y `/en/citas`): con el móvil **y** el correo de la misma ficha, «Tienes un bono activo», cuántos servicios quedan y cuáles, sumando todos sus bonos. No dice el nombre del bono ni nada más de la ficha. Ver «Datos personales en la reserva pública» en [AGENDA.md](AGENDA.md).

## Base de datos

Migración **`BonosDeServicios`** (aditiva). No cambia ni borra datos.

- **`ServiciosGenericos`**: añade `EsBono` (`bit`, por defecto 0) y `ServiciosBono` (`int`, admite nulos). Añade dos restricciones:
  - `CK_ServiciosGenericos_BonoSinPublicar`: un bono no se publica en la web;
  - `CK_ServiciosGenericos_ServiciosBono`: solo los bonos tienen número de servicios, de 1 a 100.
- **`ServiciosGenericosRealizados`**: añade `BonoClienteId` (admite nulos), con índice, FK a `BonosClientes` sin borrado en cascada y la restricción `CK_ServiciosGenericosRealizados_ConBonoGratis`: lo pagado con bono va a 0.
- **`ServiciosDeBonos`** (tabla nueva): los servicios de cada bono del catálogo y sus veces (de 1 a 100).
  - Al bono: FK con borrado en cascada.
  - Al servicio: FK que no deja borrarlo.
  - Índice único por (bono, servicio).
- **`BonosClientes`** (tabla nueva): los bonos dados, con su nombre de ese día, el precio acordado (mayor que 0), la fecha y la visita con la que se cobra.
  - FK sin borrado en cascada al cliente, al bono del catálogo y a la visita.
- **`ServiciosBonosClientes`** (tabla nueva): los servicios de cada bono dado, con su nombre y sus veces.
  - FK con borrado en cascada al bono dado.

Las filas que ya hay quedan como servicios normales (`EsBono` = 0) y sin bono. Su vuelta atrás borra las tablas nuevas y las columnas añadidas.
