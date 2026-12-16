# Publicación en Azure

## Configuración privada antes de la primera publicación

Los nombres de recursos de esta guía y de los parámetros ARM son ejemplos. Sustitúyelos por los del entorno de destino.

- En App Service, configura `Negocio__Nif` con el NIF fiscal que debe imprimirse en los tickets. El despliegue comprueba que existe sin imprimir su valor.
- Configura `Negocio__CorreoAvisos` para activar los avisos del salón por defecto. El destinatario guardado en el panel tiene prioridad.
- En el entorno `produccion` de GitHub Actions define las variables `AZURE_RESOURCE_GROUP` y `AZURE_WEBAPP_NAME`. El flujo consulta el dominio de origen en Azure.
- En desarrollo se usa `src/PeluqueriaLucia.Web/appsettings.Local.json`, excluido de Git y de la publicación. En IIS usa variables de entorno del proceso.
- Antes de publicar comprueba el ticket de prueba y el destinatario. No incluyas datos fiscales ni correos reales en los ejemplos.

## Infraestructura

La web se publica en **Azure App Service (Linux, B1)** con **Azure SQL (Basic)** y **Key Vault**, todo en *Spain Central* y en el grupo `rg-salon-ejemplo`, detrás de **Cloudflare** con el dominio `luciapeluqueriaecologica.com`. El IIS local sigue funcionando igual: la app detecta dónde está.

| Recurso | Nombre |
|---|---|
| Web App | `app-salon-ejemplo` (`app-salon-ejemplo.azurewebsites.net`) |
| Servidor SQL | `sql-salon-ejemplo.database.windows.net`, solo autenticación Microsoft Entra |
| Base de datos | `SalonEjemplo`, Basic 5 DTU, `Modern_Spanish_CI_AS` |
| Key Vault | `kv-salon-ejemplo`, permisos por roles, protección de purga; clave `proteccion-datos` |

Ninguna pieza usa contraseñas: la Web App entra en SQL y en Key Vault con su **identidad administrada**, tú con tu cuenta (`az login`) y GitHub Actions con una **identidad federada**.

## Qué hace la app en Azure

| Necesidad | En el IIS local | En Azure |
|---|---|---|
| Cadena de conexión | Administrador de credenciales de Windows | Cadena `Peluqueria` (tipo SQLAzure) de la Web App, con `Authentication=Active Directory Managed Identity` |
| Cifrado de las claves (Authenticator, enlaces de citas, códigos de reseña) | DPAPI del equipo | Clave `proteccion-datos` de Key Vault (`ProteccionDatos__ClaveKeyVault`) |
| Contraseña SMTP | Administrador de credenciales | Variable `PELUQUERIA_CORREO_SMTP` como referencia a un secreto de Key Vault |
| HTTPS | IIS | Frontal de App Service (la app lee `X-Forwarded-Proto`) |
| IP del visitante | La de la conexión | Cabecera `CF-Connecting-IP` de Cloudflare (`Seguridad__CabeceraIpCliente`) |
| Fotos (catálogo, opiniones, productos, sorteos y galería) | Carpetas junto al sitio, o las de `appsettings.Production.json` | `/home/data/…`, que App Service conserva entre despliegues, **sin ningún ajuste** (ver «Carpetas de las fotos») |
| Impresora térmica de tickets | El navegador la manda por USB (WebUSB) | Igual: el servidor solo construye el ticket ESC/POS; el navegador del salón (Chrome/Edge, HTTPS) lo envía a la impresora USB |
| Hora local | La del equipo | `TZ=Europe/Madrid` |

## 1. Configuración de la Web App

**Configuración → Configuración general → Comando de inicio:** `dotnet PeluqueriaLucia.Web.dll`

**Variables de entorno → Configuración de la aplicación:**

| Nombre | Valor | Notas |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Ya puesto |
| `TZ` | `Europe/Madrid` | Ya puesto |
| `ProteccionDatos__ClaveKeyVault` | `https://kv-salon-ejemplo.vault.azure.net/keys/proteccion-datos` | Sin versión: Key Vault usa siempre la vigente |
| `AllowedHosts` | `luciapeluqueriaecologica.com;www.luciapeluqueriaecologica.com;app-salon-ejemplo.azurewebsites.net` | Dominios que acepta la app |
| `Seguridad__CabeceraIpCliente` | `CF-Connecting-IP` | **Solo cuando Cloudflare esté delante y la Web App restringida a sus IPs** (paso 5) |
| `PELUQUERIA_URL_PUBLICA` | `https://luciapeluqueriaecologica.com/` | Cuando el dominio funcione |
| `PELUQUERIA_CORREO_SMTP` | `@Microsoft.KeyVault(SecretUri=https://kv-salon-ejemplo.vault.azure.net/secrets/correo-smtp/)` | Referencia al secreto con el JSON de SMTP (ver docs/AGENDA.md, «Correo con Gmail en producción y en desarrollo»; se actualiza desde tu PC con `scripts/actualizar-correo-azure.ps1`) |
| `PELUQUERIA_CORREO_ACTIVO` | `true` | Activa el correo; sin él los avisos esperan en Comunicaciones |
| `PELUQUERIA_CORREO_AUTOMATICO` | `true` | Opcional: la cola envía los correos sola en vez de esperar a revisarlos |
| `Negocio__Nif` | El NIF del salón | **Obligatorio**: sale en los tickets. El despliegue comprueba que existe (sin mostrar su valor) y se cancela si falta |
| `Negocio__CorreoAvisos` | El correo del salón | Opcional: destinatario por defecto de los avisos de citas confirmadas; el que se guarde en el panel tiene prioridad |

