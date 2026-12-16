import { test } from "node:test";
import assert from "node:assert/strict";
import { atender, esCaida } from "../src/mantenimiento.js";

const HTML = "<!doctype html><title>Mantenimiento</title>";
const URL_WEB = "https://luciapeluqueriaecologica.com/citas";

const pagina = (metodo = "GET") => new Request(URL_WEB, { method: metodo, headers: { Accept: "text/html,application/xhtml+xml,*/*;q=0.8" } });
const recurso = () => new Request("https://luciapeluqueriaecologica.com/salud", { headers: { Accept: "*/*" } });
const origen = (estado) => async () => new Response("origen", { status: estado });
const sinRespuesta = async () => { throw new Error("network connection lost"); };

test.beforeEach((t) => t.mock.method(console, "warn", () => {}));

test("deja pasar la web cuando el origen responde", async () => {
  const respuesta = await atender(pagina(), origen(200), HTML);
  assert.equal(respuesta.status, 200);
  assert.equal(await respuesta.text(), "origen");
});

test("no oculta los errores propios de la aplicación", async () => {
  for (const estado of [404, 500]) assert.equal((await atender(pagina(), origen(estado), HTML)).status, estado);
});

test("muestra la página de mantenimiento cuando el origen está caído", async () => {
  for (const estado of [502, 503, 504, 521, 522, 524]) {
    const respuesta = await atender(pagina(), origen(estado), HTML);
    assert.equal(respuesta.status, 503);
    assert.equal(respuesta.headers.get("Cache-Control"), "no-store");
    assert.equal(respuesta.headers.get("Retry-After"), "120");
    assert.match(respuesta.headers.get("Content-Type"), /^text\/html/);
    assert.equal(await respuesta.text(), HTML);
  }
});

test("muestra la página de mantenimiento si el origen no contesta", async () => {
  const respuesta = await atender(pagina(), sinRespuesta, HTML);
  assert.equal(respuesta.status, 503);
  assert.equal(await respuesta.text(), HTML);
});

test("HEAD recibe el estado sin cuerpo", async () => {
  const respuesta = await atender(pagina("HEAD"), origen(502), HTML);
  assert.equal(respuesta.status, 503);
  assert.equal(respuesta.body, null);
});

test("los recursos y los envíos de formularios reciben la respuesta del origen", async () => {
  assert.equal((await atender(recurso(), origen(502), HTML)).status, 502);
  assert.equal((await atender(pagina("POST"), origen(503), HTML)).status, 503);
  assert.equal(await (await atender(pagina("POST"), origen(503), HTML)).text(), "origen");
});

test("un recurso sin respuesta del origen devuelve 502 sin cuerpo", async () => {
  const respuesta = await atender(recurso(), sinRespuesta, HTML);
  assert.equal(respuesta.status, 502);
  assert.equal(respuesta.body, null);
});

test("solo cuenta como caída los estados de pasarela y de Cloudflare", () => {
  assert.ok([502, 503, 504, 520, 530].every(esCaida));
  assert.ok(![200, 301, 400, 403, 404, 429, 500].some(esCaida));
});
