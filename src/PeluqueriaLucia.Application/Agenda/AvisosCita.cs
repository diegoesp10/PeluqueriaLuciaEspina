using System.Text.RegularExpressions;
using PeluqueriaLucia.Domain.Agenda;

namespace PeluqueriaLucia.Application.Agenda;

/// <summary>
/// Avisos al cliente de una cita: su texto (en nombre de la peluquería, con su teléfono, también en WhatsApp, que no
/// lleva plantilla), el canal por el que salen y el mensaje de la cola de Comunicaciones.
/// </summary>
internal static class AvisosCita
{
    private static readonly System.Globalization.CultureInfo Es = System.Globalization.CultureInfo.GetCultureInfo("es-ES");

    public static string NombreSalon(DatosSalon? s) => s?.Nombre is { Length: > 0 } n ? n : "la peluquería";
    public static string QuienPropone(DatosSalon? s) => s?.Nombre is { Length: > 0 } n ? n : "La peluquería";
    public static string Llamar(DatosSalon? s, string inicio) => s is { Telefonos.Count: > 0 } ? $"{inicio} llámanos al {s.TelefonosEnTexto}." : $"{inicio} ponte en contacto con la peluquería.";
    public static string Cuando(DateTime d) => $"el {d.ToString("dddd d 'de' MMMM", Es)} a las {d:HH:mm}";

    public static string Confirmada(ReservaCita r, DatosSalon? s) =>
        $"Tu cita en {NombreSalon(s)} queda confirmada {Cuando(r.Inicio)}, para {r.ServicioNombre}. ¡Te esperamos! {Llamar(s, "Si necesitas cambiarla,")}";

    public static string Cancelada(ReservaCita r, DatosSalon? s) =>
        $"Tu solicitud de cita {Cuando(r.Inicio)} en {NombreSalon(s)} no se ha podido confirmar o se ha cancelado. {Llamar(s, "Para buscar otro momento,")}";

    /// <summary>Móvil en formato internacional (+34…), el que necesita WhatsApp; null si no lo es.</summary>
    public static string? TelefonoWhatsApp(string? telefono) =>
        AgendaService.NormalizarTelefono(telefono) ?? (telefono is not null && Regex.IsMatch(telefono, @"^\+[1-9][0-9]{6,14}$") ? telefono : null);

    /// <summary>
    /// Canal del aviso: el preferido de la ficha si se puede usar; si no, el correo cuando hay uno válido y el servidor
    /// puede enviarlo; si no, WhatsApp al móvil.
    /// </summary>
    public static CanalConfirmacion Canal(CanalConfirmacion? preferido, string? correo, bool correoDisponible)
    {
        var porCorreo = correoDisponible && AgendaService.NormalizarCorreo(correo) is not null;
        return preferido == CanalConfirmacion.WhatsApp || !porCorreo ? CanalConfirmacion.WhatsApp : CanalConfirmacion.Correo;
    }

    /// <summary>Aviso pendiente en la cola de Comunicaciones, al correo o al móvil de la cita según el canal.</summary>
    public static MensajeCita Crear(ReservaCita r, CanalConfirmacion canal, string texto, DateTime utc) => new()
    {
        Id = Guid.NewGuid(), ReservaId = r.Id, Canal = canal, Destinatario = canal == CanalConfirmacion.Correo ? r.Correo : r.Telefono,
        CreadoUtc = utc, Estado = EstadoNotificacion.Pendiente, Texto = texto,
    };
}
