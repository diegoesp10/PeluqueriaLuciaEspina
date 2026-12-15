#:package QRCoder@1.8.0

// Genera QR de bonos de prueba para probar el canje de bonos de plataformas (Groupon, Smartbox...) sin usar bonos reales.
// Los códigos son inventados y no son de ninguna plataforma: cada QR prueba un formato que puede traer un bono real.
// Deja un PNG por bono (para mandarlo al móvil o enseñarlo en otra pantalla) y una hoja HTML que los reúne para
// verlos o imprimirlos.
//
// Uso, desde la raíz del repositorio:  dotnet run scripts/generar-qr-bonos-prueba.cs [carpeta de salida]
// Por defecto escribe en docs/pruebas/bonos-qr.

using System.Globalization;
using System.Net;
using System.Text;
using QRCoder;

const int PixelesPorModulo = 12;
var espanol = CultureInfo.GetCultureInfo("es-ES");
var caducidad = new DateOnly(2027, 3, 31).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

var raiz = AppContext.GetData("EntryPointFileDirectoryPath") is string carpetaScript
    ? Path.GetFullPath(Path.Combine(carpetaScript, ".."))
    : Directory.GetCurrentDirectory();
var salida = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(raiz, "docs", "pruebas", "bonos-qr"));
Directory.CreateDirectory(salida);

BonoPrueba[] bonos =
[
    new("1-codigo-suelto", "Código suelto", "PRUEBA-7K3M-9QX2", "PRUEBA-7K3M-9QX2",
        new("Corte + lavado", 15m, 9m),
        "Lo más habitual: el QR solo lleva el código. Escanéalo dos veces para probar el aviso de bono ya canjeado."),
    new("2-codigo-en-url", "Código dentro de una URL", "https://bonos.example.com/canje?codigo=PRUEBA-4HT8-2WLN", "PRUEBA-4HT8-2WLN",
        new("Mechas + corte + peinado", 45m, 27m),
        "La aplicación tiene que sacar el código de la dirección."),
    new("3-codigo-con-seguridad", "Código y código de seguridad", "BONO:PRUEBA-5RD2-8PZC;SEGURIDAD:4821", "PRUEBA-5RD2-8PZC",
        new("Tratamiento de hidratación", 25m, 15m),
        "Trae dos datos: el código del bono y un código de seguridad (4821) que se guarda aparte."),
    new("4-no-es-un-bono", "Un QR que no es un bono", "https://www.example.com/carta", null,
        null,
        "La aplicación tiene que avisar de que no reconoce el bono, sin registrar nada."),
];

var tarjetas = new StringBuilder();
foreach (var bono in bonos)
{
    var png = GenerarPng(bono.ContenidoQr, PixelesPorModulo);
    await File.WriteAllBytesAsync(Path.Combine(salida, bono.Archivo + ".png"), png);
    tarjetas.Append(Tarjeta(bono, png));
}