### Carpetas de las fotos

Las fotos **no necesitan ningún ajuste**. En App Service Linux cada tipo va solo a su carpeta de `/home/data`, el disco persistente de la Web App, que se conserva entre publicaciones (lo publicado va a `/home/site/wwwroot`, que se reemplaza entero). La carpeta se crea al guardar la primera foto.

| Fotos | Carpeta en Azure | En el equipo (desarrollo) | Ajuste que la cambia |
|---|---|---|---|
| Catálogo | `/home/data/imagenes` | `wwwroot/imagenes` | `Imagenes__Carpeta` |
| Opiniones | `/home/data/resenas` | `AlmacenResenas` | `FotosResenas__Carpeta` |
| Productos | `/home/data/productos` | `AlmacenProductos` | `FotosProductos__Carpeta` |
| Sorteos | `/home/data/sorteos` | `AlmacenSorteos` | `FotosSorteos__Carpeta` |
| Galería | `/home/data/galeria` | `AlmacenGaleria` | `FotosGaleria__Carpeta` |

- La regla es la misma para todas (`src/PeluqueriaLucia.Web/Configuracion/CarpetasDeDatos.cs`): primero el ajuste, si existe; si no, en App Service Linux, `/home/data/…`; si no, la carpeta local, junto a la web y fuera de Git.
- En un IIS, las carpetas se ponen en `appsettings.Production.json` fuera del sitio (ver `appsettings.Production.example.json`). Fuera de desarrollo, si alguna queda dentro del sitio publicado, el arranque lo avisa en el log.
- Hasta la versión 1.0.0, catálogo, opiniones y productos necesitaban `Imagenes__Carpeta`, `FotosResenas__Carpeta` y `FotosProductos__Carpeta`. Apuntan a las mismas carpetas, así que no molestan, pero **se pueden quitar solo después de publicar la 1.0.1**: con la 1.0.0 sin ellos, esas fotos irían a `/home/site/wwwroot` y se perderían en la siguiente publicación.
- `/home` no entra en las copias de seguridad de Azure SQL, y el plan B1 tiene 10 GB para todo `/home`.

**Cadenas de conexión:** `Peluqueria`, tipo `SQLAzure`:

```
Server=tcp:sql-salon-ejemplo.database.windows.net,1433;Initial Catalog=SalonEjemplo;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;Authentication=Active Directory Managed Identity;
```

## 2. Identidad de GitHub Actions (una vez)

1. **Identidades administradas → Crear**: grupo `rg-salon-ejemplo`, Spain Central, nombre `id-salon-ejemplo`.
2. En la identidad → **Credenciales federadas → Agregar**: escenario **GitHub Actions implementando recursos de Azure**; organización `diegoesp10`, repositorio `PeluqueriaLuciaEspina`, entidad **Entorno**, entorno `produccion`; nombre `github-produccion`.
3. En la **Web App → Control de acceso (IAM) → Agregar asignación de roles**: rol **Colaborador del sitio web**, miembro: identidad administrada `id-salon-ejemplo`.
4. En GitHub, **Settings → Environments → New environment** `produccion` (opcional: *Required reviewers* con tu usuario, para aprobar cada publicación).
5. En **Settings → Secrets and variables → Actions → New repository secret**:
   - `AZURE_CLIENT_ID`: el *Id. de cliente* de `id-salon-ejemplo`.
   - `AZURE_TENANT_ID`: `az account show --query tenantId -o tsv`.
   - `AZURE_SUBSCRIPTION_ID`: `az account show --query id -o tsv`.

No son contraseñas: solo identifican qué identidad usar. Azure acepta el inicio de sesión porque la petición viene de este repositorio y de ese entorno.

## 3. Migraciones y administrador (desde tu PC)

Las migraciones **no** las aplica GitHub Actions: se aplican a mano, antes de publicar el código que las necesita. Son aditivas, así que la versión anterior sigue funcionando mientras tanto. Requiere `az login` con tu cuenta (administradora del servidor SQL) y tu IP en el firewall del servidor.

```powershell
$env:ConnectionStrings__Peluqueria = "Server=tcp:sql-salon-ejemplo.database.windows.net,1433;Initial Catalog=SalonEjemplo;Encrypt=True;Authentication=Active Directory Default;"
dotnet ef database update --project src/PeluqueriaLucia.Infrastructure --startup-project src/PeluqueriaLucia.Web
```

Crear el administrador del panel contra Azure (pide usuario y contraseña ocultos):

