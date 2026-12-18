using PeluqueriaLucia.Domain.Bonos;

namespace PeluqueriaLucia.Application.Bonos;

public sealed record ServicioPorGastar(int ServicioId, string Nombre, int Quedan, string? NombreEn = null)
{
    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;
}

public sealed record ResumenBono(BonoCliente Bono, IReadOnlyList<UsoBono> Usos)
{
    public int Usados => Usos.Count;

    public int Quedan => Math.Max(0, Bono.Total - Usados);

    /// <summary>Un bono no caduca ni se anula: vale desde que se da, aunque su venta esté sin cobrar, hasta que se gasta entero.</summary>
    public bool Activo => Quedan > 0;

    public bool Agotado => !Activo;

    public bool Cobrado => Bono.Visita?.EstaCobrada == true;

    public IReadOnlyList<ServicioPorGastar> PorGastar =>
        Bono.Servicios.Select(s => new ServicioPorGastar(s.ServicioId, s.Nombre, QuedanDe(s.ServicioId))).Where(s => s.Quedan > 0).ToList();

    public int UsadosDe(int servicioId) => Usos.Count(u => u.ServicioId == servicioId);

    public int QuedanDe(int servicioId) => Math.Max(0, Bono.Incluidos(servicioId) - UsadosDe(servicioId));
}

public static class BonosDeCliente
{
    /// <summary>Los activos primero y, entre ellos, el más antiguo.</summary>
    public static async Task<IReadOnlyList<ResumenBono>> ResumirAsync(this IBonoClienteRepositorio bonos, int clienteId, CancellationToken ct = default)
    {
        var suyos = await bonos.DeClienteAsync(clienteId, ct);
        if (suyos.Count == 0)
            return [];
        var usos = (await bonos.UsosAsync(suyos.Select(b => b.Id).ToList(), ct)).ToLookup(u => u.BonoClienteId);
        return suyos
            .Select(b => new ResumenBono(b, usos[b.Id].ToList()))
            .OrderBy(r => r.Agotado).ThenBy(r => r.Bono.FechaAlta).ThenBy(r => r.Bono.Id)
            .ToList();
    }

    /// <summary>Con varios bonos que incluyen el servicio, se gasta antes el más antiguo.</summary>
    public static ResumenBono? ParaPagar(this IEnumerable<ResumenBono> bonos, int servicioId) => bonos.FirstOrDefault(b => b.QuedanDe(servicioId) > 0);
}
