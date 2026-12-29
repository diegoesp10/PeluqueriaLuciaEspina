// Pruebas del gesto de cambiar de mes en los calendarios, sin navegador ni dependencias externas.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { runInNewContext } = require('node:vm');

const oyentes = {};
const ventana = {};
runInNewContext(readFileSync(resolve(__dirname, '../../../src/PeluqueriaLucia.Web/wwwroot/js/calendario-deslizar.js'), 'utf8'), {
  window: ventana,
  innerWidth: 393,
  document: { addEventListener: (tipo, oyente) => (oyentes[tipo] = oyente) },
});
const { mesDelGesto } = ventana.CalendarioDeslizar;
const gesto = (x0, y0, x1, y1) => mesDelGesto({ x: x0, y: y0 }, { x: x1, y: y1 }, 393);

const calendario = (flechas) => {
  const pulsadas = [];
  const zona = {
    querySelector: (selector) => {
      const mes = selector.match(/data-mes="(\w+)"/)[1];
      return flechas.includes(mes) ? { click: () => pulsadas.push(mes) } : null;
    },
  };
  return { pulsadas, destino: { closest: () => zona } };
};
const toque = (clientX, clientY) => ({ clientX, clientY });

test('hacia la izquierda se va al mes siguiente y hacia la derecha, al anterior', () => {
  assert.equal(gesto(300, 400, 120, 410), 'siguiente');
  assert.equal(gesto(120, 400, 300, 390), 'anterior');
});

test('un gesto corto, vertical o en diagonal no cambia de mes', () => {
  assert.equal(gesto(200, 400, 160, 400), null);
  assert.equal(gesto(200, 400, 210, 200), null);
  assert.equal(gesto(300, 400, 200, 310), null);
});

test('desde el borde de la pantalla manda el navegador', () => {
  assert.equal(gesto(8, 400, 250, 400), null);
  assert.equal(gesto(388, 400, 150, 400), null);
});

test('deslizar pulsa la flecha del mes y, sin flecha hacia ese lado, no hace nada', () => {
  const { pulsadas, destino } = calendario(['siguiente']);
  oyentes.touchstart({ target: destino, touches: [toque(300, 400)] });
  oyentes.touchend({ changedTouches: [toque(120, 400)] });
  oyentes.touchstart({ target: destino, touches: [toque(120, 400)] });
  oyentes.touchend({ changedTouches: [toque(300, 400)] });
  assert.deepEqual(pulsadas, ['siguiente']);
});

test('con dos dedos (ampliar) o si el navegador se queda el gesto, no cambia de mes', () => {
  const { pulsadas, destino } = calendario(['anterior', 'siguiente']);
  oyentes.touchstart({ target: destino, touches: [toque(300, 400), toque(200, 300)] });
  oyentes.touchend({ changedTouches: [toque(120, 400)] });
  oyentes.touchstart({ target: destino, touches: [toque(300, 400)] });
  oyentes.touchcancel();
  oyentes.touchend({ changedTouches: [toque(120, 400)] });
  assert.deepEqual(pulsadas, []);
});
