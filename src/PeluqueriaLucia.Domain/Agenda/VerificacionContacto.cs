namespace PeluqueriaLucia.Domain.Agenda;

/// <summary>
/// Código de un solo uso con el que la web autocompletaba los datos de una ficha. En desuso desde diciembre de 2026 (la
/// reserva ya no pide código): se conserva solo para no borrar su tabla de la base de datos de producción con una migración.
/// </summary>
public sealed class VerificacionContacto
{
    public Guid Id { get; set; }
    public int? ClienteId { get; set; }
    public string Telefono { get; set; } = "";
    public string? DestinoCorreo { get; set; }
    public string? CodigoProtegido { get; set; }
    public string? SecretoProtegido { get; set; }
    public string CodigoHash { get; set; } = "";
    public string IpHash { get; set; } = "";
    public DateTime CreadaUtc { get; set; }
    public DateTime CaducaUtc { get; set; }
    public DateTime? ConsumidaUtc { get; set; }
    public int Intentos { get; set; }
    public EstadoNotificacion EstadoEnvio { get; set; }
    public DateTime? ProcesadoUtc { get; set; }
    public byte[] Version { get; set; } = [];
}
