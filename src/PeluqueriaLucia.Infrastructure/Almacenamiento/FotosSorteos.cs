using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Comun;

namespace PeluqueriaLucia.Infrastructure.Almacenamiento;

public sealed class OpcionesFotosSorteos : IOpcionesCarpeta
{
    public const string Seccion = "FotosSorteos";

    public string Carpeta { get; set; } = string.Empty;
}

internal sealed class FotosSorteos(IOptions<OpcionesFotosSorteos> opciones, ILogger<FotosSorteos> logger) : IFotosSorteos
{
    public async Task<Resultado<Guid>> GuardarAsync(Stream contenido, CancellationToken ct)
    {
        var foto = await NormalizadorFotos.NormalizarAsync(contenido, IFotosSorteos.TamanoMaximo, "Fotos", ct, ladoMaximo: 1200);
        if (!foto.Exito)
            return foto.Error!;

        using var imagen = foto.Valor!;
        var id = Guid.NewGuid();
        Directory.CreateDirectory(opciones.Value.Carpeta);
        try
        {
            await File.WriteAllBytesAsync(Ruta(id), NormalizadorFotos.Jpeg(imagen), ct);
        }
        catch
        {
            Eliminar(id);
            throw;
        }
        return Resultado.Ok(id);
    }

    public string? RutaFisica(Guid id)
    {
        var ruta = Ruta(id);
        return File.Exists(ruta) ? ruta : null;
    }

    public void Eliminar(Guid id)
    {
        try { File.Delete(Ruta(id)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "No se ha podido borrar la foto de sorteo {Id}", id);
        }
    }

    private string Ruta(Guid id) => Path.Combine(opciones.Value.Carpeta, $"{id:N}.jpg");
}
