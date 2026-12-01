// Tablero del sorteo: buscar un número o un nombre, enseñar solo los libres o los ocupados, ver quién tiene cada número
// (y apuntar uno libre) y ponerlo a pantalla completa para enseñarlo en el salón. Sin JavaScript el tablero se ve igual,
// con el número y el nombre corto en cada casilla.
(() => {
  const pantalla = document.querySelector('[data-tablero]');
  if (!pantalla) return;
  let contenido = pantalla.querySelector('[data-tablero-contenido]');
  const nombres = new WeakMap();
  let buscando;
  let guardando = null;

  /** Sin tildes ni mayúsculas, para buscar «maria» y encontrar «María». */
  const normalizar = (texto) => (texto ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();

  // ── Filtro (todos, libres, ocupados) y búsqueda ──
  const buscar = () => contenido.querySelector('[data-tablero-buscar]');
  const filtrar = (desplazar = false) => {
    const tablero = contenido.querySelector('[data-tablero-celdas]');
    if (!tablero) return;
    const filtro = contenido.querySelector('[data-tablero-filtro]:checked')?.value ?? 'todos';
    tablero.dataset.filtro = filtro;
    const consulta = normalizar(buscar()?.value);
    const numeroBuscado = /^\d+$/.test(consulta) ? Number(consulta) : null;
    let coincidencias = 0;
    let primera = null;
    for (const celda of tablero.querySelectorAll('.tablero-celda')) {
      const libre = celda.dataset.estado === 'is-libre';
      const visible = filtro === 'todos' || (filtro === 'libres' ? libre : !libre);
      if (consulta && numeroBuscado === null && !nombres.has(celda)) nombres.set(celda, normalizar(celda.dataset.nombre));
      const coincide = visible && consulta.length > 0 &&
        (numeroBuscado !== null ? Number(celda.dataset.numero) === numeroBuscado : nombres.get(celda).includes(consulta));
      celda.classList.toggle('is-coincide', coincide);
      if (coincide) {
        coincidencias += 1;
        primera ??= celda;
      }
    }
    tablero.classList.toggle('is-buscando', consulta.length > 0);
    contenido.querySelector('[data-tablero-resultado]').textContent = consulta.length === 0 ? ''
      : coincidencias === 0 ? 'Ningún número coincide.'
      : coincidencias === 1 ? '1 número coincide.' : `${coincidencias} números coinciden.`;
    if (desplazar) primera?.scrollIntoView({ block: 'nearest' });
  };
  pantalla.addEventListener('input', (evento) => {
    if (!evento.target.matches('[data-tablero-buscar]')) return;
    cancelAnimationFrame(buscando);
    buscando = requestAnimationFrame(() => filtrar(true));
  });
  pantalla.addEventListener('change', (evento) => {
    if (evento.target.matches('[data-tablero-filtro]')) filtrar();
  });

  // ── Quién tiene cada número ──
  const dialogo = document.querySelector('[data-tablero-dialogo]');
  const textos = { 'is-libre': 'Libre', 'is-ocupado': 'Ocupado', 'is-ganador': '¡Ganador!', 'is-gano-antes': 'Salió en un sorteo anterior' };
  const abrir = (celda) => {
    if (!dialogo?.showModal || dialogo.open) return;
    const libre = celda.dataset.estado === 'is-libre';
    const numero = celda.dataset.numeroVisible;
    dialogo.querySelector('[data-dialogo-numero]').textContent = numero;
    dialogo.querySelector('[data-dialogo-numero]').className = `tablero-bola ${celda.dataset.estado}`;
    dialogo.querySelector('[data-dialogo-titulo]').textContent = libre
      ? `El número ${numero} está libre`
      : celda.dataset.nombre || `Número ${numero} (sin nombre)`;
    dialogo.querySelector('[data-dialogo-estado]').textContent = libre ? 'Nadie lo tiene todavía.' : `Número ${numero} · ${textos[celda.dataset.estado] ?? ''}`;
    const contacto = dialogo.querySelector('[data-dialogo-contacto]');
    contacto.textContent = celda.dataset.contacto ?? '';
    contacto.hidden = libre || !celda.dataset.contacto;
    const ficha = dialogo.querySelector('[data-dialogo-ficha]');
    if (celda.dataset.ficha) ficha.href = celda.dataset.ficha;
    ficha.hidden = !celda.dataset.ficha;
    dialogo.querySelector('[data-dialogo-ocupado]').hidden = libre;
    const apuntar = dialogo.querySelector('[data-dialogo-libre]');
    if (apuntar) apuntar.hidden = !libre || contenido.dataset.abierto !== 'true';
    dialogo.querySelector('[data-dialogo-cerrado]').hidden = !libre || contenido.dataset.abierto === 'true';
    const campo = dialogo.querySelector('[data-dialogo-campo-numero]');
    if (campo) campo.value = celda.dataset.numero;
    dialogo.showModal();
    if (apuntar && !apuntar.hidden) {
      apuntar.elements.nombre.value = '';
      apuntar.querySelector('[data-tablero-mensaje]').textContent = '';
      apuntar.elements.nombre.focus();
    }
  };
  pantalla.addEventListener('click', (evento) => {
    const celda = evento.target.closest('.tablero-celda');
    if (celda && contenido.contains(celda)) abrir(celda);
  });
  // Un clic fuera de la hoja la cierra
  dialogo?.addEventListener('click', (evento) => {
    if (evento.target === dialogo && !dialogo.contains(guardando)) dialogo.close();
  });
  dialogo?.addEventListener('cancel', (evento) => {
    if (dialogo.contains(guardando)) evento.preventDefault();
  });
  dialogo?.querySelector('form[method="dialog"]').addEventListener('submit', (evento) => {
    if (dialogo.contains(guardando)) evento.preventDefault();
  });

  function resaltar(id) {
    const celda = document.getElementById(id);
    if (!celda || !contenido.contains(celda) || celda.getClientRects().length === 0) return false;
    celda.classList.add('is-recien');
    celda.scrollIntoView({ block: 'nearest' });
    return true;
  }
  if (location.hash.startsWith('#n-')) resaltar(location.hash.slice(1));

  // El mismo POST sirve con y sin JavaScript. Con JavaScript devuelve solo el contenido que ha cambiado.
  for (const formulario of document.querySelectorAll('[data-tablero-talonario], [data-tablero-apuntar]')) {
    const boton = formulario.querySelector('[type="submit"]');
    const mensaje = formulario.querySelector('[data-tablero-mensaje]');
    const hasta = formulario.elements.hasta;
    hasta?.addEventListener('input', () => {
      hasta.removeAttribute('aria-invalid');
      mensaje.textContent = '';
    });
    formulario.addEventListener('submit', async (evento) => {
      if (evento.defaultPrevented || !window.fetch) return;
      evento.preventDefault();
      if (guardando) return;
      guardando = formulario;
      const datos = new FormData(formulario);
      mensaje.textContent = '';
      if (hasta) hasta.readOnly = true;
      boton.disabled = true;
      boton.classList.add('is-cargando');
      boton.setAttribute('aria-busy', 'true');

      try {
        const respuesta = await fetch(formulario.action, {
          method: 'POST', body: datos, redirect: 'error', silencioso: true,
          headers: { 'X-Tablero-Parcial': '1', Accept: 'application/json, text/html' },
        });
        if (respuesta.status === 401 || respuesta.status === 403) {
          window.SesionAdministrador?.expulsar();
          return;
        }
        if (respuesta.status === 422) {
          const error = await respuesta.json();
          mensaje.classList.add('field-validation-error');
          mensaje.textContent = error.mensaje;
          if (hasta && error.campo === 'hasta') hasta.setAttribute('aria-invalid', 'true');
          return;
        }
        if (!respuesta.ok) throw new Error('No se pudo leer el tablero.');
        const pagina = new DOMParser().parseFromString(await respuesta.text(), 'text/html');
        const actualizado = pagina.querySelector('[data-tablero-contenido]');
        if (!actualizado) throw new Error('Falta el tablero en la respuesta.');

        const consulta = buscar()?.value ?? '';
        const filtro = contenido.querySelector('[data-tablero-filtro]:checked')?.value;
        contenido.replaceWith(actualizado);
        contenido = actualizado;
        if (buscar()) buscar().value = consulta;
        for (const radio of contenido.querySelectorAll('[data-tablero-filtro]')) {
          if (radio.value === filtro) radio.checked = true;
        }
        if (consulta || (filtro && filtro !== 'todos')) filtrar();

        if (formulario.matches('[data-tablero-apuntar]')) {
          dialogo.close();
          pantalla.querySelector('[data-tablero-mensaje]').textContent = actualizado.dataset.mensaje;
          const id = `n-${datos.get('numero')}`;
          const foco = resaltar(id) ? document.getElementById(id) : buscar();
          foco?.focus({ preventScroll: true });
        } else {
          hasta.value = actualizado.dataset.hasta ?? '';
          hasta.removeAttribute('aria-invalid');
          mensaje.classList.remove('field-validation-error');
          mensaje.textContent = actualizado.dataset.mensaje;
        }
      } catch {
        mensaje.classList.add('field-validation-error');
        mensaje.textContent = 'No se pudo confirmar el guardado. Recarga el tablero para comprobar el resultado.';
      } finally {
        guardando = null;
        if (hasta) hasta.readOnly = false;
        boton.disabled = false;
        boton.classList.remove('is-cargando');
        boton.removeAttribute('aria-busy');
      }
    });
  }

  // ── Pantalla completa, para enseñarlo en el salón ──
  const boton = document.querySelector('[data-tablero-pantalla]');
  if (boton && pantalla?.requestFullscreen && document.fullscreenEnabled) {
    boton.hidden = false;
    const texto = boton.querySelector('span');
    boton.addEventListener('click', () => {
      if (document.fullscreenElement) document.exitFullscreen();
      else pantalla.requestFullscreen().catch(() => {});
    });
    pantalla.querySelector('[data-tablero-salir]')?.addEventListener('click', () => document.exitFullscreen?.());
    document.addEventListener('fullscreenchange', () => {
      const completa = document.fullscreenElement === pantalla;
      pantalla.classList.toggle('is-completa', completa);
      if (texto) texto.textContent = completa ? 'Salir de pantalla completa' : 'Pantalla completa';
    });
  }
})();
