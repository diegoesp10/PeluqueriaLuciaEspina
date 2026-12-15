using PeluqueriaLucia.Domain.Catalogo;

namespace PeluqueriaLucia.Domain.Visitas;

/// <summary>
/// Un servicio hecho en una visita. Guarda el nombre y el precio del momento, así que cambiar el catálogo
/// no altera tickets, totales ni exportaciones de días anteriores.
/// </summary>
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

    /// <summary>El bono del cliente con el que se paga este servicio (entonces va a 0,00 €), si se paga así.</summary>
    public int? BonoClienteId { get; private set; }

    public bool ConBono => BonoClienteId is not null;

    internal static LineaVisita Desde(Servicio servicio, decimal? precio = null) =>
        new() { ServicioId = servicio.Id, Nombre = servicio.Nombre, Precio = PrecioValido(precio ?? servicio.Precio, servicio.Nombre) };

    /// <summary>El precio de este servicio en la visita, que puede ser distinto del catálogo. Se cambia hasta cobrarla.</summary>
    internal void CambiarPrecio(decimal precio) => Precio = PrecioValido(precio, Nombre);

    /// <summary>Se paga con un bono del cliente: no se cobra y cuenta como uno de sus servicios gastados.</summary>
    internal void PagarConBono(int bonoClienteId)
    {
        BonoClienteId = bonoClienteId;
        Precio = 0;
    }

    /// <summary>Vuelve a cobrarse, al precio indicado, y el bono recupera el servicio.</summary>
    internal void QuitarBono(decimal precio)
    {
        Precio = PrecioValido(precio, Nombre);
        BonoClienteId = null;
    }

    /// <summary>El precio redondeado a céntimos, entre 0,01 y el máximo del catálogo.</summary>
    internal static decimal PrecioValido(decimal precio, string nombre)
    {
        var aplicado = decimal.Round(precio, 2, MidpointRounding.AwayFromZero);
        if (aplicado <= 0 || aplicado > Servicio.PrecioMaximo)
            throw new Comun.ReglaDeNegocioException($"Indica un precio entre 0,01 y 9.999,99 € para «{nombre}».", "Servicios");
        return aplicado;
    }
}
