using PeluqueriaLucia.Domain.Bonos;

namespace PeluqueriaLucia.Application.Bonos;

public sealed record UsoBono(int BonoClienteId, int LineaId, int VisitaId, DateTime Fecha, int ServicioId, string Servicio, bool Cobrada);

public interface IBonoClienteRepositorio
{
    Task<BonoCliente?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<BonoCliente>> DeClienteAsync(int clienteId, CancellationToken ct = default);

    Task<IReadOnlyList<BonoCliente>> VendidosEnVisitaAsync(int visitaId, CancellationToken ct = default);

    Task<IReadOnlyList<UsoBono>> UsosAsync(IReadOnlyCollection<int> bonoIds, CancellationToken ct = default);

    Task<IReadOnlyDictionary<int, int>> QuedanPorClienteAsync(IReadOnlyCollection<int> clienteIds, CancellationToken ct = default);

    void Agregar(BonoCliente bono);

    void Eliminar(BonoCliente bono);
}