var hoja = $$"""
    <!DOCTYPE html>
    <html lang="es">
    <head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Bonos de prueba</title>
    <style>
      :root { color-scheme: light dark; --fondo: #f5f5f7; --tarjeta: #fff; --texto: #1d1d1f; --suave: #6e6e73; --borde: #d2d2d7; }
      @media (prefers-color-scheme: dark) { :root { --fondo: #000; --tarjeta: #1c1c1e; --texto: #f5f5f7; --suave: #98989d; --borde: #38383a; } }
      * { box-sizing: border-box; }
      body { margin: 0; padding: 24px; font: 15px/1.4 -apple-system, BlinkMacSystemFont, "Segoe UI", system-ui, sans-serif; background: var(--fondo); color: var(--texto); }
      header, main { max-width: 1100px; margin: 0 auto; }
      header { margin-bottom: 20px; }
      h1 { font-size: 22px; margin: 0 0 4px; }
      header p { margin: 0; color: var(--suave); }
      main { display: grid; grid-template-columns: repeat(auto-fill, minmax(250px, 1fr)); gap: 16px; }
      .bono { background: var(--tarjeta); border: 1px solid var(--borde); border-radius: 14px; padding: 16px; display: flex; flex-direction: column; gap: 4px; }
      .caso { margin: 0; font-size: 12px; font-weight: 600; text-transform: uppercase; letter-spacing: .04em; color: var(--suave); }
      .oferta { margin: 0; font-size: 17px; font-weight: 600; }
      .importes, .validez { margin: 0; color: var(--suave); font-size: 13px; }
      img { width: 100%; max-width: 220px; height: auto; align-self: center; image-rendering: pixelated; background: #fff; border-radius: 8px; margin: 8px 0 4px; }
      .codigo { margin: 0; text-align: center; font: 600 17px ui-monospace, "Cascadia Mono", Consolas, monospace; letter-spacing: .06em; }
      .validez { text-align: center; }
      dl { margin: 8px 0 0; font-size: 13px; }
      dt { color: var(--suave); }
      dd { margin: 0 0 6px; overflow-wrap: anywhere; }
      code { font: 12px ui-monospace, "Cascadia Mono", Consolas, monospace; }
      @media print { body { background: #fff; padding: 0; } .bono { break-inside: avoid; } }
    </style>
    </head>
    <body>
    <header>
      <h1>Bonos de prueba</h1>
      <p>Inventados: no son de ninguna plataforma real. Enséñalos en otra pantalla y escanéalos con el móvil o la tablet, o imprime la hoja.</p>
    </header>
    <main>
    {{tarjetas}}
    </main>
    </body>
    </html>
    """;
var rutaHoja = Path.Combine(salida, "hoja-bonos-prueba.html");
await File.WriteAllTextAsync(rutaHoja, hoja, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

Console.WriteLine($"Bonos de prueba en {salida}:");
foreach (var bono in bonos)
    Console.WriteLine($"  {bono.Archivo}.png  →  {bono.ContenidoQr}");
Console.WriteLine($"  {Path.GetFileName(rutaHoja)}");

static byte[] GenerarPng(string contenido, int pixelesPorModulo)
{
    using var datos = QRCodeGenerator.GenerateQrCode(contenido, QRCodeGenerator.ECCLevel.M);
    using var imagen = new PngByteQRCode(datos);
    return imagen.GetGraphic(pixelesPorModulo);
}

string Tarjeta(BonoPrueba bono, byte[] png)
{
    var oferta = bono.Oferta is { } o
        ? $"""
          <p class="oferta">{Html(o.Nombre)}</p>
          <p class="importes">La clienta pagó {Euros(o.PrecioPagado)} · Recibes {Euros(o.ImporteSalon)}</p>
          """
        : """<p class="oferta">Sin oferta</p>""";
    var codigo = bono.CodigoImpreso is { } impreso
        ? $"""
          <p class="codigo">{Html(impreso)}</p>
          <p class="validez">Válido hasta el {caducidad}</p>
          """
        : "";
    return $"""
        <article class="bono">
          <p class="caso">{Html(bono.Caso)}</p>
          {oferta}
          <img src="data:image/png;base64,{Convert.ToBase64String(png)}" alt="QR con «{Html(bono.ContenidoQr)}»">
          {codigo}
          <dl>
            <dt>Lleva el QR</dt><dd><code>{Html(bono.ContenidoQr)}</code></dd>
            <dt>Qué prueba</dt><dd>{Html(bono.QuePrueba)}</dd>
            <dt>Imagen suelta</dt><dd><code>{Html(bono.Archivo)}.png</code></dd>
          </dl>
        </article>

        """;
}

string Euros(decimal importe) => importe.ToString("0.00 €", espanol);

static string Html(string texto) => WebUtility.HtmlEncode(texto);

/// <summary>Lo que la clienta compró en la plataforma: cuánto pagó allí y cuánto te llega a ti.</summary>
internal sealed record OfertaPrueba(string Nombre, decimal PrecioPagado, decimal ImporteSalon);

/// <summary>Un bono de prueba: lo que lleva su QR, el código que se ve impreso debajo y qué caso del canje prueba.</summary>
internal sealed record BonoPrueba(
    string Archivo, string Caso, string ContenidoQr, string? CodigoImpreso, OfertaPrueba? Oferta, string QuePrueba);
