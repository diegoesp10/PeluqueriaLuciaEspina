using PeluqueriaLucia.Application.Sorteos;

namespace PeluqueriaLucia.Web.Publico;

/// <summary>Sin JavaScript, el enlace lleva al mismo texto en el tablero del sorteo.</summary>
public static class HojaComoParticipar
{
    public const string Apartado = "reglas-sorteo";

    public static string Id(AnuncioPublico anuncio) => $"como-participar-{anuncio.AnuncioId}";
}
