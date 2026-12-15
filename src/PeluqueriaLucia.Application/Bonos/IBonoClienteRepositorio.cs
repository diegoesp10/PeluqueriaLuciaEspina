using PeluqueriaLucia.Domain.Bonos;

namespace PeluqueriaLucia.Application.Bonos;

/// <summary>Un servicio pagado con un bono: la línea de la visita, cuándo y si esa visita ya está cobrada.</summary>
public sealed record UsoBono(int BonoClienteId, int LineaId, int VisitaId, DateTime Fecha, int ServicioId, string Servicio, bool Cobrada);

public interface IBonoClienteRepositorio
{
    /// <summary>Un bono dado, con sus servicios y su visita de venta.</summary>
    Task<BonoCliente?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>Los bonos de un cliente, con sus servicios y su visita de venta.</summary>
    Task<IReadOnlyList<BonoCliente>> DeClienteAsync(int clienteId, CancellationToken ct = default);

    /// <summary>Los bonos que se cobran con una visita.</summary>
    Task<IReadOnlyList<BonoCliente>> VendidosEnVisitaAsync(int visitaId, CancellationToken ct = default);

    /// <summary>Lo gastado de esos bonos, en visitas cobradas o pendientes, por orden de fecha.</summary>
    Task<IReadOnlyList<UsoBono>> UsosAsync(IReadOnlyCollection<int> bonoIds, CancellationToken ct = default);

    /// <summary>Servicios que les quedan por gastar en sus bonos a esos clientes (solo los que tienen alguno).</summary>
    Task<IReadOnlyDictionary<int, int>> QuedanPorClienteAsync(IReadOnlyCollection<int> clienteIds, CancellationToken ct = default);

    void Agregar(BonoCliente bono);

    void Eliminar(BonoCliente bono);
}
