// Nueva visita: los bonos activos del cliente elegido (_BonosActivos.cshtml). Cada «Descontar» es una casilla ConBono, y el
// servicio de la lista lleva un botón que hace lo mismo.
'use strict';

window.BonosVisita = (() => {
  /**
   * fila(servicioId): su fila en la lista de servicios. alCambiar(servicioId, conBono, seCobra): seCobra distingue
   * «Cobrarlo aparte» de deshacer el descuento.
   */
  function montar(form, { fila, alCambiar }) {
    const panel = form.querySelector('[data-bonos-visita]');
    const plantilla = form.querySelector('[data-bono-boton]');
    if (!panel || !plantilla) return null;
    const botones = new Map();
    let peticion;

    const casillas = () => [...panel.querySelectorAll('[name="ConBono"]')];
    const casilla = (servicioId) => casillas().find((c) => c.value === String(servicioId));

    const cambiar = (c, conBono, seCobra = false) => {
      c.checked = conBono;
      rotular(c);
      alCambiar(c.value, conBono, seCobra);
    };
    const rotular = (c) => {
      const texto = botones.get(c.value)?.querySelector('span');
      if (texto) texto.textContent = c.checked ? 'Cobrarlo aparte' : `Pagar con bono · ${c.dataset.quedan}`;
    };

    const preparar = () => casillas().forEach((c) => {
      const boton = plantilla.content.firstElementChild.cloneNode(true);
      boton.addEventListener('click', () => cambiar(c, !c.checked, c.checked));
      fila(c.value)?.querySelector('.row-main').append(boton);
      botones.set(c.value, boton);
      rotular(c);
      c.addEventListener('change', () => cambiar(c, c.checked));
    });

    const vaciar = () => {
      peticion?.abort();
      casillas().filter((c) => c.checked).forEach((c) => cambiar(c, false));
      botones.forEach((boton) => boton.remove());
      botones.clear();
      panel.replaceChildren();
    };

    async function cargar(clienteId) {
      vaciar();
      peticion = new AbortController();
      const { signal } = peticion;
      try {
        const respuesta = await fetch(`${panel.dataset.url}?clienteId=${encodeURIComponent(clienteId)}`, {
          signal, headers: { Accept: 'application/json, text/html' }, silencioso: true,
        });
        if (respuesta.status === 401 || respuesta.status === 403) {
          window.SesionAdministrador?.expulsar();
          return;
        }
        if (!respuesta.ok) throw new Error(String(respuesta.status));
        const pagina = new DOMParser().parseFromString(await respuesta.text(), 'text/html');
        if (signal.aborted) return;
        panel.replaceChildren(...pagina.body.children);
        preparar();
      } catch {
        if (signal.aborted) return;
        // Sin este aviso se cobraría un servicio que ya está pagado
        const aviso = document.createElement('p');
        aviso.className = 'field-validation-error';
        aviso.textContent = 'No se ha podido comprobar si tiene bono. Pulsa «Cambiar» y vuelve a elegir el cliente.';
        panel.replaceChildren(aviso);
      }
    }

    preparar();
    return {
      cargar,
      vaciar,
      pagado: (servicioId) => casilla(servicioId)?.checked ?? false,
      quitar(servicioId) {
        const c = casilla(servicioId);
        if (c?.checked) cambiar(c, false);
      },
    };
  }

  return { montar };
})();
