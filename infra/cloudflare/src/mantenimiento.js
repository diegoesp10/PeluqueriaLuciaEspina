const ESTADOS_DE_CAIDA = new Set([502, 503, 504, 520, 521, 522, 523, 524, 525, 526, 530]);

const CABECERAS_DE_MANTENIMIENTO = {
  "Content-Type": "text/html; charset=utf-8",
  "Cache-Control": "no-store",
  "Retry-After": "120",
  "X-Robots-Tag": "noindex",
  "X-Content-Type-Options": "nosniff"
};

export const esCaida = (estado) => ESTADOS_DE_CAIDA.has(estado);

export function esVisitaDePagina(peticion) {
  if (peticion.method !== "GET" && peticion.method !== "HEAD") return false;
  return (peticion.headers.get("Accept") ?? "").includes("text/html");
}

export const paginaDeMantenimiento = (html, metodo) =>
  new Response(metodo === "HEAD" ? null : html, { status: 503, headers: CABECERAS_DE_MANTENIMIENTO });

function registrar(peticion, motivo) {
  console.warn(JSON.stringify({ mensaje: "pagina de mantenimiento", motivo, ruta: new URL(peticion.url).pathname }));
}

// Solo sustituye las visitas a páginas: el resto de peticiones (CSS, imágenes, /salud...) recibe la respuesta del origen tal cual.
export async function atender(peticion, alOrigen, html) {
  const esPagina = esVisitaDePagina(peticion);
  try {
    const respuesta = await alOrigen(peticion);
    if (!esPagina || !esCaida(respuesta.status)) return respuesta;
    await respuesta.body?.cancel();
    registrar(peticion, respuesta.status);
  } catch (error) {
    if (!esPagina) return new Response(null, { status: 502, headers: { "Cache-Control": "no-store" } });
    registrar(peticion, error instanceof Error ? error.message : String(error));
  }
  return paginaDeMantenimiento(html, peticion.method);
}
