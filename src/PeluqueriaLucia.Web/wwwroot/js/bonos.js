(() => {
  // Editor de bonos: cuenta los servicios elegidos, pinta los huecos (llenos, por elegir o de más) y el precio sugerido, y
  // añade o quita filas. Sin JavaScript, el formulario trae una fila vacía y funciona igual.
  const editor = document.querySelector('[data-bono-editor]');
  if (editor) {
    const lista = editor.querySelector('[data-bono-componentes]');
    const plantilla = editor.querySelector('[data-bono-plantilla]');
    const total = editor.querySelector('[data-bono-total]');
    const resumen = editor.querySelector('[data-bono-resumen]');
    const huecos = editor.querySelector('[data-bono-huecos]');
    const precio = editor.querySelector('[data-bono-precio]');
    const anadir = editor.querySelector('[data-bono-anadir]');
    const euros = new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'EUR' });
    const MAXIMO = 100;
    const filas = () => [...lista.querySelectorAll('[data-bono-componente]')];
    const servicios = (n) => (n === 1 ? '1 servicio' : `${n} servicios`);

    const leer = () => filas().reduce((suma, fila) => {
      const servicio = fila.querySelector('[data-bono-servicio]');
      const veces = Math.max(0, Number.parseInt(fila.querySelector('[data-bono-cantidad]').value, 10) || 0);
      if (servicio.value) {
        suma.elegidos += veces;
        suma.precio += veces * (Number.parseFloat(servicio.selectedOptions[0]?.dataset.precio) || 0);
      }
      return suma;
    }, { elegidos: 0, precio: 0 });

    // Los nombres van siempre seguidos (Componentes[0], [1]…) para que el servidor los lea todos
    const numerar = () => filas().forEach((fila, i) =>
      fila.querySelectorAll('[name^="Componentes["]').forEach((campo) => {
        campo.name = campo.name.replace(/^Componentes\[[^\]]*\]/, `Componentes[${i}]`);
      }));

    const pintar = () => {
      const { elegidos, precio: suma } = leer();
      const fijado = Number.parseInt(total.value, 10);
      const cuantos = fijado > 0 ? fijado : elegidos;
      const faltan = Math.max(0, cuantos - elegidos);
      const sobran = Math.max(0, elegidos - cuantos);
      resumen.textContent = cuantos === 0 ? 'Aún sin servicios'
        : sobran > 0 ? `${elegidos} elegidos: sobran ${sobran}`
        : faltan > 0 ? `${elegidos} de ${cuantos} elegidos · faltan ${faltan}` : servicios(cuantos);
      resumen.classList.toggle('texto-aviso', faltan > 0 || sobran > 0);
      huecos.replaceChildren(...Array.from({ length: Math.min(Math.max(cuantos, elegidos), MAXIMO) }, (_, i) => {
        const hueco = document.createElement('span');
        if (i < elegidos) hueco.className = i < cuantos ? 'lleno' : 'sobra';
        return hueco;
      }));
      precio.textContent = euros.format(suma);
    };

    anadir.hidden = false;
    anadir.addEventListener('click', () => {
      const nueva = plantilla.content.firstElementChild.cloneNode(true);
      lista.append(nueva);
      numerar();
      pintar();
      nueva.querySelector('[data-bono-servicio]').focus();
    });

    lista.addEventListener('click', (evento) => {
      const quitar = evento.target.closest('[data-bono-quitar]');
      if (!quitar) return;
      const fila = quitar.closest('[data-bono-componente]');
      if (filas().length > 1) {
        fila.remove();
      } else {
        fila.querySelector('[data-bono-servicio]').value = '';
        fila.querySelector('[data-bono-cantidad]').value = '1';
      }
      numerar();
      pintar();
    });

    editor.addEventListener('input', pintar);
    editor.addEventListener('change', pintar);
    numerar();
    pintar();
  }

  // Dar un bono: al elegirlo se escribe su precio sugerido, salvo que ya se haya escrito otro a mano
  for (const formulario of document.querySelectorAll('[data-dar-bono]')) {
    const bono = formulario.querySelector('[data-dar-bono-elegir]');
    const precio = formulario.querySelector('[data-dar-bono-precio]');
    let escrito = false;
    precio.addEventListener('input', () => { escrito = precio.value.trim() !== ''; });
    bono.addEventListener('change', () => {
      if (!escrito) precio.value = bono.selectedOptions[0]?.dataset.precio ?? '';
    });
  }
})();
