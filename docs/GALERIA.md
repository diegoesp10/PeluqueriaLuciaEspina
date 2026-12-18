# Galería de resultados

Fotos de los trabajos del salón: **antes, después y resultado**. Cada trabajo es de una clienta, así que en su ficha queda el historial de fotos. Lucía decide qué trabajos salen en la web: la página pública **Galería** (`/galeria`, en inglés `/en/galeria`) enseña solo el resultado. Nunca enseña nombres ni ningún dato del cliente.

## Cómo se usa (panel)

**Galería** en el menú del panel (`/admin/Galeria`):

- **Listado.** Un resumen con los trabajos y las fotos, cuántos están en la web y cuántos no tienen consentimiento. Hay un buscador (cliente, teléfono, título o servicio) y filtros: Todos, En la web, Sin publicar, Sin consentimiento.
- **Nuevo trabajo** (`/admin/Galeria/Nuevo`, o *Añadir fotos* desde la ficha del cliente, que ya lo trae elegido):
  - cliente, fecha (no futura) y servicio opcional;
  - título y descripción en español e inglés. Es lo que se lee en la web, así que sin nombres;
  - una nota interna, que solo se ve en el panel;
  - las fotos, en tres huecos: **Antes**, **Después** y **Otras del resultado**. Hasta 12 por trabajo, JPG, PNG o WebP de hasta 10 MB cada una. Si una no vale, no se guarda ninguna.
- **Consentimiento.** Una casilla («ha dado su consentimiento para enseñarlas en la web, sin su nombre») y una nota de cómo lo dio: firmado, por WhatsApp, de palabra… Se guarda desde cuándo hay consentimiento. *Publicarlo ya* no se puede marcar sin él.
- **Detalle del trabajo.** Estado en la web (*Ver en la web*, *Publicar* / *Quitar de la web*), consentimiento, textos y fotos. Cada foto permite:
  - cambiar qué enseña (antes, después o resultado);
  - moverla a la izquierda o a la derecha (es el orden en la web);
  - ocultarla en la web sin borrarla;
  - borrarla.

  Además se pueden subir más fotos, y *Editar* y *Borrar* el trabajo entero, que borra también sus archivos.
- **Ficha del cliente.** Una sección **Galería** con sus trabajos y el botón *Añadir fotos*. No se puede eliminar una ficha que tenga trabajos en la galería: primero hay que borrarlos.

## En la web

- `/galeria`: la **pasarela** de trabajos publicados, del más reciente al más antiguo, 12 por página. La escena se queda fija bajo la cabecera y el scroll recorre los trabajos: cada uno se para en el centro y después sale hacia quien mira mientras el siguiente llega desde el fondo; subir lo deshace igual. Abajo, una tira de miniaturas lleva a cualquiera (`pasarela.js`).
  - Si el trabajo tiene antes y después, sale el **comparador**: la línea pasa del antes al después con el propio scroll, y también se arrastra con el ratón o el dedo o se mueve con las flechas del teclado (`comparador.js`).
  - Si no, sale la foto de portada. Al pulsar una foto se abre el [visor común](DISENO.md), dentro de la web.
  - Sin JavaScript, con «reducir movimiento» o en pantallas muy bajas, es una rejilla de tarjetas con lo mismo.
- Pestañas **Todos** y **Antes y después** (`/galeria?ver=pasarela`): la segunda enseña solo los trabajos que tienen las dos fotos.
- Bajo el título se lee «Publicamos cada foto siempre con el permiso de quien aparece en ella.»
- Enlace *Galería* en el menú público, entre Servicios y Opiniones. `/galeria` está en el `sitemap.xml`.

## Privacidad

Una foto llega a la web solo si se cumplen las tres condiciones:

1. el trabajo tiene **consentimiento**;
2. el trabajo está **publicado** (y para publicarlo hace falta título o servicio y una foto del resultado que no esté oculta);
3. la foto **no está oculta**.

Si al editar deja de cumplir alguna (se quita el consentimiento, se oculta o borra la última foto del resultado…), el trabajo se retira solo de la web. Una restricción de la base de datos impide además que haya un trabajo publicado sin consentimiento.

