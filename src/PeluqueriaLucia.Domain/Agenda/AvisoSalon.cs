namespace PeluqueriaLucia.Domain.Agenda;

/// <summary>
/// «Confirmación de citas» del panel principal: si está activo, cada vez que un cliente confirma su cita en la web se
/// envía al salón un correo con quién la ha pedido, cuándo y qué cuidado. Una sola fila; mientras no se guarde desde el
/// panel, se usa el destino privado configurado en el servidor.
/// </summary>
public sealed class AjusteAvisoConfirmaciones
{
    public const int IdUnico = 1;
    public const int LongitudCorreo = 254;

    public int Id { get; set; } = IdUnico;
    public bool Activo { get; set; }
    public string Correo { get; set; } = "";
    public DateTime ActualizadoUtc { get; set; }
}

/// <summary>
/// Correo al salón con los datos de una cita que el cliente acaba de confirmar. Lo envía la cola de correo (no espera a
/// que el salón lo revise, como los avisos a clientes): se compone al enviarlo, con los datos que la cita tenga entonces.
/// </summary>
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
