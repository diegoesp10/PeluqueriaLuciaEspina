using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;

namespace PeluqueriaLucia.Domain.Visitas;

/// <summary>Guarda el nombre y el precio del momento: cambiar el catálogo no altera tickets, totales ni exportaciones anteriores.</summary>
public sealed class LineaVisita
{
    private LineaVisita()
    {
    }

    public int Id { get; private set; }

    public int VisitaId { get; private set; }

    public int ServicioId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public decimal Precio { get; private set; }

    public int? BonoClienteId { get; private set; }

    public bool ConBono => BonoClienteId is not null;

    internal static LineaVisita Desde(Servicio servicio, decimal? precio = null) =>
        new() { ServicioId = servicio.Id, Nombre = servicio.Nombre, Precio = PrecioValido(precio ?? servicio.Precio, servicio.Nombre) };

    internal static LineaVisita Pagada(Servicio servicio, BonoCliente bono) =>
        new() { ServicioId = servicio.Id, Nombre = servicio.Nombre, BonoClienteId = bono.Id };

    internal void CambiarPrecio(decimal precio) => Precio = PrecioValido(precio, Nombre);

    internal void PagarConBono(int bonoClienteId)
    {
        BonoClienteId = bonoClienteId;
        Precio = 0;
    }

    internal void QuitarBono(decimal precio)
    {
        Precio = PrecioValido(precio, Nombre);
        BonoClienteId = null;
    }

    internal static decimal PrecioValido(decimal precio, string nombre)
    {
        var aplicado = decimal.Round(precio, 2, MidpointRounding.AwayFromZero);
        if (aplicado <= 0 || aplicado > Servicio.PrecioMaximo)
            throw new Comun.ReglaDeNegocioException($"Indica un precio entre 0,01 y 9.999,99 € para «{nombre}».", "Servicios");
        return aplicado;
    }
}
