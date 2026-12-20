// Cita desde la web pública (/citas): al escribir los datos se dice si quien pide la cita ya tiene ficha en el salón y si
// le queda algún bono por gastar.
// · Ficha ([data-url-reconocer]): con un móvil válido y los apellidos o el correo. El servidor responde solo sí o no.
// · Bono ([data-url-bono]): solo con el móvil y el correo. Responde los servicios que le quedan; si no hay ficha, solo
//   coincide uno de los dos o no tiene bono, la respuesta es la misma (vacía) y no se enseña nada.
// · Es solo una ayuda: si falla o se supera el límite de consultas, no se enseña nada y la reserva sigue igual.
'use strict';

(() => {
  const form = document.querySelector('form.agenda-formulario[data-url-reconocer]');
  const ficha = form?.querySelector('[data-ficha-estado]');
  const bono = form?.querySelector('[data-bono-estado]');
  if (!form || !ficha || !bono || !window.Peluqueria) return;
  const { texto } = window.Peluqueria;
  const campo = (nombre) => form.elements.namedItem('Formulario.' + nombre);
  const telefono = campo('Telefono'), apellido = campo('Apellido'), correo = campo('Correo');

  // Las mismas reglas que el servidor (AgendaService.NormalizarTelefono y NormalizarCorreo), para no preguntar en balde
  const movil = () => {
    let n = telefono.value.replace(/[ ()-]/g, '');
    if (n.startsWith('0034')) n = '+34' + n.slice(4);
    if (/^[67][0-9]{8}$/.test(n)) n = '+34' + n;
    return /^\+34[67][0-9]{8}$/.test(n) ? n : '';
  };
  const email = () => {
    const valor = correo.value.trim();
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(valor) ? valor : '';
  };

  /** Pregunta solo si cambian los datos. datos(): los que se envían, o null si aún faltan. */
  const consulta = ({ url, datos, mostrar, ocultar }) => {
    let ultima = '', peticion;
    return async () => {
      const valores = datos();
      const clave = valores ? Object.values(valores).join('|').toLowerCase() : '';
      if (clave && clave === ultima) return;
      ultima = clave;
      peticion?.abort();
      if (!clave) {
        ocultar();
        return;
      }
      peticion = new AbortController();
      try {
        const respuesta = await window.Peluqueria.enviar(url, {
          ...valores, __RequestVerificationToken: form.elements.namedItem('__RequestVerificationToken').value,
        }, { signal: peticion.signal });
        if (!respuesta.ok) throw new Error(String(respuesta.status));
        const resultado = await respuesta.json();
        if (clave === ultima) mostrar(resultado);
      } catch (error) {
        if (error.name === 'AbortError') return;
        // Sin respuesta no se dice nada: se volverá a preguntar al cambiar algún dato
        ultima = '';
        ocultar();
      }
    };
  };

  const ocultarFicha = () => {
    ficha.hidden = true;
    ficha.textContent = '';
    delete ficha.dataset.estado;
  };
  const comprobarFicha = consulta({
    url: form.dataset.urlReconocer,
    datos() {
      const valores = { telefono: movil(), apellido: apellido.value.trim(), correo: email() };
      return valores.telefono && (valores.apellido || valores.correo) ? valores : null;
    },
    mostrar({ reconocido }) {
      ficha.dataset.estado = reconocido === true ? 'reconocida' : 'nueva';
      ficha.textContent = reconocido === true
        ? texto('fichaReconocida', 'Ya eres cliente del salón: guardaremos la cita en tu ficha.')
        : texto('fichaNueva', 'No te encontramos con estos datos: si es tu primera cita, crearemos tu ficha al confirmarla.');
      ficha.hidden = false;
    },
    ocultar: ocultarFicha,
  });

  const listaBono = bono.querySelector('[data-bono-servicios]');
  const ocultarBono = () => {
    bono.hidden = true;
    listaBono.replaceChildren();
  };
  const comprobarBono = consulta({
    url: form.dataset.urlBono,
    datos() {
      const valores = { telefono: movil(), correo: email() };
      return valores.telefono && valores.correo ? valores : null;
    },
    mostrar({ quedan, servicios }) {
      if (!(quedan > 0)) {
        ocultarBono();
        return;
      }
      bono.querySelector('[data-bono-quedan]').textContent = quedan === 1 ? bono.dataset.textoUno : bono.dataset.textoVarios.replace('{0}', quedan);
      listaBono.replaceChildren(...servicios.map((servicio) => {
        const fila = document.createElement('li');
        fila.textContent = `${servicio.quedan} × ${servicio.nombre}`;
        return fila;
      }));
      bono.hidden = false;
    },
    ocultar: ocultarBono,
  });

  const comprobar = () => {
    comprobarFicha();
    comprobarBono();
  };

  // Al salir de un campo, enseguida; mientras se escribe, al parar un momento
  let espera;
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
