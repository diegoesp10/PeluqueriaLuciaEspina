(() => {
  // Números rojos de lo que espera: solicitudes de cita (Agenda) y comunicaciones por enviar (Comunicaciones y la pestaña
  // Menú, que la contiene), en el menú lateral y en la barra inferior
  const contadores = document.querySelectorAll('[data-agenda-contador]');
  const comunicaciones = document.querySelectorAll('[data-comunicaciones-contador]');
  if (!contadores.length && !comunicaciones.length) return;
  const poner = (elementos, cuantos, singular, plural) => {
    for (const el of elementos) {
      el.textContent = cuantos ? String(cuantos) : '';
      if (cuantos) el.title = `${cuantos} ${cuantos === 1 ? singular : plural}`; else el.removeAttribute('title');
    }
  };
  let ultimo, aviso, plazo, revisando = false, inicializado = false;
  try { ultimo = sessionStorage.getItem('lucia-agenda-ultimo'); } catch { /* El aviso funciona sin almacenamiento. */ }
  const programar = (espera) => {
    clearTimeout(plazo);
    if (!document.hidden) plazo = setTimeout(revisar, espera);
  };
  const revisar = async () => {
    if (document.hidden || revisando) return;
    revisando = true;
    try {
      const r = await fetch('/admin/agenda/avisos', { credentials:'same-origin', cache:'no-store', redirect:'error', silencioso:true });
      if (!r.ok) return;
      const datos = await r.json();
      poner(contadores, datos.pendientes, 'solicitud pendiente', 'solicitudes pendientes');
      poner(comunicaciones, datos.comunicaciones, 'comunicación por enviar', 'comunicaciones por enviar');
      const fecha = datos.ultimaUtc;
      if (fecha && ((ultimo && fecha > ultimo) || (inicializado && !ultimo))) {
        aviso?.remove();
        aviso = document.createElement('div'); aviso.className = 'agenda-notificacion'; aviso.setAttribute('role','status');
        const cerrar = document.createElement('button'); cerrar.type='button'; cerrar.textContent='×'; cerrar.setAttribute('aria-label','Cerrar aviso'); cerrar.addEventListener('click',()=>aviso.remove());
        const texto = document.createElement('strong'); texto.textContent='Ha llegado una nueva solicitud de cita';
        const enlace = document.createElement('a'); enlace.href='/admin/agenda'; enlace.textContent='Revisar la agenda';
        aviso.append(cerrar,texto,enlace); document.body.append(aviso);
        document.title = 'Nueva cita · ' + document.title.replace(/^Nueva cita · /,'');
      }
      ultimo=fecha;
      inicializado=true;
      if(fecha) sessionStorage.setItem('lucia-agenda-ultimo',fecha);
      else sessionStorage.removeItem('lucia-agenda-ultimo');
    } catch { /* La comprobación de sesión compartida gestiona caducidades y redirecciones. */ }
    finally { revisando = false; programar(15000); }
  };
  // La consulta de fondo se separa de la navegación y nunca se solapa con una anterior.
  window.addEventListener('pageshow', () => programar(1500));
  window.addEventListener('pagehide', () => clearTimeout(plazo));
  document.addEventListener('visibilitychange', () => programar(1500));
})();
