const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const { runInNewContext } = require('node:vm');
const codigo = readFileSync(resolve(__dirname, '../../../src/PeluqueriaLucia.Web/wwwroot/js/select-buscable.js'), 'utf8');

// Simula la geometría del campo y del teclado móvil sin depender del tamaño de la pantalla del equipo.
// vacia: añade «Consultar en la peluquería» como opción vacía, elegida al empezar (mostrar: data-buscable-mostrar-vacia).
function selector(width, height, nativo = true, { vacia } = {}) {
  const vista = Object.assign(new EventTarget(), { width, height, offsetLeft: 0, offsetTop: 0 });
  const ventana = Object.assign(new EventTarget(), { visualViewport: vista });
  let campo, lista, raiz, cuadro, frame;
  const crear = (tag) => {
    const nodo = Object.assign(new EventTarget(), {
      style: {}, dataset: {}, children: [], classList: { add() {} },
      setAttribute(k, v) { this[k] = v; },
      append(...hijos) { for (const h of hijos) { this.children.push(h); h.padre = this; } },
      replaceChildren() { this.children = []; },
      getBoundingClientRect: () => cuadro, closest: () => raiz, select() {}, setCustomValidity() {},
    });
    if (tag === 'input') campo = nodo;
    if (tag === 'ul') {
      lista = nodo;
      Object.defineProperty(lista, 'offsetHeight', { get: () => Math.min(lista.children.length * 52, parseFloat(lista.style.maxHeight)) });
      if (nativo) {
        lista.showPopover = () => { lista.abierta = true; };
        lista.hidePopover = () => { lista.abierta = false; };
      }
    }
    return nodo;
  };
  const body = crear('body');
  const select = Object.assign(crear('select'), {
    id: 'servicio-agenda', value: vacia ? '' : '0', after(n) { raiz = n; },
    form: Object.assign(crear('form'), { hasAttribute: (k) => k === 'data-lista-flotante' }),
    options: [...(vacia ? [{ value: '', textContent: 'Consultar en la peluquería', dataset: {} }] : []),
      ...Array.from({ length: 30 }, (_, i) => ({ value: String(i), textContent: 'Corte ' + i, dataset: {} }))],
  });
  if (vacia?.mostrar) select.dataset.buscableMostrarVacia = '';
  const document = { body, createElement: crear, querySelectorAll: (s) => s.startsWith('select') ? [select] : [] };
  runInNewContext(codigo, { window: ventana, document, CSS: { escape: String }, AbortController, clearTimeout, Event,
    ResizeObserver: class { observe() {} disconnect() {} },
    requestAnimationFrame(fn) { frame = fn; return 1; }, cancelAnimationFrame() { frame = null; } });
  const mover = (top, left = 20, ancho = width - 40) => { cuadro = { top, bottom: top + 44, left, width: ancho }; };
  const tecla = (key) => campo.dispatchEvent(Object.assign(new Event('keydown'), { key }));
  const actualizar = () => { vista.dispatchEvent(new Event('resize')); frame(); };
  return { campo, lista, select, body, vista, mover, tecla, actualizar };
}

for (const [w, h] of [[320,568], [390,844], [667,375], [768,1024], [1024,768], [1180,680], [1440,900], [1920,1080]]) {
  test('Citas: lista visible arriba y abajo en ' + w + ' × ' + h, () => {
    const { campo, lista, mover, tecla } = selector(w, h);
    for (const y of [12, h / 2 - 22, h - 60]) {
      mover(y);
      campo.dispatchEvent(new Event('focus'));
      assert.equal(lista.abierta, true);
      const top = parseFloat(lista.style.top), bottom = top + lista.offsetHeight;
      assert.ok(top >= 10 && bottom <= h - 10 && lista.offsetHeight > 90);
      assert.ok(top >= y + 50 || bottom <= y - 6);
      assert.equal(parseFloat(lista.style.width), w - 40);
      tecla('Escape');
      assert.equal(lista.abierta, false);
    }
  });
}

test('Citas: la lista sale debajo del campo mientras quepan unas cuatro opciones', () => {
  const { campo, lista, mover } = selector(375, 812);
  mover(812 - 44 - 16 - 260);
  campo.dispatchEvent(new Event('focus'));
  assert.equal(lista.style.top, (812 - 260 - 16 + 6) + 'px');
  assert.equal(lista.style.maxHeight, '260px');
});

for (const mostrar of [true, false]) {
  test('Citas: elegir «Consultar en la peluquería» ' + (mostrar ? 'la deja escrita y marcada' : 'deja el campo vacío sin data-buscable-mostrar-vacia'), () => {
    const { campo, lista, select, mover, tecla } = selector(375, 812, true, { vacia: { mostrar } });
    const consultaMarcada = () => lista.children[0].children.some((hijo) => hijo.className === 'row-marca');
    mover(100);
    assert.equal(campo.value, '');
    campo.dispatchEvent(new Event('focus'));
    assert.equal(consultaMarcada(), false);
    tecla('Enter');
    assert.equal(select.value, '');
    assert.equal(campo.value, mostrar ? 'Consultar en la peluquería' : '');
    campo.dispatchEvent(new Event('focus'));
    assert.equal(consultaMarcada(), mostrar);
    tecla('Escape');
    // Otro script elige un cuidado y luego lo vacía: vuelve el texto de ayuda, no la consulta de antes
    select.value = '3';
    select.dispatchEvent(new Event('change'));
    assert.equal(campo.value, 'Corte 3');
    select.value = '';
    select.dispatchEvent(new Event('change'));
    assert.equal(campo.value, '');
  });
}

test('El teclado virtual reduce la altura, cambia el lado y permite elegir sin popover nativo', () => {
  const { campo, lista, select, body, vista, mover, tecla, actualizar } = selector(390, 844, false);
  mover(250, -20, 430);
  campo.dispatchEvent(new Event('focus'));
  assert.equal(lista.padre, body);
  assert.equal(lista.style.top, '300px');
  Object.assign(vista, { height: 330, offsetTop: 30 });
  actualizar();
  assert.equal(lista.style.top, '40px');
  assert.equal(lista.style.left, '10px');
  assert.equal(lista.style.width, '370px');
  campo.value = 'Corte 29';
  campo.dispatchEvent(new Event('input'));
  tecla('Enter');
  assert.equal(select.value, '29');
  assert.equal(lista.hidden, true);
  assert.notEqual(lista.padre, body);
});
