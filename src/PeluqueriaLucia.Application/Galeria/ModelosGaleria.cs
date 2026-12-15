using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Application.Galeria;

/// <summary>Qué trabajos enseña el listado del panel.</summary>
public enum EstadoGaleria
{
    Todos = 0,
    EnLaWeb = 1,
    SinPublicar = 2,
    SinConsentimiento = 3,
}

/// <summary>Búsqueda del panel: por nombre o teléfono del cliente, título o servicio, y por estado.</summary>
public sealed record FiltroGaleria(string? Texto = null, EstadoGaleria Estado = EstadoGaleria.Todos)
{
    public string? TextoLimpio => string.IsNullOrWhiteSpace(Texto) ? null : Texto.Trim();
}

public sealed record ResumenGaleria(int Trabajos, int Fotos, int EnLaWeb, int SinConsentimiento);

/// <summary>Una foto recibida del formulario y lo que enseña (antes, después o resultado).</summary>
public sealed record FotoSubida(ArchivoImagen Archivo, MomentoFoto Momento);

/// <summary>El trabajo creado y, si se pidió publicarlo y no se pudo, el motivo (las fotos se guardan igualmente).</summary>
public sealed record TrabajoCreado(int Id, string? AvisoPublicacion);

/// <summary>Tamaños que se guardan de cada foto: miniatura para listados, media para la web y grande para verla entera.</summary>
public enum TamanoFoto
{
    Mini = 0,
    Media = 1,
    Grande = 2,
}

/// <summary>Lado mayor, en píxeles, de cada tamaño guardado (las fotos más pequeñas no se amplían).</summary>
public static class LadosFoto
{
    public const int Mini = 480;
    public const int Media = 1000;
    public const int Grande = 2000;

    public static int De(TamanoFoto tamano) => tamano switch
    {
        TamanoFoto.Mini => Mini,
        TamanoFoto.Media => Media,
        _ => Grande,
    };

    /// <summary>Ancho real de ese tamaño para una foto cuya versión grande mide <paramref name="ancho"/> × <paramref name="alto"/>.</summary>
    public static int Ancho(int ancho, int alto, TamanoFoto tamano) =>
        Math.Max(1, (int)(ancho * Math.Min(1f, (float)De(tamano) / Math.Max(ancho, alto))));
}

/// <summary>Una foto tal como la enseña la web: su identificador aleatorio, qué enseña y sus medidas. Nada más.</summary>
public sealed record FotoPublica(Guid Id, MomentoFoto Momento, int Ancho, int Alto);

/// <summary>
/// Un trabajo tal como lo enseña la web. A propósito no lleva identificadores, ni el cliente, ni la nota interna, ni el
/// consentimiento: solo el resultado. Las fotos son las visibles, en su orden.
/// </summary>
public sealed record TrabajoPublico(
    DateOnly Fecha,
    string? Titulo,
    string? TituloEn,
    string? Servicio,
    string? ServicioEn,
    string? Descripcion,
    string? DescripcionEn,
    IReadOnlyList<FotoPublica> Fotos)
{
    /// <summary>El título del salón o, si no lo escribió, el nombre del servicio. En inglés, su traducción si la hay.</summary>
    public string TituloEnIdioma(bool ingles) => ingles
        ? TituloEn ?? (Titulo is null ? ServicioEn ?? Servicio : Titulo) ?? string.Empty
        : Titulo ?? Servicio ?? string.Empty;

    /// <summary>El servicio, cuando el título es otro texto (para no repetirlo).</summary>
    public string? ServicioEnIdioma(bool ingles)
    {
        var servicio = ingles ? ServicioEn ?? Servicio : Servicio;
        return servicio is null || string.Equals(servicio, TituloEnIdioma(ingles), StringComparison.OrdinalIgnoreCase) ? null : servicio;
    }

    public string? DescripcionEnIdioma(bool ingles) => ingles ? DescripcionEn ?? Descripcion : Descripcion;

    /// <summary>La foto que lo representa: la primera del resultado.</summary>
    public FotoPublica Portada => Fotos.FirstOrDefault(f => f.Momento != MomentoFoto.Antes) ?? Fotos[0];

    public FotoPublica? Antes => Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Antes);

    /// <summary>Con qué se compara el antes: el primer «después» o, si no hay, la primera foto del resultado.</summary>
    public FotoPublica? Despues => Antes is null ? null
        : Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Despues) ?? Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Resultado);

    /// <summary>Se enseña como pasarela: antes y después comparables.</summary>
    public bool EsPasarela => Despues is not null;
}
