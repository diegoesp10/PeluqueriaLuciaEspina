// Calendarios en pantallas táctiles (la reserva de /citas y la agenda del panel): deslizar el dedo de lado sobre
// [data-deslizar-mes] cambia de mes, como pulsar su flecha ([data-mes]). Sin flecha hacia ese lado, no hace nada.
'use strict';

(() => {
  const RECORRIDO = 56;
  // Desde el borde de la pantalla, el gesto es del navegador (volver a la página anterior)
  const BORDE = 24;

  // Un gesto claramente horizontal; en diagonal o corto, es la página la que se desplaza
  const mesDelGesto = (inicio, fin, ancho) => {
    const x = fin.x - inicio.x;
    const y = fin.y - inicio.y;
    if (inicio.x < BORDE || inicio.x > ancho - BORDE) return null;
    if (Math.abs(x) < RECORRIDO || Math.abs(x) < Math.abs(y) * 1.6) return null;
    return x < 0 ? 'siguiente' : 'anterior';
  };
  window.CalendarioDeslizar = { mesDelGesto };

  let gesto = null;
  const punto = (toque) => ({ x: toque.clientX, y: toque.clientY });

  // En el documento: agenda-reserva.js cambia el calendario por otro nuevo al pasar de mes
  document.addEventListener(
    'touchstart',
    (evento) => {
      const zona = evento.touches.length === 1 ? evento.target.closest?.('[data-deslizar-mes]') : null;
      gesto = zona ? { zona, inicio: punto(evento.touches[0]) } : null;
    },
    { passive: true },
  );
  document.addEventListener('touchcancel', () => (gesto = null), { passive: true });
  document.addEventListener(
    'touchend',
    (evento) => {
      if (!gesto) return;
      const { zona, inicio } = gesto;
      gesto = null;
      const mes = mesDelGesto(inicio, punto(evento.changedTouches[0]), innerWidth);
      if (mes) zona.querySelector(`a[data-mes="${mes}"]`)?.click();
    },
    { passive: true },
  );
})();
