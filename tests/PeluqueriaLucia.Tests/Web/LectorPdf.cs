using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using PeluqueriaLucia.Web.Infraestructura.Impresion;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>Lee los tickets en PDF: el texto va como números de glifo de su fuente, comprimido en cada página.</summary>
internal sealed partial class LectorPdf
{
    private static readonly Dictionary<ushort, char> Normal = Letras(fuerte: false);
    private static readonly Dictionary<ushort, char> Negrita = Letras(fuerte: true);

    private readonly string _pdf;

    public LectorPdf(byte[] pdf)
    {
        _pdf = Encoding.Latin1.GetString(pdf);
        var negritas = Fuente().Matches(_pdf).Where(f => EsNegrita(f.Groups[2].Value)).Select(f => f.Groups[1].Value).ToHashSet();
        Textos = [.. Bloques().SelectMany(b => Texto().Matches(b)).Select(m => Traducir(m.Groups[2].Value, negritas.Contains(m.Groups[1].Value) ? Negrita : Normal))];
    }

    /// <summary>Cada trozo de texto, en el orden en que se escribió.</summary>
    public IReadOnlyList<string> Textos { get; }

    public int Paginas => Pagina().Count(_pdf);

    public int Imagenes => Imagen().Count(_pdf);

    public (int Ancho, int Alto) Hoja
    {
        get
        {
            var medidas = Medidas().Match(_pdf);
            return (Redondear(medidas.Groups[1].Value), Redondear(medidas.Groups[2].Value));
        }
    }

    private IEnumerable<string> Bloques()
    {
        foreach (Match bloque in Bloque().Matches(_pdf))
        {
            using var origen = new MemoryStream(Encoding.Latin1.GetBytes(bloque.Groups[1].Value));
            using var descomprimido = new ZLibStream(origen, CompressionMode.Decompress);
            using var lector = new StreamReader(descomprimido, Encoding.Latin1);
            yield return lector.ReadToEnd();
        }
    }

    private bool EsNegrita(string objeto) => Regex.IsMatch(_pdf, $@"\n{objeto} 0 obj\s*<<[^>]*/BaseFont /\S*Bold");

    private static string Traducir(string hexadecimal, Dictionary<ushort, char> letras) =>
        string.Concat(hexadecimal.Chunk(4).Select(g => letras.GetValueOrDefault(ushort.Parse(g, NumberStyles.HexNumber, CultureInfo.InvariantCulture), '?')));

    private static Dictionary<ushort, char> Letras(bool fuerte)
    {
        using var fuente = TipografiaTicket.Fuente(10, fuerte);
        var letras = new Dictionary<ushort, char>();
        for (var letra = ' '; letra < 0x2200; letra++)
            if (fuente.GetGlyph(letra) is > 0 and var glifo)
                letras.TryAdd(glifo, letra == '\u00A0' ? ' ' : letra);
        return letras;
    }

    private static int Redondear(string medida) => (int)Math.Round(double.Parse(medida, CultureInfo.InvariantCulture));

    [GeneratedRegex(@"/FlateDecode[^>]*>>\s*stream\r?\n(.*?)\r?\nendstream", RegexOptions.Singleline)]
    private static partial Regex Bloque();

    [GeneratedRegex(@"/(F\d+) [\d.]+ Tf\s[^<]*<([0-9A-F]+)> Tj")]
    private static partial Regex Texto();

    [GeneratedRegex(@"/(F\d+) (\d+) 0 R")]
    private static partial Regex Fuente();

    [GeneratedRegex(@"/Type /Page\b")]
    private static partial Regex Pagina();

    [GeneratedRegex("/Subtype /Image")]
    private static partial Regex Imagen();

    [GeneratedRegex(@"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]")]
    private static partial Regex Medidas();
}
