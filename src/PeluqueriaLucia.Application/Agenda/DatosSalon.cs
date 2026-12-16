namespace PeluqueriaLucia.Application.Agenda;

public sealed record DatosSalon(string Nombre, IReadOnlyList<string> Telefonos, string Direccion, string Ciudad, string? Mapa = null, byte[]? Logo = null, string TipoLogo = "image/jpeg")
{
    public string DireccionCompleta => string.Join(", ", new[] { Direccion, Ciudad }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public string TelefonosEnTexto => Telefonos.Count <= 1 ? Telefonos.FirstOrDefault() ?? "" : string.Join(", ", Telefonos.Take(Telefonos.Count - 1)) + " o al " + Telefonos[^1];
}

public interface IDatosSalon
{
    Task<DatosSalon> ObtenerAsync(CancellationToken ct = default);
}
