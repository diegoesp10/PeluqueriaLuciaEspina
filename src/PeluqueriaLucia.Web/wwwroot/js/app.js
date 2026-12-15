// Comportamiento común a todas las pantallas. Sin dependencias: funciona sin conexión a internet.
'use strict';

(() => {
  document.querySelectorAll('[data-imprimir]').forEach(b => b.addEventListener('click', () => window.print()));
  // ── Apariencia: automática, día o noche. Se recuerda en este navegador; el <head> la aplica antes de pintar ──
  const selectores = document.querySelectorAll('[data-selector-tema]');
  const leerTema = () => {
    try {
      return localStorage.getItem('tema') ?? 'auto';
    } catch {
      return 'auto';
    }
  };
  const aplicarTema = (tema) => {
    if (tema === 'dia' || tema === 'noche') document.documentElement.dataset.theme = tema;
    else delete document.documentElement.dataset.theme;
    selectores.forEach((selector) =>
      selector.querySelectorAll('[data-tema]').forEach((boton) =>
        boton.setAttribute('aria-checked', String(boton.dataset.tema === tema)),
      ),
    );
  };
  selectores.forEach((selector) =>
    selector.querySelectorAll('[data-tema]').forEach((boton) =>
      boton.addEventListener('click', () => {
        try {
          if (boton.dataset.tema === 'auto') localStorage.removeItem('tema');
          else localStorage.setItem('tema', boton.dataset.tema);
        } catch {
          // Sin almacenamiento (modo privado…): el cambio vale hasta recargar
        }
        aplicarTema(boton.dataset.tema);
      }),
    ),
  );
  aplicarTema(leerTema());

  // ── Alto de la cabecera de la web pública en --alto-cabecera: las pantallas que caben justo bajo ella (la reserva de
  //    citas) lo restan del alto de la ventana. Cambia con el ancho y el menú, así que se vuelve a medir al cambiar ──
  const cabecera = document.querySelector('[data-cabecera]');
  if (cabecera && 'ResizeObserver' in window) {
    new ResizeObserver(() =>
      document.documentElement.style.setProperty('--alto-cabecera', `${cabecera.offsetHeight}px`),
    ).observe(cabecera, { box: 'border-box' });
  }

  // ── Ruedita de ajustes de la web pública (details): se cierra al pulsar fuera o con Escape ──
  const ajustes = document.querySelector('[data-ajustes]');
  if (ajustes) {
    document.addEventListener('click', (evento) => {
      if (ajustes.open && !ajustes.contains(evento.target)) ajustes.open = false;
    });
    document.addEventListener('keydown', (evento) => {
      if (evento.key === 'Escape' && ajustes.open) {
        ajustes.open = false;
        ajustes.querySelector('summary')?.focus();
      }
    });
  }

  // ── Menú hamburguesa en móvil (panel y web pública). El botón [data-menu-abrir] abre el menú de su aria-controls;
  //    sin JavaScript se abre igual con su ancla (#menu-…) y la regla :target ──
  const botonMenu = document.querySelector('[data-menu-abrir]');
  const menu = botonMenu && document.getElementById(botonMenu.getAttribute('aria-controls'));
  if (menu && botonMenu) {
    const raiz = document.documentElement;
    // Hasta qué ancho se usa el menú: lo dice el botón (el panel, 1180px); la web pública, 900px
    const movil = matchMedia(`(max-width: ${botonMenu.dataset.menuHasta ?? '900px'})`);
    const textos = (() => {
      try {
        return JSON.parse(document.getElementById('textos-js')?.textContent ?? '{}');
      } catch {
        return {};
      }
    })();
    const abierto = () => raiz.classList.contains('menu-abierto');
    const enfocables = () =>
      [...menu.querySelectorAll('a[href], button:not([disabled]), input, select')].filter((e) => e.offsetParent !== null);
    const marcar = (estado) => {
      raiz.classList.toggle('menu-abierto', estado);
      botonMenu.setAttribute('aria-expanded', String(estado));
      // El botón con icono solo (hamburguesa) cambia su texto oculto; la pestaña «Menú» del panel lleva su nombre a la
      // vista y le basta aria-expanded
      const oculto = botonMenu.querySelector('.sr-only');
      const etiqueta = estado ? 'Cerrar menú' : 'Abrir menú';
      if (oculto) oculto.textContent = textos[etiqueta] ?? etiqueta;
      // El scroll suave de la web pública (movimiento.js) se detiene mientras el menú está abierto
      document.dispatchEvent(new CustomEvent('menu-cambio', { detail: { abierto: estado } }));
    };
    const abrir = () => {
      marcar(true);
      (menu.querySelector('.nav-item.is-active, [aria-current="page"]') ?? enfocables()[0])?.focus({ preventScroll: true });
    };
    const cerrar = (devolverFoco = true) => {
      if (!abierto()) return;
      marcar(false);
      if (devolverFoco) botonMenu.focus({ preventScroll: true });
    };

    botonMenu.addEventListener('click', (evento) => {
      evento.preventDefault();
      if (abierto()) cerrar();
      else abrir();
    });
    document.querySelectorAll('[data-menu-cerrar]').forEach((boton) =>
      boton.addEventListener('click', (evento) => {
        evento.preventDefault();
        cerrar();
      }),
    );
    // Al elegir una opción el menú se cierra; la página nueva carga sin él
    menu.addEventListener('click', (evento) => {
      if (evento.target.closest('a[href]:not([data-menu-cerrar])')) cerrar(false);
    });
    document.addEventListener('keydown', (evento) => {
      if (!abierto()) return;
      if (evento.key === 'Escape') {
        cerrar();
        return;
      }
      // El foco no sale del menú mientras está abierto
      if (evento.key !== 'Tab') return;
      const lista = enfocables();
      const primero = lista[0];
      const ultimo = lista[lista.length - 1];
      if (evento.shiftKey && document.activeElement === primero) {
        evento.preventDefault();
        ultimo.focus();
      } else if (!evento.shiftKey && document.activeElement === ultimo) {
        evento.preventDefault();
        primero.focus();
      }
    });
    // Al girar la tableta o ensanchar la ventana vuelve la barra lateral fija
    movil.addEventListener('change', () => cerrar(false));
    // Quien llegó con el ancla (sin JavaScript al principio) se queda con la URL limpia
    if (location.hash === `#${menu.id}`) history.replaceState(null, '', location.pathname + location.search);
    // Volver con «atrás» desde otra página no debe encontrar el menú abierto
    window.addEventListener('pageshow', () => marcar(false));
  }

  // ── Notificaciones: las de éxito se ocultan solas; las de advertencia y error se quedan hasta cerrarlas ──
  const cerrarToast = (toast) => {
    toast.classList.add('is-leaving');
    toast.addEventListener('transitionend', () => toast.remove(), { once: true });
  };

  // El éxito se va solo a los 7 s (con la ✕ se quita antes). Con el ratón o el foco encima espera, y al salir da 3 s más
  const DURACION_TOAST = 7000;
  const PROLONGACION_TOAST = 3000;
  document.querySelectorAll('.toast').forEach((toast) => {
    toast.querySelector('[data-cerrar-toast]')?.addEventListener('click', () => cerrarToast(toast));
    if (toast.dataset.persistente === 'true') return;
    let temporizador = setTimeout(() => cerrarToast(toast), DURACION_TOAST);
    const esperar = () => clearTimeout(temporizador);
    const seguir = () => {
      clearTimeout(temporizador);
      temporizador = setTimeout(() => cerrarToast(toast), PROLONGACION_TOAST);
    };
    toast.addEventListener('pointerenter', esperar);
    toast.addEventListener('pointerleave', seguir);
    toast.addEventListener('focusin', esperar);
    toast.addEventListener('focusout', seguir);
  });

  // ── Confirmación antes de quitar o borrar algo: <form data-confirmar="texto"> o, en un formulario con varios botones,
  //    <button data-confirmar="texto"> en el que la necesita. Opcionales: data-confirmar-titulo, data-confirmar-accion y
  //    data-confirmar-volver (el botón que no hace nada, «Cancelar» si no se indica).
  //    Va en la fase de captura: el aviso de carga y el bloqueo del doble envío no se activan hasta confirmar. ──
  const dialogo = document.getElementById('dialogo-confirmar');
  document.addEventListener(
    'submit',
    (evento) => {
      const form = evento.target;
      if (!(form instanceof HTMLFormElement) || !dialogo?.showModal || form.dataset.confirmado === 'true') return;
      const boton = evento.submitter;
      const origen = boton?.dataset.confirmar !== undefined ? boton : form.dataset.confirmar !== undefined ? form : null;
      if (!origen) return;
      evento.preventDefault();
      dialogo.querySelector('#dialogo-titulo').textContent = origen.dataset.confirmarTitulo ?? '¿Seguro?';
      dialogo.querySelector('#dialogo-texto').textContent = origen.dataset.confirmar;
      const aceptar = dialogo.querySelector('#dialogo-aceptar');
      aceptar.textContent = origen.dataset.confirmarAccion ?? 'Eliminar';
      aceptar.classList.toggle('is-destructive', !origen.hasAttribute('data-confirmar-primario'));
      dialogo.querySelector('[value="cancelar"]').textContent = origen.dataset.confirmarVolver ?? 'Cancelar';
      dialogo.returnValue = '';
      dialogo.showModal();
      dialogo.addEventListener(
        'close',
        () => {
          if (dialogo.returnValue !== 'confirmar') return;
          form.dataset.confirmado = 'true';
          // Con el botón pulsado, para que llegue su name/value (Estado=Oculta, accion=…)
          form.requestSubmit(boton && boton.form === form ? boton : undefined);
          delete form.dataset.confirmado;
        },
        { once: true },
      );
    },
    true,
  );

  // Fotos cuyo fichero ya no existe: se quitan para que se vea el icono de respaldo en vez de una imagen rota
  document.querySelectorAll('img[data-ocultar-si-falla]').forEach((img) => {
    const quitar = () => img.remove();
    if (img.complete && img.naturalWidth === 0) quitar();
    else img.addEventListener('error', quitar, { once: true });
  });

  // ── Filtros que se aplican al cambiar (radios, fechas) ──
  document.querySelectorAll('[data-enviar-al-cambiar]').forEach((control) => {
    control.addEventListener('change', () => control.form?.requestSubmit());
  });

  // Selector de mes: convierte «2026-10» en el primer día del mes y envía
  document.querySelectorAll('[data-mes-a-fecha]').forEach((control) => {
    control.addEventListener('change', () => {
      if (!control.value) return;
      control.form.elements.fecha.value = `${control.value}-01`;
      control.form.requestSubmit();
    });
  });

  // Buscador: busca solo cuando se deja de escribir un momento, y conserva el cursor al volver
  document.querySelectorAll('[data-buscar-al-escribir]').forEach((input) => {
    let espera;
    input.addEventListener('input', () => {
      clearTimeout(espera);
      espera = setTimeout(() => {
        sessionStorage.setItem('busqueda-foco', '1');
        input.form.requestSubmit();
      }, 350);
    });
    if (sessionStorage.getItem('busqueda-foco')) {
      sessionStorage.removeItem('busqueda-foco');
      input.focus();
      input.setSelectionRange(input.value.length, input.value.length);
    }
  });

  // Evita el doble envío de formularios (doble clic en «Cobrar», «Guardar»…)
  document.querySelectorAll('form[method="post"]').forEach((form) => {
    form.addEventListener('submit', (evento) => {
      if (evento.defaultPrevented) return;
      if (form.dataset.enviando === 'true') {
        evento.preventDefault();
        return;
      }
      form.dataset.enviando = 'true';
      setTimeout(() => delete form.dataset.enviando, 8000);
    });
  });
})();