```powershell
$env:ConnectionStrings__Peluqueria = "Server=tcp:sql-salon-ejemplo.database.windows.net,1433;Initial Catalog=SalonEjemplo;Encrypt=True;Authentication=Active Directory Default;"
$env:ProteccionDatos__ClaveKeyVault = "https://kv-salon-ejemplo.vault.azure.net/keys/proteccion-datos"
dotnet run --project src/PeluqueriaLucia.Web -c Release -- administrador
```

Cierra la terminal al acabar (o `Remove-Item Env:ConnectionStrings__Peluqueria`) para que la app local vuelva a usar tu base local.

### Esquema de la versión 1.0.0

Para actualizar desde `NumeracionSorteosDosCifras`, comprueba el historial de EF Core y revisa estas cuatro migraciones en orden antes de fusionar en `main`.

1. `ComoParticiparEnSorteos` añade instrucciones opcionales en dos idiomas.
2. `AvisosDeConfirmacionAlSalon` crea las preferencias del salón y la cola de avisos.
3. `GaleriaDeResultados` crea las tablas de trabajos y fotos. Las imágenes se guardan en `/home/data/galeria` y requieren una copia independiente de Azure SQL. Ver [GALERIA.md](GALERIA.md).
4. `BonosDeServicios` añade las tablas de bonos y sus relaciones. Los servicios existentes conservan sus precios y empiezan con `EsBono = 0`. Ver [BONOS.md](BONOS.md#base-de-datos).

Verifica el destino, el punto de restauración y los recuentos antes de aplicar cambios. Comprueba después el historial y los recuentos. La comprobación de `/salud` se ejecuta tras el despliegue y devuelve 503 si faltan migraciones.

## 4. Publicar

- `main` está protegida: solo cambia por pull request (normalmente desde `develop`), con la comprobación «Compilar y probar» en verde y la aprobación del propietario del repositorio (`CODEOWNERS`); el propietario puede fusionar las suyas sin aprobación. `develop` no lanza ningún workflow.
- Cada pull request a `main` **solo compila** la solución en Linux (también el proyecto de pruebas, sin ejecutarlas), en un minuto más o menos. Las pruebas ya no se pasan en GitHub (con su SQL Server temporal tardaban unos 3 minutos más antes de dejar fusionar): se pasan en local antes de subir, con `dotnet test tests/PeluqueriaLucia.Tests -c Release` (y las de JavaScript con `node --test tests/PeluqueriaLucia.Tests/Web/*.test.cjs`). Un push nuevo a la pull request cancela la compilación anterior. La comprobación se sigue llamando «Compilar y probar» porque el ruleset la exige con ese nombre.
- Al fusionar en **`main`** no se repite la compilación. El workflow espera la aprobación del entorno `produccion` en Actions («Review deployments»), publica `main` en Azure y comprueba **`/salud`** en la Web App de producción. `/salud` responde 200 solo si la aplicación llega a Azure SQL con su identidad y la base tiene todas las migraciones del código. Si falta alguna, responde 503 diciendo cuántas y el despliegue falla en el acto con el aviso de aplicarlas. Mientras App Service arranca, reintenta cada 5 s hasta 6 minutos. Tras la aprobación, tarda unos 3 minutos.
- La comprobación se hace contra el origen (`azurewebsites.net`), abriendo paso a la IP del runner en las restricciones de acceso solo durante el job, porque Cloudflare desafía a las IP de centros de datos con un 403. La consulta por el dominio público es solo informativa.
- Los paquetes NuGet quedan en la caché de Actions y solo se descargan de nuevo cuando cambia algún proyecto.
- También se puede lanzar a mano: **Actions → Pruebas y despliegue en Azure → Run workflow** (sobre `main`). Lanzado así, primero compila y después publica.

## 5. Cloudflare (dominio)

1. En la Web App → **Dominios personalizados → Agregar**: `luciapeluqueriaecologica.com` y `www.luciapeluqueriaecologica.com`. Azure indica un registro **TXT `asuid`** y un **A** o **CNAME**; créalos en Cloudflare con la nube en **gris** (solo DNS) hasta que Azure valide el dominio.
2. Cloudflare → **SSL/TLS → Servidores de origen → Crear certificado** (15 años). Conviértelo a PFX y súbelo en la Web App → **Certificados → Traer su propio certificado**; enlázalo a los dos dominios (SNI).
3. Cloudflare → **SSL/TLS → modo Completo (estricto)**; activa la nube **naranja** en los registros.
4. Web App → **Redes → Restricciones de acceso**: permite solo los rangos de IP de Cloudflare (https://www.cloudflare.com/ips/) y deniega el resto. Desde ese momento, añade `Seguridad__CabeceraIpCliente = CF-Connecting-IP`.
5. Página de mantenimiento mientras la web no responde, en lugar del «502» de Cloudflare: la sirve el Worker `lucia-mantenimiento` (gratuito), ver `infra/cloudflare/README.md`.

## Coste aproximado

App Service B1 Linux ~13 $/mes + Azure SQL Basic ~5 $/mes + Key Vault céntimos. Conviene un presupuesto con aviso (Administración de costos → Presupuestos).
