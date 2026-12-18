// Bonos en la visita nueva (bonos-visita.js) sin navegador: la casilla del bono y el botón del servicio van a la par.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { runInNewContext } = require('node:vm');
const codigo = readFileSync(resolve(__dirname, '../../../src/PeluqueriaLucia.Web/wwwroot/js/bonos-visita.js'), 'utf8');

const casilla = (value, quedan) => Object.assign(new EventTarget(), { value, checked: false, dataset: { quedan } });

function visita(respuesta) {
  let contenido = [];
  const panel = { dataset: { url: '/admin/Visitas/Bonos' }, querySelectorAll: () => contenido.filter((c) => 'checked' in c), replaceChildren(...hijos) { contenido = hijos; } };
  const boton = () => {
    const rotulo = { textContent: '' };
    return Object.assign(new EventTarget(), { rotulo, querySelector: () => rotulo, remove() { this.quitado = true; } });
  };
  const filas = new Map();
  const fila = (id) => {
    if (!filas.has(id)) filas.set(id, { botones: [], querySelector: () => ({ append: (b) => filas.get(id).botones.push(b) }) });
    return filas.get(id);
  };
  const form = { querySelector: (s) => (s === '[data-bonos-visita]' ? panel : { content: { firstElementChild: { cloneNode: boton } } }) };
  const cambios = [], pedidas = [], window = {};
  runInNewContext(codigo, {
    window, AbortController, document: { createElement: () => ({}) },
    DOMParser: class { parseFromString(html) { return { body: { children: html } }; } },
    fetch: async (url) => { pedidas.push(url); return respuesta(); },
  });
  const bonos = window.BonosVisita.montar(form, { fila, alCambiar: (...c) => cambios.push(c) });
  return { bonos, fila, cambios, pedidas, contenido: () => contenido };
}

test('elegir el cliente trae sus bonos; descontar y cobrarlo aparte cambian casilla, botón y servicio', async () => {
  const corte = casilla('7', 'quedan 3');
  const { bonos, fila, cambios, pedidas } = visita(() => ({ ok: true, status: 200, text: async () => [corte] }));
  await bonos.cargar(12);
  assert.deepEqual(pedidas, ['/admin/Visitas/Bonos?clienteId=12']);
  const [boton] = fila('7').botones;
  assert.equal(boton.rotulo.textContent, 'Pagar con bono · quedan 3');

  corte.checked = true;
  corte.dispatchEvent(new Event('change'));
  assert.equal(bonos.pagado(7), true);
  assert.equal(boton.rotulo.textContent, 'Cobrarlo aparte');
  boton.dispatchEvent(new Event('click'));
  assert.equal(bonos.pagado('7'), false);
  assert.deepEqual(cambios, [['7', true, false], ['7', false, true]]);
});

test('cambiar de cliente deshace lo descontado con los bonos del anterior', async () => {
  const corte = casilla('7', 'queda 1');
  const { bonos, fila, cambios, contenido } = visita(() => ({ ok: true, status: 200, text: async () => [corte] }));
  await bonos.cargar(12);
  fila('7').botones[0].dispatchEvent(new Event('click'));
  bonos.vaciar();
  assert.deepEqual(cambios.at(-1), ['7', false, false]);
  assert.equal(fila('7').botones[0].quitado, true);
  assert.equal(contenido().length, 0);
});

test('si no se pueden leer los bonos se avisa en vez de callar', async () => {
  const { bonos, contenido } = visita(() => ({ ok: false, status: 500 }));
  await bonos.cargar(12);
  assert.match(contenido()[0].textContent, /No se ha podido comprobar si tiene bono/);
});
