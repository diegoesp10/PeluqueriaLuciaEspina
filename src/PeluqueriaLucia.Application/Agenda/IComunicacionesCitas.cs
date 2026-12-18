using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

public interface IUrlPublica { Uri? Obtener(); }
/// <summary>Correos de citas a mano desde Comunicaciones (lo normal) o por la cola con <c>PELUQUERIA_CORREO_AUTOMATICO=true</c>.</summary>
public interface IAjustesComunicaciones
{
    bool EnvioAutomatico { get; }
    string? CorreoAvisos => null;
}
/// <summary>Destino: el correo o móvil que escribió; null si va al correo de su ficha, que nunca se muestra.</summary>
public sealed record PropuestaCita(DateTime Inicio, DateTime Fin, string Servicio, DateTime CaducaUtc, CanalConfirmacion Aviso = CanalConfirmacion.Correo, string? Destino = null);
/// <summary>Texto ya lleva el enlace de aceptación; CitaInicio y CancelarBorraCita solo se rellenan en los editables.</summary>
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
    /// <summary>La une a su ficha (o a una nueva) y encola el aviso de confirmación, por correo si se puede o por WhatsApp.</summary>
    Task<Resultado> AceptarAsync(string token, CancellationToken ct);
    /// <summary>El cliente no puede ir a la hora propuesta: se cancela y la hora vuelve a estar libre.</summary>
    Task<Resultado> DeclinarAsync(string token, CancellationToken ct);
    Task<Resultado> MarcarWhatsAppAsync(Guid id, CancellationToken ct);
    Task<Resultado> ReintentarCorreoAsync(Guid id, CancellationToken ct);
    /// <summary>El enlace de aceptación se añade aparte y no se edita.</summary>
    Task<Resultado> ActualizarTextoAsync(Guid id, string texto, CancellationToken ct);
    Task<Resultado> EnviarCorreoAsync(Guid id, string? texto, CancellationToken ct);
    /// <summary>Si es el aviso de una cita por llegar, la borra y devuelve su hora; si no, devuelve null. Descarta también su WhatsApp.</summary>
    Task<Resultado<DateTime?>> CancelarEnvioAsync(Guid id, CancellationToken ct);
    Task ProcesarColaAsync(CancellationToken ct);
}
