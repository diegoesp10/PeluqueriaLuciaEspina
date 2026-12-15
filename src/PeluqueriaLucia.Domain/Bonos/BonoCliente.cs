using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Domain.Bonos;

/// <summary>
/// Un bono dado a un cliente: los servicios que incluía el bono del catálogo ese día (los cambios posteriores del catálogo
/// no le afectan) y lo que se acordó cobrar. Se cobra con una línea de su visita de venta y se gasta pagando con él servicios
/// de sus visitas (<see cref="LineaVisita.BonoClienteId"/>): lo gastado se cuenta en esas líneas, nunca se guarda aparte.
/// </summary>
public sealed class BonoCliente
{
    private readonly List<ServicioBonoCliente> _servicios = [];

    private BonoCliente()
    {
    }

    public int Id { get; private set; }

    public int ClienteId { get; private set; }

    /// <summary>El bono del catálogo del que sale.</summary>
    public int BonoId { get; private set; }

    /// <summary>Nombre del bono el día que se dio.</summary>
    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Lo que se acordó cobrar: el precio sugerido o el que se escribió.</summary>
    public decimal Precio { get; private set; }

    public DateTime FechaAlta { get; private set; }

    /// <summary>La visita con la que se cobra.</summary>
    public int VisitaId { get; private set; }

    public Visita? Visita { get; private set; }

    public IReadOnlyList<ServicioBonoCliente> Servicios => _servicios;

    /// <summary>Cuántos servicios tiene en total.</summary>
    public int Total => _servicios.Sum(s => s.Cantidad);

    /// <summary>
    /// Da un bono completo del catálogo a un cliente, al <paramref name="precio"/> acordado, y lo añade para cobrarlo a una
    /// visita pendiente suya (<paramref name="venta"/>) o, si no se indica, a una nueva de ese momento (en <see cref="Visita"/>).
    /// Necesita los servicios del bono cargados.
    /// </summary>
    public static BonoCliente Dar(Cliente cliente, Servicio bono, decimal precio, DateTime ahora, Visita? venta = null)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ArgumentNullException.ThrowIfNull(bono);
        venta ??= Visita.AbrirVenta(cliente, ahora);
        if (!bono.EsBono)
            throw new ReglaDeNegocioException($"«{bono.Nombre}» no es un bono.", nameof(BonoId));
        if (!bono.Activo)
            throw new ReglaDeNegocioException($"«{bono.Nombre}» está archivado y ya no se ofrece.", nameof(BonoId));
        if (!bono.BonoCompleto)
            throw new ReglaDeNegocioException(
                $"A «{bono.Nombre}» le {(bono.ServiciosPorElegir == 1 ? "falta 1 servicio" : $"faltan {bono.ServiciosPorElegir} servicios")} por elegir: complétalo en el catálogo antes de darlo.", nameof(BonoId));
        if (bono.Componentes.FirstOrDefault(c => c.Servicio is null) is not null)
            throw new InvalidOperationException("Faltan los servicios del bono para darlo.");
        if (venta.ClienteId != cliente.Id)
            throw new InvalidOperationException("La visita de venta es de otro cliente.");

        var dado = new BonoCliente
        {
            ClienteId = cliente.Id,
            BonoId = bono.Id,
            Nombre = bono.Nombre,
            FechaAlta = ahora,
            Visita = venta,
        };
        dado._servicios.AddRange(bono.Componentes.Select(c => ServicioBonoCliente.De(c.Servicio!, c.Cantidad)));
        dado.Precio = venta.VenderBono(bono, precio).Precio;
        return dado;
    }

    /// <summary>Cuántas veces incluye un servicio.</summary>
    public int Incluidos(int servicioId) => _servicios.Where(s => s.ServicioId == servicioId).Sum(s => s.Cantidad);

    /// <summary>Comprueba que aún queda <paramref name="nombre"/> por gastar, sabiendo los <paramref name="usados"/>.</summary>
    public void ComprobarDisponible(int servicioId, string nombre, int usados)
    {
        var incluidos = Incluidos(servicioId);
        if (incluidos == 0)
            throw new ReglaDeNegocioException($"«{Nombre}» no incluye «{nombre}».", "Servicios");
        if (usados >= incluidos)
            throw new ReglaDeNegocioException($"Ya se han gastado {(incluidos == 1 ? "el" : $"los {incluidos}")} «{nombre}» de «{Nombre}».", "Servicios");
    }
}

/// <summary>Un servicio de un bono dado y cuántas veces lo incluye, con el nombre que tenía al darlo.</summary>
public sealed class ServicioBonoCliente
{
    private ServicioBonoCliente()
    {
    }

    public int Id { get; private set; }

    public int BonoClienteId { get; private set; }

    public int ServicioId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public int Cantidad { get; private set; }

    internal static ServicioBonoCliente De(Servicio servicio, int cantidad) =>
        new() { ServicioId = servicio.Id, Nombre = servicio.Nombre, Cantidad = cantidad };
}
