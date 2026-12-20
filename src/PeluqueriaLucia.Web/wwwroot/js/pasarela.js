// Pasarela de la galería [data-pasarela]: la escena se queda fija bajo la cabecera y el scroll recorre los trabajos. Cada
// uno ocupa un paso: primero se para en el centro (y, si tiene antes y después, la línea del comparador pasa de uno a otro)
// y luego sale hacia quien mira mientras el siguiente llega desde el fondo. Subir lo deshace igual.
// Es un script normal, al final del <body> (no defer), para que la escena esté puesta antes del primer pintado.
'use strict';

(() => {
  /** Parte de cada paso en que el trabajo está quieto; el resto es el cambio al siguiente. */
  const PARADA = 0.55;
  /** Trabajos que se ven esperando detrás del actual. */
  const A_LA_VISTA = 3;

  const limitar = (valor, minimo = 0, maximo = 1) => Math.min(maximo, Math.max(minimo, valor));
  const suavizar = (t) => t * t * (3 - 2 * t);
  const recorrido = (total) => total - 1 + PARADA;

  /** De los pasos recorridos a qué trabajo está parado, cuánto lleva de su parada (0…1) y qué punto de la fila está en el centro. */
  const situar = (pasos, total) => {
    const paso = Math.min(Math.floor(pasos), total - 1);
    const resto = pasos - paso;
    const cambio = paso === total - 1 ? 0 : suavizar(limitar((resto - PARADA) / (1 - PARADA)));
    return { paso, parada: limitar(resto / PARADA), centro: paso + cambio };
  };

  /** Cómo se ve un trabajo a esa distancia del centro: positiva, espera detrás a la derecha; negativa, ya ha salido. */
  const pose = (distancia) => {
    if (distancia < 0) {
      const salida = limitar(-distancia);
      return { x: -46 * salida, y: -3 * salida, escala: 1 + 0.16 * salida, giro: 14 * salida, opacidad: 1 - suavizar(limitar((salida - 0.3) / 0.6)), bruma: 0 };
    }
    return {
      x: 58 * distancia ** 0.86,
      y: 0,
      escala: 1 - 0.17 * Math.min(distancia, A_LA_VISTA),
      giro: -16 * Math.min(distancia, 1),
      opacidad: limitar(A_LA_VISTA - distancia),
      bruma: limitar(0.36 * distancia, 0, 0.85),
    };
  };

  window.Pasarela = { recorrido, situar, pose };

  const raiz = document.querySelector('[data-pasarela]');
  const trabajos = [...(raiz?.querySelectorAll('[data-pasarela-trabajo]') ?? [])].map((articulo) => ({
    articulo,
    foto: articulo.querySelector('[data-pasarela-foto]'),
    texto: articulo.querySelector('[data-pasarela-texto]'),
    ambiente: articulo.querySelector('[data-pasarela-ambiente]'),
    comparador: articulo.querySelector('[data-comparador]'),
  }));
  if (!trabajos.length) return;

  // La misma condición que en galeria.css
  const ESCENA = matchMedia('(prefers-reduced-motion: no-preference) and (min-height: 560px)');
  const escena = raiz.querySelector('[data-pasarela-escena]');
  const actual = raiz.querySelector('[data-pasarela-actual]');
  const tira = raiz.querySelector('[data-pasarela-tira]');
  const pestanas = [...(tira?.children ?? [])];
  const total = trabajos.length;

  let enEscena = false;
  let medidas = { tope: 0, largo: 1 };
  let pasos = 0;
  let activo = -1;
  let cuadro = 0;
  let instante = 0;

  const objetivo = () => limitar((medidas.tope - raiz.getBoundingClientRect().top) / medidas.largo) * recorrido(total);

  const activar = (nuevo) => {
    if (nuevo === activo) return;
    activo = nuevo;
    trabajos.forEach(({ articulo }, i) => articulo.classList.toggle('is-activo', i === activo));
    if (actual) actual.textContent = String(activo + 1);
    pestanas.forEach((pestana, i) => (i === activo ? pestana.setAttribute('aria-current', 'true') : pestana.removeAttribute('aria-current')));
    const pestana = pestanas[activo];
    if (pestana) tira.scrollTo({ left: pestana.offsetLeft - (tira.clientWidth - pestana.offsetWidth) / 2, behavior: 'smooth' });
  };

  const pintar = () => {
    const { paso, parada, centro } = situar(pasos, total);
    trabajos.forEach((trabajo, i) => {
      const distancia = i - centro;
      const lejos = distancia >= A_LA_VISTA || distancia <= -1;
      trabajo.articulo.classList.toggle('is-lejos', lejos);
      if (lejos) return;
      const { x, y, escala, giro, opacidad, bruma } = pose(distancia);
      const foto = trabajo.foto.style;
      foto.transform = `perspective(1400px) translate3d(${x}%, ${y}%, 0) rotateY(${giro}deg) scale(${escala})`;
      foto.opacity = String(opacidad);
      foto.zIndex = String(total - i);
      foto.setProperty('--bruma', String(bruma));
      const cerca = limitar(1 - Math.abs(distancia) * 2.4);
      const texto = trabajo.texto.style;
      texto.opacity = String(cerca);
      texto.transform = `translate3d(0, ${distancia * 60}px, 0)`;
      texto.visibility = cerca ? '' : 'hidden';
      trabajo.ambiente.style.opacity = String(0.34 * limitar(1 - Math.abs(distancia)));
      if (!trabajo.comparador) return;
      const avance = i < paso ? 1 : i === paso ? suavizar(limitar((parada - 0.1) / 0.8)) : 0;
      if (avance !== trabajo.avance) trabajo.comparador.dispatchEvent(new CustomEvent('comparador-posicion', { detail: 92 - 84 * avance }));
      trabajo.avance = avance;
    });
    activar(Math.round(centro));
  };

  // Persigue al scroll con un poco de inercia, para que también la rueda del ratón y el teclado se vean continuos
  const avanzar = (ahora) => {
    const meta = objetivo();
    pasos += (meta - pasos) * (1 - Math.exp(-Math.min(64, Math.max(0, ahora - instante)) / 85));
    instante = ahora;
    const quieto = Math.abs(meta - pasos) < 0.0006;
    if (quieto) pasos = meta;
    pintar();
    cuadro = quieto ? 0 : requestAnimationFrame(avanzar);
  };
  const despertar = () => {
    if (cuadro || !enEscena || objetivo() === pasos) return;
    instante = performance.now();
    cuadro = requestAnimationFrame(avanzar);
  };

  const colocar = () => {
    cancelAnimationFrame(cuadro);
    cuadro = 0;
    activo = -1;
    const estilo = getComputedStyle(escena);
    enEscena = ESCENA.matches && estilo.position === 'sticky';
    if (!enEscena) {
      trabajos.forEach(({ articulo, foto, texto, ambiente }) => {
        articulo.classList.remove('is-lejos', 'is-activo');
        [foto, texto, ambiente].forEach((elemento) => elemento.removeAttribute('style'));
      });
      return;
    }
    medidas = { tope: parseFloat(estilo.top) || 0, largo: Math.max(1, raiz.offsetHeight - escena.offsetHeight) };
    pasos = objetivo();
    pintar();
  };

  /** Lleva el scroll al trabajo, al principio de su parada. */
  const ir = (indice) => {
    const destino = limitar(indice, 0, total - 1) + PARADA * 0.08;
    const altura = scrollY + raiz.getBoundingClientRect().top - medidas.tope + (destino / recorrido(total)) * medidas.largo;
    // Lo atiende el scroll suave de movimiento.js; sin él, el del navegador
    if (document.dispatchEvent(new CustomEvent('desplazar-a', { detail: altura, cancelable: true }))) window.scrollTo({ top: altura, behavior: 'smooth' });
  };

  // En la ventana, en captura y sin dejarlo seguir: antes que el visor, que solo se abre con el trabajo del centro, y que
  // las anclas del scroll suave
  window.addEventListener('click', (evento) => {
    if (!enEscena || evento.button !== 0 || evento.metaKey || evento.ctrlKey || evento.shiftKey || evento.altKey) return;
    const pestana = pestanas.findIndex((enlace) => enlace.contains(evento.target));
    const indice = pestana >= 0 ? pestana : trabajos.findIndex(({ foto }) => foto.contains(evento.target));
    if (indice < 0 || (pestana < 0 && indice === activo)) return;
    evento.preventDefault();
    evento.stopPropagation();
    ir(indice);
  }, true);
  raiz.addEventListener('focusin', (evento) => {
    const indice = trabajos.findIndex(({ articulo }) => articulo.contains(evento.target));
    if (enEscena && indice >= 0 && indice !== activo) ir(indice);
  });

  // En el móvil también se pasa de trabajo deslizando a los lados, salvo sobre el comparador, que usa ese gesto
  let toque = null;
  escena.addEventListener('touchstart', (evento) => {
    const ocupado = trabajos[activo]?.comparador?.contains(evento.target) || tira?.contains(evento.target);
    toque = enEscena && !ocupado && evento.touches.length === 1 ? { x: evento.touches[0].clientX, y: evento.touches[0].clientY } : null;
  }, { passive: true });
  escena.addEventListener('touchend', (evento) => {
    if (!toque) return;
    const dx = evento.changedTouches[0].clientX - toque.x;
    const dy = evento.changedTouches[0].clientY - toque.y;
    toque = null;
    if (Math.abs(dx) > 48 && Math.abs(dx) > Math.abs(dy) * 1.5) ir(activo - Math.sign(dx));
  }, { passive: true });

  document.documentElement.classList.add('con-escena');
  raiz.style.setProperty('--recorrido', String(recorrido(total)));
  window.addEventListener('scroll', despertar, { passive: true });
  window.addEventListener('resize', colocar);
  window.addEventListener('load', colocar);
  ESCENA.addEventListener('change', colocar);
  colocar();
})();
