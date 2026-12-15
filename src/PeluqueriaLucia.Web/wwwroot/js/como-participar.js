// «Cómo participar» de los sorteos de la web pública. Cada enlace [data-como-participar] lleva al apartado del tablero que
// lo explica; con JavaScript abre en su lugar la hoja (un <dialog> modal) sin salir de la página. La hoja se cierra con
// Escape, con la ✕ (form method="dialog") o tocando fuera, y el foco vuelve al enlace que la abrió.
'use strict';

(() => {
  const enlaces = document.querySelectorAll('[data-como-participar]');
  if (!enlaces.length || !window.HTMLDialogElement) return;

  let origen = null;

  for (const enlace of enlaces) {
    const hoja = document.getElementById(enlace.dataset.comoParticipar);
    if (!hoja) continue;
    enlace.setAttribute('aria-haspopup', 'dialog');
    enlace.setAttribute('aria-controls', hoja.id);
    enlace.addEventListener('click', (evento) => {
      // Abrir en otra pestaña (Ctrl, Cmd, rueda…) sigue llevando al tablero
      if (evento.defaultPrevented || evento.button !== 0 || evento.metaKey || evento.ctrlKey || evento.shiftKey || evento.altKey) return;
      evento.preventDefault();
      if (hoja.open) return;
      origen = enlace;
      hoja.showModal();
    });
  }

  for (const hoja of document.querySelectorAll('[data-hoja-sorteo]')) {
    // La hoja no tiene relleno propio: un clic sobre el <dialog> en sí es un clic en el fondo. Solo cierra si también se
    // pulsó en el fondo, para que seleccionar el texto arrastrando hasta fuera no la cierre.
    let pulsadoEnElFondo = false;
    hoja.addEventListener('pointerdown', (evento) => {
      pulsadoEnElFondo = evento.target === hoja;
    });
    hoja.addEventListener('click', (evento) => {
      if (pulsadoEnElFondo && evento.target === hoja) hoja.close();
      pulsadoEnElFondo = false;
    });
    hoja.addEventListener('close', () => {
      // Si el aviso flotante se cerró mientras tanto, el enlace ya no está en la página
      if (origen?.isConnected) origen.focus();
      origen = null;
    });
  }
})();
