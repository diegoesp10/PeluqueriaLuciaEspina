using SkiaSharp;

namespace PeluqueriaLucia.Web.Infraestructura.Impresion;

/// <summary>Va dentro de la aplicación porque el Linux de Azure no tiene fuentes instaladas.</summary>
internal static class TipografiaTicket
{
    private static readonly Lazy<SKTypeface> Normal = new(() => Cargar("DejaVuSansMono.ttf"));
    private static readonly Lazy<SKTypeface> Negrita = new(() => Cargar("DejaVuSansMono-Bold.ttf"));

    public static SKFont Fuente(float cuerpo, bool fuerte = false) => new((fuerte ? Negrita : Normal).Value, cuerpo);

    private static SKTypeface Cargar(string recurso)
    {
        using var contenido = typeof(TipografiaTicket).Assembly.GetManifestResourceStream(recurso)
            ?? throw new InvalidOperationException($"Falta la fuente {recurso} en la aplicación.");
        using var datos = SKData.Create(contenido);
        return SKTypeface.FromData(datos) ?? throw new InvalidOperationException($"La fuente {recurso} no se puede leer.");
    }
}
