using System.Text;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using SkiaSharp;

namespace PeluqueriaLucia.Web.Infraestructura.Impresion;

/// <summary>Un ticket a tamaño real (80 mm de ancho), que se coloca en la página entero o reducido. Medidas en puntos.</summary>
internal sealed class DibujoTicket : IDisposable
{
    public const float Ancho = 80 * 72 / 25.4f;

    private readonly SKPicture _trazos;

    private DibujoTicket(SKPicture trazos, float alto)
    {
        _trazos = trazos;
        Alto = alto;
    }

    public float Alto { get; }

    public static DibujoTicket De(TicketModelo ticket, SKImage? logo)
    {
        using var grabadora = new SKPictureRecorder();
        using var papel = new Papel(grabadora.BeginRecording(new SKRect(0, 0, Ancho, short.MaxValue)));
        Escribir(papel, ticket, logo);
        return new DibujoTicket(grabadora.EndRecording(), papel.Alto);
    }

    public void Pintar(SKCanvas lienzo, float x, float y, float escala)
    {
        lienzo.Save();
        lienzo.Translate(x, y);
        lienzo.Scale(escala);
        lienzo.DrawPicture(_trazos);
        lienzo.Restore();
    }

    public void Dispose() => _trazos.Dispose();

    private static void Escribir(Papel papel, TicketModelo ticket, SKImage? logo)
    {
        var v = ticket.Visita;
        var n = ticket.Negocio;

        if (logo is not null)
            papel.Imagen(logo);
        papel.Centrado(n.Nombre, fuerte: true);
        papel.Centrado(n.Localidad);
        papel.Centrado($"Tlf {n.Telefono}");
        papel.Centrado(n.Direccion);
        papel.Separador();

        papel.Extremos($"Fact. simplificada: {v.Id}", v.Fecha.ToString("dd/MM/yy HH:mm", Formato.Espanol));
        papel.Parrafo($"Empleado: {n.Empleado}");
        if (v.Cliente is not null)
            papel.Parrafo($"Cliente: {v.Cliente.NombreCompleto}");
        papel.Parrafo($"NIF: {n.Nif}");
        papel.Separador();

        papel.Concepto("Uds", "Descripción", "Total", fuerte: true);
        foreach (var linea in v.Lineas)
            papel.Concepto("1", linea.ConBono ? $"{linea.Nombre} (bono)" : linea.Nombre, Formato.Importe(linea.Precio));
        foreach (var producto in v.Productos)
            papel.Concepto(producto.Cantidad.ToString(Formato.Espanol), Descripcion(producto), Formato.Importe(producto.Importe));
        papel.Separador();
        papel.Extremos("TOTAL", Formato.Euros(v.Total), fuerte: true, cuerpo: Papel.CuerpoTotal);
        papel.Separador();

        papel.Tercios("Tipo imp.", "Base", "Cuota", fuerte: true);
        papel.Tercios($"{ticket.TipoImpuesto.ToString("0.##", Formato.Espanol)} %", Formato.Importe(ticket.Base), Formato.Importe(ticket.Cuota));
        papel.Separador();

        papel.Centrado($"Contado ({Formato.Texto(v.FormaPago)})", fuerte: true);
        if (v.FormaPago == FormaPago.Mixto)
            papel.Extremos("Tarjeta", Formato.Importe(v.TotalTarjeta ?? 0));
        if (v.FormaPago is FormaPago.Efectivo or FormaPago.Mixto)
        {
            papel.Extremos("Efectivo", Formato.Importe(v.TotalEfectivo ?? v.Total));
            if (v.EfectivoEntregado is { } entregado)
            {
                papel.Extremos("Entregado", Formato.Importe(entregado));
                papel.Extremos("Cambio", Formato.Importe(v.Cambio ?? 0));
            }
        }
        papel.Hueco();
        papel.Centrado("Impuestos incluidos");
        papel.Centrado(n.PieTicket);
    }

    private static string Descripcion(LineaProductoVisita producto) =>
        producto.Incluido ? $"{producto.Nombre} (incluido en el servicio)"
        : producto.Cantidad > 1 ? $"{producto.Nombre} ({Formato.Importe(producto.PrecioUnitario)} c/u)"
        : producto.Nombre;

    /// <summary>Escribe de arriba abajo, como la impresora: cada línea baja el papel.</summary>
    private sealed class Papel(SKCanvas lienzo) : IDisposable
    {
        public const float CuerpoTotal = 10.5f;

        private const float Margen = 12;
        private const float Cuerpo = 8.4f;
        private const float Interlineado = 1.36f;
        private const float AnchoUds = 24;
        private const float AnchoImporte = 52;
        private const float AltoLogo = 40;
        private const float Aire = 4;
        private const float Derecha = Ancho - Margen;
        private const float AnchoUtil = Ancho - 2 * Margen;

        private readonly SKPaint _tinta = new() { Color = SKColors.Black, IsAntialias = true };
        private readonly SKPaint _linea = new() { Color = new SKColor(0x88, 0x88, 0x88), StrokeWidth = 0.6f, IsStroke = true };
        private float _y = Margen;

        public float Alto => _y + Margen;

        public void Imagen(SKImage imagen)
        {
            var ancho = AltoLogo * imagen.Width / imagen.Height;
            var x = (Ancho - ancho) / 2;
            lienzo.DrawImage(imagen, new SKRect(x, _y, x + ancho, _y + AltoLogo), new SKSamplingOptions(SKFilterMode.Linear));
            _y += AltoLogo + Aire;
        }

        public void Separador()
        {
            _y += Aire;
            lienzo.DrawLine(Margen, _y, Derecha, _y, _linea);
            _y += Aire;
        }

        public void Hueco() => _y += Aire;

        public void Centrado(string texto, bool fuerte = false) => Renglones(texto, Ancho / 2, AnchoUtil, SKTextAlign.Center, fuerte);

        public void Parrafo(string texto) => Renglones(texto, Margen, AnchoUtil, SKTextAlign.Left, fuerte: false);

        /// <summary>Si no caben en un renglón, lo de la derecha baja al siguiente.</summary>
        public void Extremos(string izquierda, string derecha, bool fuerte = false, float cuerpo = Cuerpo)
        {
            using var fuente = TipografiaTicket.Fuente(cuerpo, fuerte);
            Texto(izquierda, Margen, SKTextAlign.Left, fuente);
            if (fuente.MeasureText(izquierda) + fuente.MeasureText(" " + derecha) > AnchoUtil)
                Bajar(fuente);
            Texto(derecha, Derecha, SKTextAlign.Right, fuente);
            Bajar(fuente);
        }

        public void Tercios(string izquierda, string centro, string derecha, bool fuerte = false)
        {
            using var fuente = TipografiaTicket.Fuente(Cuerpo, fuerte);
            Texto(izquierda, Margen, SKTextAlign.Left, fuente);
            Texto(centro, Margen + AnchoUtil * 0.64f, SKTextAlign.Right, fuente);
            Texto(derecha, Derecha, SKTextAlign.Right, fuente);
            Bajar(fuente);
        }

        public void Concepto(string uds, string descripcion, string importe, bool fuerte = false)
        {
            using var fuente = TipografiaTicket.Fuente(Cuerpo, fuerte);
            Texto(uds, Margen, SKTextAlign.Left, fuente);
            Texto(importe, Derecha, SKTextAlign.Right, fuente);
            Renglones(descripcion, Margen + AnchoUds, AnchoUtil - AnchoUds - AnchoImporte, SKTextAlign.Left, fuerte);
        }

        public void Dispose()
        {
            _tinta.Dispose();
            _linea.Dispose();
        }

        private void Renglones(string texto, float x, float ancho, SKTextAlign lado, bool fuerte)
        {
            using var fuente = TipografiaTicket.Fuente(Cuerpo, fuerte);
            foreach (var renglon in Partir(texto, (int)(ancho / fuente.MeasureText("0"))))
            {
                Texto(renglon, x, lado, fuente);
                Bajar(fuente);
            }
        }

        private void Texto(string texto, float x, SKTextAlign lado, SKFont fuente) =>
            lienzo.DrawText(texto.Normalize(NormalizationForm.FormC), x, _y + fuente.Size, lado, fuente, _tinta);

        private void Bajar(SKFont fuente) => _y += fuente.Size * Interlineado;

        /// <summary>Por palabras; solo se corta la que no cabe en un renglón entero. Todas las letras miden lo mismo.</summary>
        private static IEnumerable<string> Partir(string texto, int maximo)
        {
            var renglon = new StringBuilder();
            foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(p => p.Chunk(maximo)))
            {
                if (renglon.Length > 0 && renglon.Length + 1 + palabra.Length > maximo)
                {
                    yield return renglon.ToString();
                    renglon.Clear();
                }
                if (renglon.Length > 0)
                    renglon.Append(' ');
                renglon.Append(palabra);
            }
            if (renglon.Length > 0)
                yield return renglon.ToString();
        }
    }
}
