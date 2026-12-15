using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

public interface IUrlPublica { Uri? Obtener(); }
/// <summary>
/// Cómo salen los correos de citas: revisados y enviados a mano desde Comunicaciones (lo normal) o automáticamente
/// por la cola en cuanto se crean (<c>PELUQUERIA_CORREO_AUTOMATICO=true</c>).
/// </summary>
public interface IAjustesComunicaciones
{
    bool EnvioAutomatico { get; }
    string? CorreoAvisos => null;
}
/// <summary>
/// Cita que espera la confirmación del cliente. <paramref name="Aviso"/> es el canal por el que se le confirmará y
/// <paramref name="Destino"/>, el correo o el móvil que escribió; null si el aviso va al correo de su ficha, que nunca se muestra.
/// </summary>
public sealed record PropuestaCita(DateTime Inicio, DateTime Fin, string Servicio, DateTime CaducaUtc, CanalConfirmacion Aviso = CanalConfirmacion.Correo, string? Destino = null);
/// <summary>
/// Un aviso de la cola. <see cref="Texto"/> ya lleva el enlace de aceptación cuando lo hay; <see cref="Editable"/> si aún se
/// puede retocar o cancelar. <see cref="CitaInicio"/> es la hora de su cita y <see cref="CancelarBorraCita"/>, si cancelar su
/// envío borra la cita (ver <see cref="IComunicacionesCitas.CancelarEnvioAsync"/>); solo se rellenan en los editables.
/// </summary>
public sealed record ComunicacionCita(Guid Id, Guid ReservaId, string Destinatario, CanalConfirmacion Canal, EstadoNotificacion Estado,
    string Texto, Uri? WhatsApp, DateTime CreadoUtc, bool Editable = false, string? TextoBase = null, DateTime? CitaInicio = null,
    bool CancelarBorraCita = false);
public interface IComunicacionesCitas
{
    bool CorreoConfigurado { get; }
    bool EnlaceConfigurado { get; }
    bool EnvioAutomatico { get; }
    Task<IReadOnlyList<ComunicacionCita>> ListarAsync(CancellationToken ct);
    Task<PropuestaCita?> ConsultarPropuestaAsync(string token, CancellationToken ct);
    /// <summary>
    /// El cliente confirma la cita: queda confirmada, unida a su ficha (o a una nueva) y con el aviso de confirmación en
    /// la cola, por correo si lo hay y se puede enviar o, si no, por WhatsApp.
    /// </summary>
    Task<Resultado> AceptarAsync(string token, CancellationToken ct);
    Task<Resultado> MarcarWhatsAppAsync(Guid id, CancellationToken ct);
    Task<Resultado> ReintentarCorreoAsync(Guid id, CancellationToken ct);
    /// <summary>Cambia el texto de un aviso aún no enviado (correo o WhatsApp). El enlace de aceptación se añade aparte y no se edita.</summary>
    Task<Resultado> ActualizarTextoAsync(Guid id, string texto, CancellationToken ct);
    /// <summary>Envía ahora un correo pendiente o rechazado, con el texto indicado si se ha retocado. Devuelve el resultado del servidor de correo.</summary>
    Task<Resultado> EnviarCorreoAsync(Guid id, string? texto, CancellationToken ct);
    /// <summary>
    /// No envía un aviso pendiente o rechazado, ni su copia por WhatsApp. Si es la confirmación (o la propuesta) de una cita que
    /// aún no ha llegado, la cita se borra con sus avisos: sin él, el cliente no sabe que la tiene. Si la cita ya está cancelada
    /// o ya ha pasado, solo se descarta el aviso. Devuelve la hora de la cita borrada, o null si se conserva.
    /// </summary>
    Task<Resultado<DateTime?>> CancelarEnvioAsync(Guid id, CancellationToken ct);
    Task ProcesarColaAsync(CancellationToken ct);
}
