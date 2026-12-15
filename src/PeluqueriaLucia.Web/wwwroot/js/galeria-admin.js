// Galería del panel: buscador del cliente, vista previa de las fotos elegidas (con sus límites) y la casilla de publicar,
// que solo tiene sentido con el consentimiento marcado. Sin JavaScript, los formularios funcionan igual y valida el servidor.
'use strict';

(() => {
  const mb = (bytes) => `${Math.round(bytes / (1024 * 1024))} MB`;

  // ── Fotos: miniaturas de lo elegido y aviso antes de enviar algo que el servidor rechazaría ──
  document.querySelectorAll('[data-galeria-formulario], [data-galeria-subir]').forEach((form) => {
    const entradas = [...form.querySelectorAll('[data-fotos-input]')];
    const aviso = form.querySelector('[data-fotos-aviso]');
    if (entradas.length === 0) return;
    const maximo = Number(form.dataset.maximo);
    const maximoFoto = Number(form.dataset.maximoFoto);
    const maximoEnvio = Number(form.dataset.maximoEnvio);
    const urls = new Map();

    const problema = () => {
      const archivos = entradas.flatMap((e) => [...e.files]);
      const grande = archivos.find((a) => a.size > maximoFoto);
      const total = archivos.reduce((suma, a) => suma + a.size, 0);
      if (archivos.length > maximo) return `Caben ${maximo} fotos en este trabajo; has elegido ${archivos.length}.`;
      if (grande) return `«${grande.name}» pesa más de ${mb(maximoFoto)}.`;
      if (total > maximoEnvio) return `Entre todas pesan ${mb(total)}: sube como mucho ${mb(maximoEnvio)} de una vez (el resto, después, desde el trabajo).`;
      return null;
    };

    const avisar = () => {
      const texto = problema();
      if (aviso) {
        aviso.textContent = texto ?? '';
        aviso.hidden = !texto;
      }
      return texto;
    };

    const pintar = (entrada) => {
      const previas = entrada.closest('.field, form').querySelector('[data-fotos-previas]');
      if (!previas) return;
      (urls.get(entrada) ?? []).forEach((url) => URL.revokeObjectURL(url));
      const nuevas = [...entrada.files].map((archivo) => URL.createObjectURL(archivo));
      urls.set(entrada, nuevas);
      previas.replaceChildren(...nuevas.map((url) => {
        const img = document.createElement('img');
        img.src = url;
        img.alt = '';
        img.decoding = 'async';
        return img;
      }));
      previas.hidden = nuevas.length === 0;
    };

    entradas.forEach((entrada) => entrada.addEventListener('change', () => {
      pintar(entrada);
      avisar();
    }));

    form.addEventListener('submit', (e) => {
      if (avisar()) {
        e.preventDefault();
        e.stopImmediatePropagation();
        aviso?.scrollIntoView({ block: 'center', behavior: 'smooth' });
      }
    }, { capture: true });
  });

  const form = document.querySelector('[data-galeria-formulario]');
  if (!form) return;

  // ── Cliente: se elige con el buscador compartido (el mismo de «Nueva visita») ──
  const comboRaiz = form.querySelector('[data-combo]');
  const clienteId = form.querySelector('[data-cliente-id]');
  const elegido = form.querySelector('[data-cliente-elegido]');
  if (comboRaiz && elegido && window.ComboClientes) {
    const combo = window.ComboClientes.montar(comboRaiz, {
      alElegir: (c) => {
        clienteId.value = c.id;
        elegido.querySelector('[data-cliente-nombre]').textContent = c.nombre;
        elegido.querySelector('[data-cliente-detalle]').textContent = c.detalle ?? '';
        const avatar = elegido.querySelector('[data-cliente-avatar]');
        avatar.className = `avatar ${window.ComboClientes.tinte(c)}`;
        avatar.textContent = c.iniciales;
        elegido.hidden = false;
        comboRaiz.hidden = true;
      },
    });
    elegido.querySelector('[data-cliente-cambiar]')?.addEventListener('click', () => {
      clienteId.value = '';
      elegido.hidden = true;
      comboRaiz.hidden = false;
      combo?.limpiar();
      combo?.enfocar();
    });
    form.addEventListener('submit', (e) => {
      if (!clienteId.value) {
        e.preventDefault();
        combo?.enfocar();
      }
    });
  }

  // ── Publicar ya: sin consentimiento no se puede, así que la casilla se apaga ──
  const consentimiento = form.querySelector('[data-consentimiento]');
  const publicar = form.querySelector('[data-publicar]');
  if (consentimiento && publicar) {
    const ajustar = () => {
      publicar.disabled = !consentimiento.checked;
      if (!consentimiento.checked) publicar.checked = false;
    };
    consentimiento.addEventListener('change', ajustar);
    ajustar();
  }
})();
