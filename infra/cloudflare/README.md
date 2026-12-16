# Página de mantenimiento

Mientras la web no responde, por ejemplo durante los minutos en que App Service reinicia en cada publicación, los
clientes ven `mantenimiento.html` en lugar del «502 Bad gateway» de Cloudflare. La sirve el Worker
`lucia-mantenimiento`, que está delante de la web en el plan gratuito de Cloudflare.

## La página

- **Un solo fichero, sin nada externo.** La fuente (Source Serif 4, licencia SIL OFL), el logo y la ilustración van
  incrustados, porque cuando se muestra la web está caída. Pesa unos 370 KB y todo el base64 está en el último `<style>`.
- **Se recarga sola.** Comprueba `/salud` cada 10–30 s, y también al volver a la pestaña; en cuanto la web responde,
  recarga la página. Sin JavaScript, se recarga cada 30 s.
- **Idioma y tema.** Sale en inglés si la dirección empieza por `/en` y en español en el resto. Usa el tema claro u
  oscuro del sistema y respeta la opción «reducir movimiento».
- **Datos fijos.** El teléfono y la dirección del salón están escritos en el HTML: si cambian, hay que cambiarlos
  también aquí y volver a desplegar.
- **Marcador de Cloudflare.** Lleva oculto `::CLOUDFLARE_ERROR_500S_BOX::`, que solo hace falta si algún día se usa
  como página de error de un plan de pago.

Para verla basta con abrir el fichero en el navegador.

## El Worker

`src/index.js` pasa cada petición a Azure tal cual. Solo cuando es la visita a una página (`GET` o `HEAD` que acepta
HTML) y Azure responde 502, 503, 504, 52x o 530, o no responde, devuelve la página con estado 503,
`Retry-After: 120` y `Cache-Control: no-store`. Todo lo demás (CSS, imágenes, `/salud`, formularios enviados, errores
404 o 500 de la aplicación) llega igual que sin Worker. Azure sigue recibiendo la IP del visitante en
`CF-Connecting-IP`, porque la petición se queda en la misma zona de Cloudflare.

| Plan gratuito de Workers | Límite | Aquí |
|---|---|---|
| Peticiones | 100.000 al día, cuentan todas las de la web | Muy por debajo |
| CPU por petición | 10 ms | 1–2 ms: esperar a Azure no cuenta |
| Tamaño | 64 MiB | 374 KB |

Las rutas `luciapeluqueriaecologica.com/*` y `www.luciapeluqueriaecologica.com/*` están en **fail open**: si un día
se pasara del límite diario, Cloudflare se salta el Worker y la web funciona como sin él hasta la medianoche UTC.
Wrangler no sabe crear rutas así, por eso no están en `wrangler.jsonc` y un despliegue no las toca.

Los avisos de cada vez que sale la página quedan en Cloudflare → **Workers y Pages → lucia-mantenimiento →
Registros**.

## Cambiarlo y desplegarlo

Desde `infra/cloudflare`:

```powershell
npm ci
npm test
npx wrangler login
npm run deploy
```

`wrangler login` solo hace falta la primera vez en cada equipo. Para probarlo en local con una web caída de mentira:
`npx wrangler dev --local-upstream 127.0.0.1:9999 --upstream-protocol http` y abrir http://localhost:8787 (con nada
escuchando en el 9999 sale la página; con un servidor en el 9999, la web).

Si hubiera que crear las rutas de nuevo: **Workers y Pages → lucia-mantenimiento → Configuración → Dominios y rutas →
Agregar ruta**, una por cada patrón de arriba, zona `luciapeluqueriaecologica.com` y modo de error **Fail open**.

Para quitarlo del todo basta con borrar esas dos rutas: la web vuelve a ir directa a Azure.
