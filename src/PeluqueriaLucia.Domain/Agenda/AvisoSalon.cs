namespace PeluqueriaLucia.Domain.Agenda;

/// <summary>Si está activo, correo al salón por cada cita confirmada en la web. Una sola fila; sin guardarla desde el panel, se usa el destino privado configurado en el servidor.</summary>
public sealed class AjusteAvisoConfirmaciones
{
    public const int IdUnico = 1;
    public const int LongitudCorreo = 254;

    public int Id { get; set; } = IdUnico;
    public bool Activo { get; set; }
    public string Correo { get; set; } = "";
    public DateTime ActualizadoUtc { get; set; }
}

/// <summary>Lo envía la cola de correo sin revisión del salón; se compone al enviarlo, con los datos que la cita tenga entonces.</summary>
public sealed class AvisoSalon
{
    public Guid Id { get; set; }
    public Guid ReservaId { get; set; }
    public string Destinatario { get; set; } = "";
    public EstadoNotificacion Estado { get; set; }
    public DateTime CreadoUtc { get; set; }
    public DateTime? ProcesadoUtc { get; set; }
    public byte[] Version { get; set; } = [];
}
