// Cita desde la web pública (/citas): al escribir los datos se dice si quien pide la cita ya tiene ficha en el salón.
// · En cuanto hay un móvil válido y los apellidos (o el correo), se pregunta al servidor ([data-url-reconocer]). Responde
//   solo sí o no, con el móvil y los apellidos o el correo de una misma ficha: ningún dato de la ficha llega aquí.
// · Sí: la cita se guardará en su ficha al confirmarla. No (o datos dudosos): se creará una ficha nueva, o el salón la
//   unirá a la suya si se parece a otra.
// · Es solo una ayuda: si falla o se supera el límite de consultas, no se enseña nada y la reserva sigue igual.
'use strict';

(() => {
  const form = document.querySelector('form.agenda-formulario[data-url-reconocer]');
  const estado = form?.querySelector('[data-ficha-estado]');
  if (!form || !estado || !window.Peluqueria) return;
  const { texto } = window.Peluqueria;
  const campo = (nombre) => form.elements.namedItem('Formulario.' + nombre);
  const telefono = campo('Telefono'), apellido = campo('Apellido'), correo = campo('Correo');
  let ultima = '', peticion, espera;

  // Las mismas reglas que el servidor (AgendaService.NormalizarTelefono y NormalizarCorreo), para no preguntar en balde
  const movil = () => {
    let n = telefono.value.replace(/[ ()-]/g, '');
    if (n.startsWith('0034')) n = '+34' + n.slice(4);
    if (/^[67][0-9]{8}$/.test(n)) n = '+34' + n;
    return /^\+34[67][0-9]{8}$/.test(n) ? n : null;
  };
  const email = () => {
    const valor = correo.value.trim();
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(valor) ? valor : '';
  };

  const ocultar = () => {
    estado.hidden = true;
    estado.textContent = '';
    delete estado.dataset.estado;
  };
  const mostrar = (reconocido) => {
    estado.dataset.estado = reconocido ? 'reconocida' : 'nueva';
    estado.textContent = reconocido
      ? texto('fichaReconocida', 'Ya eres cliente del salón: guardaremos la cita en tu ficha.')
      : texto('fichaNueva', 'No te encontramos con estos datos: si es tu primera cita, crearemos tu ficha al confirmarla.');
    estado.hidden = false;
  };

  async function comprobar() {
    const datos = { telefono: movil() ?? '', apellido: apellido.value.trim(), correo: email() };
    if (!datos.telefono || (!datos.apellido && !datos.correo)) {
      ultima = '';
      peticion?.abort();
      ocultar();
      return;
    }
    const clave = `${datos.telefono}|${datos.apellido.toLowerCase()}|${datos.correo.toLowerCase()}`;
    if (clave === ultima) return;
    ultima = clave;
    peticion?.abort();
    peticion = new AbortController();
    try {
      const respuesta = await window.Peluqueria.enviar(form.dataset.urlReconocer, {
        ...datos, __RequestVerificationToken: form.elements.namedItem('__RequestVerificationToken').value,
      }, { signal: peticion.signal });
      if (!respuesta.ok) throw new Error(String(respuesta.status));
      const { reconocido } = await respuesta.json();
      if (clave === ultima) mostrar(reconocido === true);
    } catch (error) {
      if (error.name === 'AbortError') return;
      // Sin respuesta no se dice nada: se volverá a preguntar al cambiar algún dato
      ultima = '';
      ocultar();
    }
  }

  // Al salir de un campo, enseguida; mientras se escribe, al parar un momento
  [telefono, apellido, correo].forEach((control) => {
    control.addEventListener('change', comprobar);
    control.addEventListener('input', () => {
      clearTimeout(espera);
      espera = setTimeout(comprobar, 700);
    });
  });
  // Los datos que agenda-reserva.js recupera de esta pestaña ya cuentan al abrir la página
  comprobar();
})();
