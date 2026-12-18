// Visor de fotos de la web y del panel (_VisorFotos.cshtml). Cualquier enlace a una foto se abre en él:
//   <a data-foto href="foto grande"><img …></a>   abre el visor; data-foto-texto es su pie (si falta, el alt de la miniatura)
//   data-fotos="Título" en un contenedor          sus enlaces forman un grupo: flechas, gesto y miniaturas
//   data-foto-serie en los enlaces de un grupo    marcan ellos el orden (y, sin data-foto, su clic sigue siendo suyo)
// Sin JavaScript, o al abrirlo en otra pestaña, el enlace lleva a la foto.
'use strict';

(() => {
  const visor = document.querySelector('[data-visor]');
  if (!visor?.showModal) return;

  const UMBRAL_GESTO = 8;
  const UMBRAL_CAMBIO = 60;
  const parte = (nombre) => visor.querySelector(`[data-visor-${nombre}]`);
  const lienzo = parte('lienzo');
  const imagen = parte('imagen');
  const ambiente = parte('ambiente');
  const titulo = parte('titulo');
  const texto = parte('texto');
  const cuenta = parte('cuenta');
  const tira = parte('tira');
  const anterior = parte('anterior');
  const siguiente = parte('siguiente');
  const quieto = matchMedia('(prefers-reduced-motion: reduce)');

  let fotos = [];
  let indice = 0;

  const grupoDe = (enlace) => {
    const contenedor = enlace.closest('[data-fotos]');
    const serie = contenedor ? [...contenedor.querySelectorAll('a[data-foto-serie]')] : [];
    const enlaces = serie.length ? serie : contenedor ? [...contenedor.querySelectorAll('a[data-foto]')] : [enlace];
    const rutas = new Set();
    return {
      titulo: contenedor?.dataset.fotos ?? '',
      fotos: enlaces.filter(({ href }) => !rutas.has(href) && rutas.add(href)).map((origen) => {
        const miniatura = origen.querySelector('img');
        return { grande: origen.href, mini: miniatura?.currentSrc || miniatura?.src || origen.href, texto: origen.dataset.fotoTexto ?? miniatura?.alt ?? '' };
      }),
    };
  };

  const animar = (elemento, pasos, duracion) => {
    if (!quieto.matches) elemento.animate?.(pasos, { duration: duracion, easing: 'cubic-bezier(.32,.72,0,1)' });
  };

  const ajustarProporcion = () => {
    if (imagen.naturalWidth) imagen.style.setProperty('--proporcion', String(imagen.naturalWidth / imagen.naturalHeight));
  };
  imagen.addEventListener('load', ajustarProporcion);

  // La miniatura, ya descargada, se ve al momento; la foto grande la sustituye cuando está lista
  const cargar = (foto) => {
    imagen.src = foto.mini;
    ambiente.src = foto.mini;
    if (imagen.complete) ajustarProporcion();
    if (foto.grande === foto.mini) return;
    const grande = new Image();
    grande.src = foto.grande;
    grande.decode().then(() => {
      if (fotos[indice] === foto) imagen.src = foto.grande;
    }, () => {});
  };

  const mostrar = (nuevo, sentido = 0) => {
    indice = (nuevo + fotos.length) % fotos.length;
    const foto = fotos[indice];
    cargar(foto);
    imagen.alt = foto.texto || titulo.textContent;
    texto.textContent = foto.texto === titulo.textContent ? '' : foto.texto;
    const varias = fotos.length > 1;
    cuenta.textContent = varias ? `${indice + 1} / ${fotos.length}` : '';
    anterior.hidden = siguiente.hidden = !varias;
    [...tira.children].forEach((boton, i) => {
      if (i !== indice) return boton.removeAttribute('aria-current');
      boton.setAttribute('aria-current', 'true');
      tira.scrollTo({ left: boton.offsetLeft - (tira.clientWidth - boton.offsetWidth) / 2, behavior: quieto.matches ? 'auto' : 'smooth' });
    });
    if (sentido) animar(imagen, [{ opacity: 0, transform: `translateX(${sentido * 48}px)` }, { opacity: 1, transform: 'none' }], 320);
  };

  const pintarTira = () => tira.replaceChildren(...(fotos.length < 2 ? [] : fotos.map((foto, i) => {
    const boton = document.createElement('button');
    boton.type = 'button';
    boton.setAttribute('aria-label', foto.texto ? `${i + 1}. ${foto.texto}` : String(i + 1));
    const mini = document.createElement('img');
    mini.src = foto.mini;
    mini.alt = '';
    boton.append(mini);
    boton.addEventListener('click', () => { if (i !== indice) mostrar(i, Math.sign(i - indice)); });
    return boton;
  })));

  // La foto crece desde su miniatura
  const crecer = (origen) => {
    const desde = origen?.getBoundingClientRect();
    const hasta = imagen.getBoundingClientRect();
    if (!desde?.width || !hasta.width) return;
    const x = desde.left + desde.width / 2 - hasta.left - hasta.width / 2;
    const y = desde.top + desde.height / 2 - hasta.top - hasta.height / 2;
    animar(imagen, [{ opacity: .4, transform: `translate(${x}px, ${y}px) scale(${Math.min(desde.width / hasta.width, desde.height / hasta.height)})` }, { opacity: 1, transform: 'none' }], 420);
  };

  const abrir = (enlace) => {
    const grupo = grupoDe(enlace);
    fotos = grupo.fotos;
    titulo.textContent = grupo.titulo || fotos[0].texto;
    const miniatura = enlace.querySelector('img');
    if (miniatura?.naturalWidth) imagen.style.setProperty('--proporcion', String(miniatura.naturalWidth / miniatura.naturalHeight));
    pintarTira();
    visor.showModal();
    mostrar(Math.max(0, fotos.findIndex(({ grande }) => grande === enlace.href)));
    crecer(miniatura);
  };

  // En captura: antes que el indicador de carga de página (cargando.js)
  document.addEventListener('click', (evento) => {
    const enlace = evento.target.closest?.('a[data-foto]');
    if (!enlace || evento.defaultPrevented || evento.button !== 0 || evento.metaKey || evento.ctrlKey || evento.shiftKey || evento.altKey) return;
    evento.preventDefault();
    abrir(enlace);
  }, true);

  anterior.addEventListener('click', () => mostrar(indice - 1, -1));
  siguiente.addEventListener('click', () => mostrar(indice + 1, 1));
  visor.addEventListener('keydown', (evento) => {
    const sentido = { ArrowLeft: -1, ArrowRight: 1 }[evento.key];
    if (!sentido || fotos.length < 2) return;
    evento.preventDefault();
    mostrar(indice + sentido, sentido);
  });

  // Deslizar a los lados: la foto sigue al dedo y, al soltarla lejos, pasa a la siguiente
  let gesto = null;
  lienzo.addEventListener('pointerdown', (evento) => {
    if (!evento.isPrimary || evento.button !== 0 || fotos.length < 2 || evento.target.closest('button')) return;
    gesto = { id: evento.pointerId, x: evento.clientX, dx: 0 };
  });
  lienzo.addEventListener('pointermove', (evento) => {
    if (evento.pointerId !== gesto?.id) return;
    gesto.dx = evento.clientX - gesto.x;
    if (Math.abs(gesto.dx) < UMBRAL_GESTO) return;
    if (!lienzo.hasPointerCapture(gesto.id)) lienzo.setPointerCapture(gesto.id);
    imagen.style.translate = `${gesto.dx}px`;
  });
  const soltar = (evento) => {
    if (evento.pointerId !== gesto?.id) return;
    const { dx } = gesto;
    gesto = null;
    imagen.style.translate = '';
    if (evento.type === 'pointerup' && Math.abs(dx) > UMBRAL_CAMBIO) mostrar(indice + (dx < 0 ? 1 : -1), dx < 0 ? 1 : -1);
    else if (dx) animar(imagen, [{ transform: `translateX(${dx}px)` }, { transform: 'none' }], 260);
  };
  lienzo.addEventListener('pointerup', soltar);
  lienzo.addEventListener('pointercancel', soltar);

  // La tarjeta cubre todo el <dialog>: un clic en él es un clic fuera. Solo cierra si también se pulsó fuera
  let pulsadoFuera = false;
  visor.addEventListener('pointerdown', (evento) => { pulsadoFuera = evento.target === visor; });
  visor.addEventListener('click', (evento) => {
    if (pulsadoFuera && evento.target === visor) visor.close();
  });
})();
