namespace PeluqueriaLucia.Domain.Catalogo;

/// <summary>Un servicio dentro de un bono del catálogo y cuántas veces lo incluye (3 cortes, 2 tintes…).</summary>
public sealed class ServicioDeBono
{
    private ServicioDeBono()
    {
    }

    public int Id { get; private set; }

    /// <summary>El bono (un <see cref="Catalogo.Servicio"/> con <see cref="Catalogo.Servicio.EsBono"/>).</summary>
    public int BonoId { get; private set; }

    public int ServicioId { get; private set; }

    /// <summary>El servicio incluido, para su nombre y su precio de hoy.</summary>
    public Servicio? Servicio { get; private set; }

    public int Cantidad { get; private set; }

    internal static ServicioDeBono De(Servicio servicio, int cantidad) => new() { ServicioId = servicio.Id, Servicio = servicio, Cantidad = cantidad };

    internal void Cambiar(Servicio servicio, int cantidad)
    {
        Servicio = servicio;
        Cantidad = cantidad;
    }
}
