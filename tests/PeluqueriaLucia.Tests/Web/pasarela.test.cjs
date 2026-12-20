// Pruebas del recorrido de la galería, sin navegador ni dependencias externas.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { runInNewContext } = require('node:vm');

const ventana = {};
runInNewContext(readFileSync(resolve(__dirname, '../../../src/PeluqueriaLucia.Web/wwwroot/js/pasarela.js'), 'utf8'),
  { window: ventana, document: { querySelector: () => null } });
const { recorrido, situar, pose } = ventana.Pasarela;
const datos = (valor) => JSON.parse(JSON.stringify(valor));

test('cada trabajo se para en el centro antes de dejar paso al siguiente', () => {
  assert.deepEqual(datos(situar(0, 3)), { paso: 0, parada: 0, centro: 0 });
  assert.equal(situar(0.5, 3).centro, 0);
  assert.equal(situar(0.56, 3).parada, 1);
  assert.ok(situar(0.8, 3).centro > 0 && situar(0.8, 3).centro < 1);
  assert.deepEqual(datos(situar(1, 3)), { paso: 1, parada: 0, centro: 1 });
});

test('el recorrido termina con el último trabajo en el centro y su comparador al final', () => {
  for (const total of [1, 2, 7]) {
    const fin = situar(recorrido(total), total);
    assert.equal(fin.paso, total - 1);
    assert.equal(fin.centro, total - 1);
    assert.ok(Math.abs(fin.parada - 1) < 1e-9);
  }
});

test('avanzar nunca hace retroceder la escena', () => {
  let anterior = -1;
  for (let pasos = 0; pasos <= recorrido(4); pasos += 0.01) {
    const { centro } = situar(pasos, 4);
    assert.ok(centro >= anterior);
    anterior = centro;
  }
});

test('el del centro se ve entero; los siguientes esperan detrás, más pequeños, y los pasados ya no se ven', () => {
  const centro = pose(0);
  assert.deepEqual([centro.x, centro.escala, centro.opacidad, centro.bruma].map((n) => n + 0), [0, 1, 1, 0]);
  const [uno, dos] = [pose(1), pose(2)];
  assert.ok(dos.x > uno.x && uno.x > 0);
  assert.ok(dos.escala < uno.escala && uno.escala < 1);
  assert.ok(dos.bruma > uno.bruma);
  assert.equal(pose(4).opacidad, 0);
  assert.equal(pose(-1).opacidad, 0);
  assert.ok(pose(-0.4).x < 0);
});
