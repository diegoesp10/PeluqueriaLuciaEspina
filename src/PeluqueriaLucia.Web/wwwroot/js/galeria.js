// Galería de la web pública.
// · Comparador de antes y después [data-comparador]: el después es la foto de fondo y el antes se recorta encima hasta la
//   línea (--posicion). Con ratón se arrastra o se pulsa; en pantallas táctiles se arrastra en horizontal sin bloquear el
//   desplazamiento vertical (touch-action: pan-y) y un toque lleva la línea a ese punto. El control deslizante oculto
//   [data-comparador-control] lo hace accesible con teclado y lectores de pantalla.
// · Visor [data-visor]: los enlaces [data-visor-abrir] abren las fotos del trabajo (JSON en [data-visor-fotos]) en un
//   <dialog> modal, con flechas, teclado y gesto de deslizar. Sin JavaScript, esos enlaces abren la foto grande.
// · «Sobre las fotos» [data-galeria-info]: su botón la abre por sí solo (commandfor/command); aquí se abre en los
//   navegadores que aún no lo admiten y se cierra al tocar fuera. El foco vuelve solo al botón.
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

  const visor = document.querySelector('[data-visor]');
  if (!visor || !window.HTMLDialogElement) return;

  const imagen = visor.querySelector('[data-visor-imagen]');
  const texto = visor.querySelector('[data-visor-texto]');
  const titulo = visor.querySelector('[data-visor-titulo]');
  const cuenta = visor.querySelector('[data-visor-cuenta]');
  const anterior = visor.querySelector('[data-visor-anterior]');
  const siguiente = visor.querySelector('[data-visor-siguiente]');
  const precarga = new Image();
  precarga.sizes = imagen.sizes;

  const trabajos = new WeakMap();
  let actual = null;
  let indice = 0;
  let origen = null;

  const datosDe = (articulo) => {
    if (!trabajos.has(articulo)) {
      const json = articulo.querySelector('[data-visor-fotos]');
      try {
        trabajos.set(articulo, json ? JSON.parse(json.textContent) : null);
      } catch {
        trabajos.set(articulo, null);
      }
    }
    return trabajos.get(articulo);
  };

  const mostrar = (nuevo) => {
    const fotos = actual.fotos;
    indice = (nuevo + fotos.length) % fotos.length;
    const foto = fotos[indice];
    // Primero las medidas: así el hueco no salta mientras carga la foto nueva
    imagen.width = foto.ancho;
    imagen.height = foto.alto;
    imagen.srcset = foto.srcSet;
    imagen.src = foto.src;
    imagen.alt = foto.texto ? `${actual.titulo} · ${foto.texto}` : actual.titulo;
    texto.textContent = foto.texto;
    texto.hidden = !foto.texto;
    const varias = fotos.length > 1;
    cuenta.textContent = varias ? `${indice + 1} / ${fotos.length}` : '';
    anterior.hidden = siguiente.hidden = !varias;
    if (varias) precarga.srcset = fotos[(indice + 1) % fotos.length].srcSet;
  };

  for (const enlace of document.querySelectorAll('[data-visor-abrir]')) {
    enlace.setAttribute('aria-haspopup', 'dialog');
    enlace.addEventListener('click', (evento) => {
      // Abrir en otra pestaña (Ctrl, Cmd, rueda…) sigue llevando a la foto grande
      if (evento.defaultPrevented || evento.button !== 0 || evento.metaKey || evento.ctrlKey || evento.shiftKey || evento.altKey) return;
      const datos = datosDe(enlace.closest('.galeria-trabajo'));
      if (!datos?.fotos?.length) return;
      evento.preventDefault();
      actual = datos;
      titulo.textContent = datos.titulo;
      mostrar(Number(enlace.dataset.visorAbrir) || 0);
      origen = enlace;
      visor.showModal();
    });
  }

  anterior.addEventListener('click', () => mostrar(indice - 1));
  siguiente.addEventListener('click', () => mostrar(indice + 1));

  visor.addEventListener('keydown', (evento) => {
    if (!actual || actual.fotos.length < 2) return;
    if (evento.key === 'ArrowLeft') mostrar(indice - 1);
    else if (evento.key === 'ArrowRight') mostrar(indice + 1);
    else return;
    evento.preventDefault();
  });

  // Deslizar a los lados cambia de foto; tocar el fondo oscuro (fuera de la foto y los botones) cierra el visor
  let inicio = null;
  visor.addEventListener('pointerdown', (evento) => {
    inicio = evento.isPrimary ? { x: evento.clientX, y: evento.clientY, fondo: esFondo(evento.target) } : null;
  });
  visor.addEventListener('pointerup', (evento) => {
    if (!inicio) return;
    const dx = evento.clientX - inicio.x;
    const dy = evento.clientY - inicio.y;
    const fondo = inicio.fondo && esFondo(evento.target);
    inicio = null;
    if (actual?.fotos.length > 1 && Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy) * 1.5) mostrar(indice + (dx < 0 ? 1 : -1));
    else if (fondo && Math.abs(dx) < UMBRAL_GESTO && Math.abs(dy) < UMBRAL_GESTO) visor.close();
  });
  visor.addEventListener('pointercancel', () => { inicio = null; });

  function esFondo(elemento) {
    return elemento === visor || elemento.matches?.('.galeria-visor-figura');
  }

  visor.addEventListener('close', () => {
    if (origen?.isConnected) origen.focus();
    origen = null;
  });
})();

(() => {
  const hoja = document.querySelector('[data-galeria-info]');
  if (!hoja || !window.HTMLDialogElement) return;
  if (!('command' in HTMLButtonElement.prototype)) {
    for (const boton of document.querySelectorAll(`[commandfor="${hoja.id}"]`)) {
      boton.addEventListener('click', () => { if (!hoja.open) hoja.showModal(); });
    }
  }
  // El relleno está dentro (.galeria-info-contenido): un clic en el propio <dialog> es en el fondo. Solo cierra si también
  // se pulsó allí, para que seleccionar el texto arrastrando hasta fuera no la cierre.
  let pulsadoEnElFondo = false;
  hoja.addEventListener('pointerdown', (evento) => { pulsadoEnElFondo = evento.target === hoja; });
  hoja.addEventListener('click', (evento) => {
    if (pulsadoEnElFondo && evento.target === hoja) hoja.close();
    pulsadoEnElFondo = false;
  });
})();
