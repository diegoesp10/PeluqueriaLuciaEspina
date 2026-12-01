// Sorteo: añadir participantes con el buscador de clientes (combo-clientes.js) y, recién sorteado, descubrir al ganador
// con una ruleta de nombres que se va frenando y un poco de confeti. Sin animaciones si el sistema pide reducir movimiento.
'use strict';

(() => {
  // ── Participantes: elegir una sugerencia la añade al momento ──────────────
  const agregar = document.querySelector('[data-participante-agregar]');
  if (agregar && window.ComboClientes) {
    const id = agregar.querySelector('[data-cliente-id]');
    const combo = window.ComboClientes.montar(agregar.querySelector('[data-combo]'), {
      alElegir: (cliente) => {
        id.value = cliente.id;
        agregar.requestSubmit();
      },
    });
    // Enter sin sugerencia elegida no envía el formulario vacío
    agregar.addEventListener('submit', (e) => {
      if (!id.value) {
        e.preventDefault();
        combo?.enfocar();
      }
    });
  }

  const editor = document.getElementById('sorteo-editor-numero');
  if (editor?.showModal) {
    const enlaces = [...document.querySelectorAll('[data-editar-numero]')];
    const formulario = editor.querySelector('form');
    const numero = formulario.elements.numero;
    const nuevo = formulario.elements.nuevo;
    const nombre = formulario.elements.nombre;
    const campoNombre = editor.querySelector('[data-editar-nombre]');
    const numeroActual = editor.querySelector('[data-numero-actual]');
    const participante = editor.querySelector('#sorteo-editor-participante');
    const error = editor.querySelector('#sorteo-editor-error');
    let origen;
    let guardando = false;

    function mostrar(enlace) {
      origen = enlace;
      editor.showModal();
      const campo = nombre.matches('[aria-invalid="true"]') ? nombre : nuevo;
      campo.focus();
      campo.select();
    }

    for (const enlace of enlaces) {
      enlace.addEventListener('click', (evento) => {
        if (evento.defaultPrevented || evento.button !== 0 || evento.metaKey || evento.ctrlKey || evento.shiftKey || evento.altKey) return;
        evento.preventDefault();
        if (editor.open) return;

        const datos = enlace.dataset;
        const manual = datos.numeroManual === 'true';
        numero.value = datos.editarNumero;
        nuevo.value = numeroActual.textContent = datos.numeroVisible;
        participante.textContent = datos.nombre || (manual ? 'Papeleta sin nombre' : 'Cliente');
        campoNombre.hidden = nombre.disabled = !manual;
        nombre.value = manual ? datos.nombre || '' : '';
        error.hidden = true;
        for (const campo of [nuevo, nombre]) {
          campo.removeAttribute('aria-invalid');
          campo.removeAttribute('aria-describedby');
        }
        mostrar(enlace);
      });
    }

    editor.addEventListener('click', (evento) => {
      if (evento.target !== editor && !evento.target.closest('[data-cerrar-editor]')) return;
      evento.preventDefault();
      if (!guardando) editor.close();
    });
    editor.addEventListener('cancel', (evento) => {
      if (guardando) evento.preventDefault();
    });
    editor.addEventListener('close', () => {
      if (!editor.open) origen?.focus();
    });
    formulario.addEventListener('submit', (evento) => {
      if (guardando) evento.preventDefault();
      guardando = true;
    });
    window.addEventListener('pageshow', () => { guardando = false; });

    if (editor.open) {
      // El servidor deja visible el formulario si se abrió vía enlace o hay un error de guardado.
      editor.close();
      mostrar(enlaces.find((enlace) => enlace.dataset.editarNumero === numero.value));
    }
  }

  const aviso = document.querySelector('[data-sorteo-aviso]');
  if (aviso) {
    const boton = aviso.querySelector('[data-copiar-aviso]');
    const texto = aviso.querySelector('textarea');
    const estado = aviso.querySelector('[data-aviso-copiado]');
    boton.hidden = false;
    boton.addEventListener('click', async () => {
      if (!texto.reportValidity()) return;
      estado.hidden = false;
      try {
        await navigator.clipboard.writeText(texto.value);
        estado.textContent = 'Mensaje copiado. Ya puedes pegarlo donde quieras enviarlo.';
      } catch {
        texto.focus();
        texto.select();
        estado.textContent = 'Texto seleccionado. Cópialo para enviarlo por tu cuenta.';
      }
    });
  }

  // El servidor ya ha guardado la extracción. La ruleta presenta ese resultado.
  const presentacion = document.querySelector('[data-sorteo-presentacion]');
  if (!presentacion?.showModal) return;
  const extraccion = presentacion.querySelector('[data-sorteo-extraccion]');
  const resultado = presentacion.querySelector('[data-sorteo-resultado]');
  const confeti = presentacion.querySelector('[data-confeti]');
  const progreso = extraccion.querySelector('progress');
  const papeletas = JSON.parse(presentacion.dataset.papeletas);
  const filas = [...extraccion.querySelectorAll('.sorteo-papeleta')].map((fila) => ({
    numero: fila.querySelector('[data-papeleta-numero]'), nombre: fila.querySelector('[data-papeleta-nombre]'),
  }));
  const toma = document.createComment('Aviso del ganador');
  const movimientoReducido = matchMedia('(prefers-reduced-motion: reduce)');
  let espera;

  function celebrar() {
    if (movimientoReducido.matches) return;
    const colores = ['var(--accent)', 'var(--pink)', 'var(--orange)', 'var(--green)', 'var(--blue)', 'var(--purple)'];
    for (let i = 0; i < 32; i++) {
      const pieza = document.createElement('i');
      pieza.style.setProperty('--x', `${Math.round(Math.random() * 100)}%`);
      pieza.style.setProperty('--giro', `${Math.round(Math.random() * 720 - 360)}deg`);
      pieza.style.setProperty('--retraso', `${Math.round(Math.random() * 350)}ms`);
      pieza.style.setProperty('--caida', `${Math.round(900 + Math.random() * 900)}ms`);
      pieza.style.background = colores[i % colores.length];
      confeti.append(pieza);
    }
    setTimeout(() => confeti.replaceChildren(), 2600);
  }

  function revelar() {
    if (!presentacion.open || !resultado.hidden) return;
    clearTimeout(espera);
    if (aviso) {
      aviso.before(toma);
      resultado.querySelector('[data-presentacion-aviso]').append(aviso);
    }
    extraccion.hidden = true;
    resultado.hidden = false;
    const titulo = resultado.querySelector('h2');
    presentacion.setAttribute('aria-labelledby', titulo.id);
    titulo.focus();
    celebrar();
  }

  function cerrarPresentacion() {
    clearTimeout(espera);
    presentacion.close();
    if (aviso && toma.parentNode) toma.replaceWith(aviso);
    document.querySelector('#ganador h2')?.focus();
  }

  extraccion.querySelector('[data-ver-resultado]').addEventListener('click', revelar);
  resultado.querySelector('[data-cerrar-presentacion]').addEventListener('click', cerrarPresentacion);
  presentacion.addEventListener('cancel', (evento) => {
    evento.preventDefault();
    cerrarPresentacion();
  });

  presentacion.showModal();
  if (papeletas.length < 2 || movimientoReducido.matches) {
    revelar();
    return;
  }
  extraccion.querySelector('h2').focus();

  const pasos = 24;
  let paso = 0;
  function pintar(fila, papeleta) {
    fila.numero.textContent = papeleta.numero ? `Nº ${papeleta.numero}` : '';
    fila.nombre.textContent = papeleta.nombre;
  }

  function girar() {
    if (!presentacion.open) return;
    filas.forEach((fila, i) => pintar(fila, papeletas[(paso + i) % papeletas.length]));
    paso++;
    progreso.value = paso / pasos * 100;
    if (paso < pasos) {
      espera = setTimeout(girar, 44 + 290 * (paso / pasos) ** 3);
      return;
    }
    pintar(filas[1], { numero: presentacion.dataset.numeroGanador, nombre: presentacion.dataset.nombreGanador });
    extraccion.querySelector('.sorteo-papeleta-activa').classList.add('sorteo-papeleta-ganadora');
    espera = setTimeout(revelar, 600);
  }
  girar();
})();
