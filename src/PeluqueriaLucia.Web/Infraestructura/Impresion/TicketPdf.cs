using PeluqueriaLucia.Web.Areas.Admin.Models;
using SkiaSharp;

namespace PeluqueriaLucia.Web.Infraestructura.Impresion;

/// <summary>Los mismos datos que el ticket en papel, sin el código de opinión: es de un solo uso y solo para el cliente.</summary>
public static class TicketPdf
{
    private const float AnchoHoja = 595.28f;
    private const float AltoHoja = 841.89f;
    private const float Margen = 24;
    private const float Arriba = 44;
    private const float Separacion = 9;
    private const int Columnas = 3;
    private const float AnchoColumna = (AnchoHoja - 2 * Margen - (Columnas - 1) * Separacion) / Columnas;
    private const float AltoColumna = AltoHoja - Arriba - Margen;

    /// <summary>En una página de 80 mm de ancho y el alto que haga falta, como el rollo de la impresora.</summary>
    public static byte[] Uno(TicketModelo ticket, Stream? logo = null)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        using var imagen = Logo(logo);
        using var dibujo = DibujoTicket.De(ticket, imagen);
        return Documento($"Ticket {ticket.Visita.Id}", ticket.Negocio.Nombre, documento =>
        {
            using var lienzo = documento.BeginPage(DibujoTicket.Ancho, dibujo.Alto);
            dibujo.Pintar(lienzo, 0, 0, 1);
            documento.EndPage();
        });
    }

    /// <summary>En hojas A4 a tres columnas, en el orden en que llegan.</summary>
    public static byte[] Varios(IReadOnlyCollection<TicketModelo> tickets, string titulo, Stream? logo = null)
    {
        ArgumentNullException.ThrowIfNull(tickets);
        if (tickets.Count == 0)
            throw new ArgumentException("No hay tickets que poner en el PDF.", nameof(tickets));

        using var imagen = Logo(logo);
        var dibujos = tickets.Select(t => DibujoTicket.De(t, imagen)).ToList();
        try
        {
            var hojas = Repartir(dibujos).GroupBy(s => s.Hoja).ToList();
            var resumen = $"{tickets.Count} {(tickets.Count == 1 ? "ticket" : "tickets")} · {Formato.Euros(tickets.Sum(t => t.Visita.Total))}";
            return Documento(titulo, tickets.First().Negocio.Nombre, documento =>
            {
                using var borde = new SKPaint { Color = new SKColor(0xC8, 0xC8, 0xC8), StrokeWidth = 0.5f, IsStroke = true, IsAntialias = true };
                foreach (var hoja in hojas)
                {
                    using var lienzo = documento.BeginPage(AnchoHoja, AltoHoja);
                    Encabezar(lienzo, titulo, $"{resumen} · Página {hoja.Key + 1} de {hojas.Count}");
                    foreach (var sitio in hoja)
                    {
                        lienzo.DrawRoundRect(sitio.X, sitio.Y, DibujoTicket.Ancho * sitio.Escala, sitio.Dibujo.Alto * sitio.Escala, 4, 4, borde);
                        sitio.Dibujo.Pintar(lienzo, sitio.X, sitio.Y, sitio.Escala);
                    }
                    documento.EndPage();
                }
            });
        }
        finally
        {
            dibujos.ForEach(d => d.Dispose());
        }
    }

    /// <summary>Llena cada columna de arriba abajo; un ticket nunca se parte y el que no cabe en una hoja se reduce.</summary>
    private static IEnumerable<Sitio> Repartir(IEnumerable<DibujoTicket> dibujos)
    {
        var (hoja, columna, y) = (0, 0, Arriba);
        foreach (var dibujo in dibujos)
        {
            var escala = Math.Min(AnchoColumna / DibujoTicket.Ancho, AltoColumna / dibujo.Alto);
            var alto = dibujo.Alto * escala;
            if (y > Arriba && y + alto > Arriba + AltoColumna)
            {
                y = Arriba;
                if (++columna == Columnas)
                    (hoja, columna) = (hoja + 1, 0);
            }
            yield return new Sitio(dibujo, hoja, Margen + columna * (AnchoColumna + Separacion), y, escala);
            y += alto + Separacion;
        }
    }

    private static void Encabezar(SKCanvas lienzo, string titulo, string detalle)
    {
        using var tinta = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var fuerte = TipografiaTicket.Fuente(9.5f, fuerte: true);
        using var normal = TipografiaTicket.Fuente(7.5f);
        lienzo.DrawText(titulo, Margen, 30, SKTextAlign.Left, fuerte, tinta);
        lienzo.DrawText(detalle, AnchoHoja - Margen, 30, SKTextAlign.Right, normal, tinta);
    }

    private static byte[] Documento(string titulo, string autor, Action<SKDocument> paginas)
    {
        using var memoria = new MemoryStream();
        var datos = SKDocumentPdfMetadata.Default with { Title = titulo, Author = autor };
        using (var documento = SKDocument.CreatePdf(memoria, datos))
        {
            paginas(documento);
            documento.Close();
        }
        return memoria.ToArray();
    }

    /// <summary>En grises y al tamaño justo; en el PDF va una sola vez aunque salga en todos los tickets.</summary>
    private static SKImage? Logo(Stream? contenido)
    {
        if (contenido is null)
            return null;
        using var datos = SKData.Create(contenido);
        using var original = SKImage.FromEncodedData(datos);
        if (original is null)
            return null;

        const int alto = 240;
        var ancho = Math.Max(1, original.Width * alto / original.Height);
        using var superficie = SKSurface.Create(new SKImageInfo(ancho, alto, SKColorType.Gray8, SKAlphaType.Opaque));
        superficie.Canvas.Clear(SKColors.White);
        superficie.Canvas.DrawImage(original, new SKRect(0, 0, ancho, alto), new SKSamplingOptions(SKCubicResampler.Mitchell));
        return superficie.Snapshot();
    }

    private sealed record Sitio(DibujoTicket Dibujo, int Hoja, float X, float Y, float Escala);
}
