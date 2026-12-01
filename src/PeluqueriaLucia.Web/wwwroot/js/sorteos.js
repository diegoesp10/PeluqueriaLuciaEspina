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
        numero.value = nuevo.value = numeroActual.textContent = datos.editarNumero;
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

  // ── Ganador recién sorteado: ruleta y confeti ─────────────────────────────
  const tarjeta = document.querySelector('[data-revelar="true"]');
  if (!tarjeta) return;

  const contenido = tarjeta.querySelector('[data-ganador-contenido]');
  const ruleta = tarjeta.querySelector('[data-ruleta]');
  const nombre = ruleta.querySelector('[data-ruleta-nombre]');
  const confeti = tarjeta.querySelector('[data-confeti]');
  let nombres = [];
  try {
    nombres = JSON.parse(tarjeta.dataset.nombres || '[]');
  } catch {
    nombres = [];
  }

  const celebrar = () => {
    tarjeta.classList.add('is-revelado');
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const colores = ['var(--accent)', 'var(--pink)', 'var(--orange)', 'var(--green)', 'var(--blue)', 'var(--purple)'];
    for (let i = 0; i < 42; i++) {
      const pieza = document.createElement('i');
      pieza.style.setProperty('--x', `${Math.round(Math.random() * 100)}%`);
      pieza.style.setProperty('--giro', `${Math.round(Math.random() * 720 - 360)}deg`);
      pieza.style.setProperty('--retraso', `${Math.round(Math.random() * 350)}ms`);
      pieza.style.setProperty('--caida', `${Math.round(900 + Math.random() * 900)}ms`);
      pieza.style.background = colores[i % colores.length];
      confeti.append(pieza);
    }
    setTimeout(() => confeti.replaceChildren(), 2600);
  };

  if (nombres.length < 2 || matchMedia('(prefers-reduced-motion: reduce)').matches) {
    celebrar();
    return;
  }

  // La ruleta pasa nombres cada vez más despacio y se para en el del ganador
  contenido.hidden = true;
  ruleta.hidden = false;
  tarjeta.scrollIntoView({ block: 'center', behavior: 'smooth' });
  let paso = 0;
  let espera = 55;
  const girar = () => {
    nombre.textContent = nombres[paso % nombres.length];
    nombre.classList.remove('is-paso');
    void nombre.offsetWidth;
    nombre.classList.add('is-paso');
    paso++;
    espera *= 1.09;
    if (espera < 420) {
      setTimeout(girar, espera);
      return;
    }
    nombre.textContent = tarjeta.dataset.ganador;
    setTimeout(() => {
      ruleta.hidden = true;
      contenido.hidden = false;
      celebrar();
    }, 650);
  };
  girar();
})();
