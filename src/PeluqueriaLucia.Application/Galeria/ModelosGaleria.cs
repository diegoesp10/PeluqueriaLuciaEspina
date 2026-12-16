using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Application.Galeria;

public enum EstadoGaleria
{
    Todos = 0,
    EnLaWeb = 1,
    SinPublicar = 2,
    SinConsentimiento = 3,
}

public sealed record FiltroGaleria(string? Texto = null, EstadoGaleria Estado = EstadoGaleria.Todos)
{
    public string? TextoLimpio => string.IsNullOrWhiteSpace(Texto) ? null : Texto.Trim();
}

public sealed record ResumenGaleria(int Trabajos, int Fotos, int EnLaWeb, int SinConsentimiento);

public sealed record FotoSubida(ArchivoImagen Archivo, MomentoFoto Momento);

public sealed record TrabajoCreado(int Id, string? AvisoPublicacion);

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

    /// <summary><paramref name="ancho"/> × <paramref name="alto"/> son las medidas de la versión grande.</summary>
    public static int Ancho(int ancho, int alto, TamanoFoto tamano) =>
        Math.Max(1, (int)(ancho * Math.Min(1f, (float)De(tamano) / Math.Max(ancho, alto))));
}

public sealed record FotoPublica(Guid Id, MomentoFoto Momento, int Ancho, int Alto);

/// <summary>A propósito sin identificadores, cliente, nota interna ni consentimiento: solo el resultado.</summary>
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
    public string TituloEnIdioma(bool ingles) => ingles
        ? TituloEn ?? (Titulo is null ? ServicioEn ?? Servicio : Titulo) ?? string.Empty
        : Titulo ?? Servicio ?? string.Empty;

    public string? ServicioEnIdioma(bool ingles)
    {
        var servicio = ingles ? ServicioEn ?? Servicio : Servicio;
        return servicio is null || string.Equals(servicio, TituloEnIdioma(ingles), StringComparison.OrdinalIgnoreCase) ? null : servicio;
    }

    public string? DescripcionEnIdioma(bool ingles) => ingles ? DescripcionEn ?? Descripcion : Descripcion;

    public FotoPublica Portada => Fotos.FirstOrDefault(f => f.Momento != MomentoFoto.Antes) ?? Fotos[0];

    public FotoPublica? Antes => Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Antes);

    public FotoPublica? Despues => Antes is null ? null
        : Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Despues) ?? Fotos.FirstOrDefault(f => f.Momento == MomentoFoto.Resultado);

    public bool EsPasarela => Despues is not null;
}