- La consulta pública (`TrabajoPublico` / `FotoPublica`) solo lleva el título, el servicio, la descripción, el mes y las fotos. No lleva ni el cliente, ni su id, ni la nota interna, ni la del consentimiento. Las pruebas lo comprueban propiedad por propiedad y en el HTML.
- Las fotos se sirven por su id aleatorio (`/galeria/foto/{id}`); una foto oculta o de un trabajo no publicado responde 404. `robots.txt` pide no indexar `/galeria/foto/`.
- Al subirlas, las fotos pierden todos los metadatos: GPS, modelo del móvil, fecha de la cámara…

## Fotos: almacenamiento y seguridad

- Al subirla, cada foto:
  - se comprueba por su contenido, no por la extensión: tiene que ser JPG, PNG o WebP de una sola imagen, de hasta 10 MB, 20 megapíxeles y 8000 px por lado;
  - se endereza según la orientación de la cámara;
  - se vuelve a codificar en JPEG, sin metadatos;
  - se guarda en tres tamaños: grande (2000 px), media (1000 px) y mini (480 px).

  Los archivos se llaman `{guid}.jpg`, `{guid}-media.jpg` y `{guid}-mini.jpg`, con nombre aleatorio.
- Se guardan en una carpeta privada, fuera de `wwwroot`, y solo se sirven por los controladores:
  - en la web, con `Cache-Control: public, max-age=3600` y ETag, `srcset` de los tres tamaños y un límite de peticiones por IP (`fotos-galeria`);
  - en el panel, por `/admin/galeria/foto/{id}`, que exige sesión y no se guarda en ninguna caché (`no-store`, como todo `/admin`).
- **Carpeta.** En App Service Linux es `/home/data/galeria` sin configurar nada: el disco persistente de la Web App, que se conserva entre publicaciones, con la misma regla que el resto de fotos (ver [AZURE.md](AZURE.md#carpetas-de-las-fotos)). En el equipo es `src/PeluqueriaLucia.Web/AlmacenGaleria` (en `.gitignore`). `FotosGaleria__Carpeta` la cambia en cualquier entorno.
- **No hace falta ningún recurso nuevo de Azure.** Eso sí: `/home` no entra en las copias de seguridad de Azure SQL. Si la galería crece mucho (el plan B1 tiene 10 GB para todo `/home`) o hace falta copia de las fotos, el siguiente paso sería una cuenta de Azure Blob Storage. Solo habría que cambiar la implementación de `IFotosGaleria`.

## Base de datos

Migración **`GaleriaDeResultados`** (aditiva). Crea dos tablas y no toca ninguna existente:

- `TrabajosGaleria`:
  - cliente (FK a `Clientes`, que no deja borrar la ficha con trabajos), fecha y servicio opcional (FK a `ServiciosGenericos`; si se borra el servicio, queda vacío);
  - títulos y descripciones en los dos idiomas, nota interna;
  - consentimiento, su nota y desde cuándo;
  - publicado y desde cuándo, creación y modificación;
  - restricción `CK_TrabajosGaleria_PublicadoConConsentimiento`: no puede estar publicado sin consentimiento;
  - índices por (cliente, fecha) y (publicado, fecha).
- `FotosGaleria`:
  - id aleatorio (`uniqueidentifier`, el mismo del nombre del archivo) y trabajo (FK con borrado en cascada);
  - momento (0 antes, 1 después, 2 resultado), orden, `OcultaEnWeb`, ancho y alto, y la fecha de subida;
  - restricciones sobre el momento y las medidas;
  - índice por (trabajo, orden).

Su vuelta atrás borra las dos tablas. Está probada hacia atrás y hacia delante en las pruebas de integración.

## Pruebas

- `Dominio/TrabajoGaleriaTests`: validaciones, reglas para publicar, retirada automática, orden y límite de fotos.
- `Integracion/GaleriaServiceTests` (SQL Server de pruebas):
  - las fotos se guardan enderezadas, sin EXIF y en tres tamaños, y la subida es todo o nada;
  - límites;
  - la consulta pública no lleva datos del cliente, y las fotos ocultas o sin consentimiento no salen;
  - búsqueda y filtros;
  - borrado de archivos y bloqueo del borrado de la ficha;
  - la migración hacia atrás y hacia delante.
- `Web/GaleriaWebTests`:
  - sin sesión, el panel redirige al acceso;
  - el recorrido entero: subir, publicar, la web en los dos idiomas sin datos del cliente, las cabeceras de caché, ocultar, retirar y borrar;
  - sin consentimiento no se publica.
