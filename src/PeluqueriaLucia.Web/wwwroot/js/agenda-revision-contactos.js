'use strict';

(() => {
  const clave = 'lucia-agenda-contactos-ignorados';
  const revision = document.querySelector('[data-revision-contactos]');
  const avisos = [...(revision?.querySelectorAll('[data-aviso-contacto]') ?? [])];
  const ignorados = new Set();

  try {
    const guardados = JSON.parse(localStorage.getItem(clave) ?? '[]');
    if (Array.isArray(guardados)) {
      for (const aviso of avisos) {
        const id = aviso.dataset.avisoContacto;
        if (guardados.includes(id)) ignorados.add(id);
      }
    }
  } catch { /* El aviso se puede ignorar durante la visita actual. */ }

  function guardar() {
    try {
      if (ignorados.size) localStorage.setItem(clave, JSON.stringify([...ignorados]));
      else localStorage.removeItem(clave);
    } catch { /* La selección sigue funcionando si el navegador bloquea el almacenamiento. */ }
  }

  guardar();
  if (!revision) return;

  const activos = revision.querySelector('[data-avisos-activos]');
  const archivados = revision.querySelector('[data-avisos-ignorados]');
  const resumen = archivados.querySelector('summary');

  function actualizarPaneles() {
    activos.hidden = ignorados.size === avisos.length;
    archivados.hidden = ignorados.size === 0;
    if (archivados.hidden) archivados.open = false;
  }

  for (const aviso of avisos) {
    const id = aviso.dataset.avisoContacto;
    const boton = aviso.querySelector('[data-ignorar-aviso]');
    boton.hidden = false;

    function mover() {
      const ignorado = ignorados.has(id);
      const destino = ignorado ? archivados : activos;
      if (aviso.parentElement !== destino) destino.append(aviso);
      boton.textContent = ignorado ? 'Volver a mostrar' : 'Ignorar aviso';
    }

    mover();
    boton.addEventListener('click', () => {
      if (!ignorados.delete(id)) ignorados.add(id);
      guardar();
      mover();
      actualizarPaneles();
      (ignorados.has(id) && !archivados.open ? resumen : boton).focus();
    });
  }

  actualizarPaneles();
})();
