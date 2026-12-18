// Comparador de antes y después [data-comparador]: el después es la foto de fondo y el antes se recorta encima hasta la
// línea (--posicion). Con ratón se arrastra o se pulsa; en pantallas táctiles se arrastra en horizontal sin bloquear el
// desplazamiento vertical (touch-action: pan-y) y un toque lleva la línea a ese punto. El control deslizante oculto
// [data-comparador-control] lo hace accesible con teclado y lectores de pantalla. Otro script puede moverla con el evento
// «comparador-posicion» (detail: 0…100).
'use strict';

(() => {
  const UMBRAL_GESTO = 8;
  const MARGEN_ETIQUETA = 6;

  for (const comparador of document.querySelectorAll('[data-comparador]')) {
    const control = comparador.querySelector('[data-comparador-control]');
    if (!control) continue;
    const etiquetaAntes = comparador.querySelector('.comparador-etiqueta.is-antes');
    const etiquetaDespues = comparador.querySelector('.comparador-etiqueta.is-despues');

    // Mueve la línea y aparta la etiqueta que quedaría cortada por ella. Se mide antes de escribir para no forzar el diseño.
    const poner = (porcentaje) => {
      const valor = Math.min(100, Math.max(0, porcentaje));
      const linea = (valor / 100) * comparador.clientWidth;
      const tapaAntes = !!etiquetaAntes && linea < etiquetaAntes.offsetLeft + etiquetaAntes.offsetWidth + MARGEN_ETIQUETA;
      const tapaDespues = !!etiquetaDespues && linea > etiquetaDespues.offsetLeft - MARGEN_ETIQUETA;
      comparador.style.setProperty('--posicion', `${valor}%`);
      control.value = String(Math.round(valor));
      etiquetaAntes?.classList.toggle('is-tapada', tapaAntes);
      etiquetaDespues?.classList.toggle('is-tapada', tapaDespues);
    };
    const desde = (evento) => {
      const caja = comparador.getBoundingClientRect();
      if (caja.width > 0) poner(((evento.clientX - caja.left) / caja.width) * 100);
    };

    control.addEventListener('input', () => poner(control.valueAsNumber));
    comparador.addEventListener('comparador-posicion', ({ detail }) => poner(detail));

    let gesto = null;
    comparador.addEventListener('pointerdown', (evento) => {
      if (!evento.isPrimary || evento.button !== 0) return;
      gesto = { id: evento.pointerId, x: evento.clientX, movido: false, raton: evento.pointerType === 'mouse' };
      comparador.setPointerCapture(evento.pointerId);
      if (gesto.raton) {
        evento.preventDefault();
        comparador.classList.add('is-arrastrando');
        desde(evento);
      }
    });
    comparador.addEventListener('pointermove', (evento) => {
      if (!gesto || evento.pointerId !== gesto.id) return;
      if (!gesto.movido && Math.abs(evento.clientX - gesto.x) < UMBRAL_GESTO && !gesto.raton) return;
      gesto.movido = true;
      comparador.classList.add('is-arrastrando');
      desde(evento);
    });
    comparador.addEventListener('pointerup', (evento) => {
      // Un toque sin arrastrar también mueve la línea; un desplazamiento vertical llega como pointercancel
      if (gesto && !gesto.raton && !gesto.movido) desde(evento);
      terminar();
    });
    comparador.addEventListener('pointercancel', () => terminar());
    comparador.addEventListener('lostpointercapture', () => terminar());

    function terminar() {
      gesto = null;
      comparador.classList.remove('is-arrastrando');
    }

    comparador.classList.add('is-listo');
  }
})();
