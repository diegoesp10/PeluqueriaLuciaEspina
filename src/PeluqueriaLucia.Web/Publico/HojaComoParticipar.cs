using PeluqueriaLucia.Application.Sorteos;

namespace PeluqueriaLucia.Web.Publico;

/// <summary>
/// La hoja «Cómo participar» de un sorteo anunciado (<c>Views/Shared/_HojaComoParticipar.cshtml</c>): el enlace que la abre
/// y la ventana comparten el id. Sin JavaScript, el enlace lleva al mismo texto en el tablero del sorteo.
/// </summary>
public static class HojaComoParticipar
{
    /// <summary>El apartado del tablero público que explica cómo participar.</summary>
    public const string Apartado = "reglas-sorteo";

    public static string Id(AnuncioPublico anuncio) => $"como-participar-{anuncio.AnuncioId}";
}
