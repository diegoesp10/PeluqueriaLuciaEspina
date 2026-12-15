using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;

namespace PeluqueriaLucia.Infrastructure.Almacenamiento;

public sealed class OpcionesFotosGaleria
{
    public const string Seccion = "FotosGaleria";

    /// <summary>Carpeta privada de las fotos. Se rellena al arrancar (ver PresentacionServiceCollectionExtensions).</summary>
    public string Carpeta { get; set; } = string.Empty;
}

/// <summary>
/// Cada foto se guarda como JPEG limpio (sin EXIF: ni GPS ni modelo del móvil) y derecho, en tres tamaños:
/// «{id}.jpg» (hasta 2000 px, para verla entera), «{id}-media.jpg» (1000 px, para la web) y «{id}-mini.jpg» (480 px).
/// El nombre es un Guid aleatorio: no dice nada del cliente ni del trabajo.
/// </summary>
internal sealed class FotosGaleria(IOptions<OpcionesFotosGaleria> opciones, ILogger<FotosGaleria> logger) : IFotosGaleria
{
    public async Task<Resultado<FotoGuardada>> GuardarAsync(Stream contenido, CancellationToken ct)
    {
        var normalizada = await NormalizadorFotos.NormalizarAsync(contenido, IFotosGaleria.TamanoMaximo, "Fotos", ct, LadosFoto.Grande);
        if (!normalizada.Exito)
            return normalizada.Error!;

        using var grande = normalizada.Valor!;
        using var media = NormalizadorFotos.Reducir(grande, LadosFoto.Media);
        using var mini = NormalizadorFotos.Reducir(grande, LadosFoto.Mini);
        var id = Guid.NewGuid();
        Directory.CreateDirectory(opciones.Value.Carpeta);
        try
        {
            await File.WriteAllBytesAsync(Ruta(id, TamanoFoto.Grande), NormalizadorFotos.Jpeg(grande, 85), ct);
            await File.WriteAllBytesAsync(Ruta(id, TamanoFoto.Media), NormalizadorFotos.Jpeg(media, 82), ct);
            await File.WriteAllBytesAsync(Ruta(id, TamanoFoto.Mini), NormalizadorFotos.Jpeg(mini, 78), ct);
        }
        catch
        {
            Eliminar(id);
            throw;
        }

        return Resultado.Ok(new FotoGuardada(id, grande.Width, grande.Height));
    }

    public string? RutaFisica(Guid id, TamanoFoto tamano)
    {
        var ruta = Ruta(id, tamano);
        return File.Exists(ruta) ? ruta : null;
    }

    public void Eliminar(Guid id)
    {
        foreach (var tamano in Enum.GetValues<TamanoFoto>())
        {
            try
            {
                File.Delete(Ruta(id, tamano));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Un fichero que no se puede borrar no debe deshacer la operación: queda huérfano en la carpeta
                logger.LogWarning(ex, "No se ha podido borrar la foto de la galería {Id}", id);
            }
        }
    }

    /// <summary>El nombre sale del Guid (32 cifras hexadecimales), así que nunca apunta fuera de la carpeta.</summary>
    private string Ruta(Guid id, TamanoFoto tamano) => Path.Combine(opciones.Value.Carpeta, tamano switch
    {
        TamanoFoto.Mini => $"{id:N}-mini.jpg",
        TamanoFoto.Media => $"{id:N}-media.jpg",
        _ => $"{id:N}.jpg",
    });
}
