namespace PeluqueriaLucia.Domain.Catalogo;

public sealed class ServicioDeBono
{
    private ServicioDeBono()
    {
    }

    public int Id { get; private set; }

    /// <summary>Un <see cref="Catalogo.Servicio"/> con <see cref="Catalogo.Servicio.EsBono"/>.</summary>
    public int BonoId { get; private set; }

    public int ServicioId { get; private set; }

    public Servicio? Servicio { get; private set; }

    public int Cantidad { get; private set; }

    internal static ServicioDeBono De(Servicio servicio, int cantidad) => new() { ServicioId = servicio.Id, Servicio = servicio, Cantidad = cantidad };

    internal void Cambiar(Servicio servicio, int cantidad)
    {
        Servicio = servicio;
        Cantidad = cantidad;
    }
}
