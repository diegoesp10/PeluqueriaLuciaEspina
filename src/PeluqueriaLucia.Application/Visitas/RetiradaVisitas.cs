using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Visitas;

/// <summary>Quita una visita sin cobrar y los bonos que vendía. No guarda: quien la llama lo hace junto con lo suyo.</summary>
public sealed class RetiradaVisitas(IVisitaRepositorio visitas, IBonoClienteRepositorio? bonos = null)
{
    /// <summary>True si la cita tenía su visita abierta.</summary>
    public async Task<bool> QuitarDeCitaAsync(Guid reservaId, CancellationToken ct)
    {
        if (await visitas.DeCitaAsync(reservaId, ct) is not { } visita)
            return false;
        await QuitarAsync(visita, ct);
        return true;
    }

    /// <exception cref="ReglaDeNegocioException">Ya está cobrada, o un bono que vendía se ha gastado en otra visita.</exception>
    public async Task QuitarAsync(Visita visita, CancellationToken ct)
    {
        visita.ComprobarQueSePuedeEliminar();
        var vendidos = bonos is null ? [] : await bonos.VendidosEnVisitaAsync(visita.Id, ct);
        var gastado = vendidos.Count == 0 ? null : (await bonos!.UsosAsync(vendidos.Select(b => b.Id).ToList(), ct)).FirstOrDefault(u => u.VisitaId != visita.Id);
        if (gastado is not null)
            throw new ReglaDeNegocioException(
                $"«{vendidos.First(b => b.Id == gastado.BonoClienteId).Nombre}» se vende en esta visita y ya se ha gastado en otras: no se puede eliminar.");
        foreach (var bono in vendidos)
            bonos!.Eliminar(bono);
        visitas.Eliminar(visita);
    }
}