/** Utilidades compartidas por los scripts de cada pantalla. */
const textosPagina = (() => {
  try {
    return JSON.parse(document.getElementById('textos-js')?.textContent ?? '{}');
  } catch {
    return {};
  }
})();

window.Peluqueria = {
  /** Idioma de la página («es» o «en»); viaja como «language» en todas las llamadas al servidor. */
  idioma: document.documentElement.lang === 'en' ? 'en' : 'es',

  /** Cultura para Intl (fechas, importes). */
  get cultura() {
    return this.idioma === 'en' ? 'en-GB' : 'es-ES';
  },

  /** Texto traducido que la página deja en #textos-js; si falta, el texto de respaldo. */
  texto(clave, respaldo = '') {
    return textosPagina[clave] ?? respaldo;
  },

  /** Ruta dentro del idioma actual: «/error/500» → «/en/error/500» en la web inglesa. */
  ruta(ruta) {
    return (document.documentElement.dataset.base ?? '') + ruta;
  },

  /**
   * POST de formulario a la API pública. Añade «language» y Accept-Language. Los errores graves del servidor
   * (5xx, 403, 404) llevan a la página de error del sitio; los de validación (400) y el límite (429) se devuelven
   * para mostrarlos junto al formulario.
   */
  async enviar(url, valores, { signal } = {}) {
    let respuesta;
    try {
      respuesta = await fetch(url, {
        method: 'POST',
        credentials: 'same-origin',
        signal,
        headers: { Accept: 'application/json', 'Accept-Language': this.idioma },
        body: new URLSearchParams({ ...valores, language: this.idioma }),
      });
    } catch (error) {
      if (error.name === 'AbortError') throw error;
      throw new Error(this.texto('sinConexion', 'No hay conexión con el salón.'));
    }
    if (respuesta.status >= 500 || respuesta.status === 403 || respuesta.status === 404) {
      window.location.assign(this.ruta(`/error/${respuesta.status}`));
      throw Object.assign(new Error('redirigido'), { name: 'AbortError' });
    }
    return respuesta;
  },


  /** Lee un importe escrito con coma o punto («12,50» o «12.50»). */
  leerImporte(texto) {
    const limpio = String(texto ?? '').replace(/[€\s]/g, '');
    if (!limpio) return 0;
    const ultimo = Math.max(limpio.lastIndexOf(','), limpio.lastIndexOf('.'));
    const normalizado =
      ultimo < 0 ? limpio : limpio.slice(0, ultimo).replace(/[.,]/g, '') + '.' + limpio.slice(ultimo + 1);
    const numero = Number(normalizado);
    return Number.isFinite(numero) ? numero : NaN;
  },

  /** Importe en céntimos enteros, para comparar sin errores de coma flotante. */
  centimos(importe) {
    return Math.round(importe * 100);
  },

  euros: new Intl.NumberFormat(document.documentElement.lang === 'en' ? 'en-GB' : 'es-ES', { style: 'currency', currency: 'EUR' }),

  /** Importe para un campo de texto: «12,50». */
  importeCampo(importe) {
    return importe.toFixed(2).replace('.', ',');
  },
};
