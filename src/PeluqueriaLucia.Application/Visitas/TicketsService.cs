using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Visitas;

/// <summary>Solo las visitas cobradas tienen ticket.</summary>
public sealed class TicketsService(IVisitaRepositorio visitas)
{
    public Task<Pagina<Visita>> ListarAsync(FiltroVisitas filtro, int pagina, CancellationToken ct = default) =>
        visitas.ListarAsync(Cobradas(filtro), Pagina<Visita>.Normalizar(pagina), VisitasService.TamanoPagina, ct);

    public Task<ResumenVisitas> ResumirAsync(FiltroVisitas filtro, CancellationToken ct = default) =>
        visitas.ResumirAsync(Cobradas(filtro), ct);

    /// <summary>Todos los del periodo, del más antiguo al más reciente.</summary>
    public Task<IReadOnlyList<Visita>> DelPeriodoAsync(FiltroVisitas filtro, CancellationToken ct = default) =>
        visitas.ListarTodasAsync(Cobradas(filtro), ct);

    public async Task<Visita?> ObtenerAsync(int id, CancellationToken ct = default) =>
        await visitas.ObtenerAsync(id, ct) is { EstaCobrada: true } visita ? visita : null;

    private static FiltroVisitas Cobradas(FiltroVisitas filtro) => filtro with { SoloCobradas = true };
}
