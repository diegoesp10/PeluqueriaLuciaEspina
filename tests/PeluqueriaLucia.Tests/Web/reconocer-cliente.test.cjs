// Bono en la reserva de la web (reconocer-cliente.js) sin navegador: cuándo se pregunta y qué se enseña.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { runInNewContext } = require('node:vm');
const codigo = readFileSync(resolve(__dirname, '../../../src/PeluqueriaLucia.Web/wwwroot/js/reconocer-cliente.js'), 'utf8');

const elemento = (extra = {}) => Object.assign(new EventTarget(), {
  value: '', textContent: '', hidden: true, dataset: {}, hijos: [],
  replaceChildren(...hijos) { this.hijos = hijos; },
}, extra);

function reserva(responder) {
  const campos = { Telefono: elemento(), Apellido: elemento(), Correo: elemento() };
  const quedan = elemento(), lista = elemento(), ficha = elemento();
  const bono = elemento({
    dataset: { textoUno: 'Te queda 1 servicio:', textoVarios: 'Te quedan {0} servicios:' },
    querySelector: (s) => (s === '[data-bono-quedan]' ? quedan : lista),
  });
  const form = {
    dataset: { urlReconocer: '/citas/cliente', urlBono: '/citas/bono' },
    elements: { namedItem: (n) => campos[n.replace('Formulario.', '')] ?? { value: 'token' } },
    querySelector: (s) => (s === '[data-bono-estado]' ? bono : ficha),
  };
  const preguntas = [];
  const window = { Peluqueria: {
    texto: (_, respaldo) => respaldo,
    async enviar(url, datos) {
      if (url !== '/citas/bono') return { ok: true, json: async () => ({ reconocido: true }) };
      preguntas.push(datos);
      return responder(datos);
    },
  } };
  runInNewContext(codigo, { window, document: { querySelector: () => form, createElement: () => elemento() }, AbortController, setTimeout, clearTimeout });
  const escribir = async (datos) => {
    Object.entries(datos).forEach(([campo, valor]) => { campos[campo].value = valor; });
    campos.Correo.dispatchEvent(new Event('change'));
    await new Promise((listo) => setImmediate(listo));
  };
  return { bono, quedan, lista, preguntas, escribir };
}

const conBono = async () => ({ ok: true, json: async () => ({ quedan: 4, servicios: [{ nombre: 'Corte', quedan: 3 }, { nombre: 'Lavado', quedan: 1 }] }) });
const sinBono = async () => ({ ok: true, json: async () => ({ quedan: 0, servicios: [] }) });

test('con uno solo de los dos datos no se pregunta ni se enseña nada', async () => {
  const { bono, preguntas, escribir } = reserva(conBono);
  await escribir({ Telefono: '612 345 678', Apellido: 'García' });
  await escribir({ Telefono: '', Correo: 'ana@example.test' });
  await escribir({ Telefono: '985111222' });
  await escribir({ Telefono: '612345678', Correo: 'ana@' });
  assert.equal(preguntas.length, 0);
  assert.equal(bono.hidden, true);
});

test('con móvil y correo se enseña cuántos servicios quedan y cuáles, sin repetir la pregunta', async () => {
  const { bono, quedan, lista, preguntas, escribir } = reserva(conBono);
  await escribir({ Telefono: '612 345 678', Correo: 'ana@example.test' });
  await escribir({ Apellido: 'García' });
  assert.equal(preguntas.length, 1);
  assert.deepEqual([preguntas[0].telefono, preguntas[0].correo, 'apellido' in preguntas[0]], ['+34612345678', 'ana@example.test', false]);
  assert.equal(bono.hidden, false);
  assert.equal(quedan.textContent, 'Te quedan 4 servicios:');
  assert.deepEqual(lista.hijos.map((f) => f.textContent), ['3 × Corte', '1 × Lavado']);

  await escribir({ Correo: '' });
  assert.equal(bono.hidden, true);
  assert.equal(lista.hijos.length, 0);
});

test('sin bono, con error o pasado el límite no se enseña nada', async () => {
  for (const responder of [sinBono, async () => ({ ok: false, status: 429 }), async () => { throw new Error('sin conexión'); }]) {
    const { bono, escribir } = reserva(responder);
    await escribir({ Telefono: '612345678', Correo: 'ana@example.test' });
    assert.equal(bono.hidden, true);
  }
});
