using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;

namespace PeluqueriaLucia.Web.Publico;

/// <summary>Clave = texto en español: lo no traducido sale en español en vez de romperse. Inglés en <c>Publico/textos.en.json</c>.</summary>
public sealed class Textos : IStringLocalizer
{
    private readonly IReadOnlyDictionary<string, string> ingles = Cargar();

    public static bool EnIngles => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Idioma.Ingles;

    public string this[string espanol] => EnIngles && ingles.TryGetValue(espanol, out var traducido) ? traducido : espanol;

    public string F(string espanol, params object[] valores) => string.Format(CultureInfo.CurrentCulture, this[espanol], valores);

    /// <summary>Lo usan las pruebas para detectar textos sin traducir.</summary>
    public bool Traducido(string espanol) => ingles.ContainsKey(espanol);

    internal static IReadOnlyDictionary<string, string> Cargar()
    {
        using var flujo = typeof(Textos).Assembly.GetManifestResourceStream("PeluqueriaLucia.Web.Publico.textos.en.json")
            ?? throw new InvalidOperationException("Falta el recurso textos.en.json.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(flujo, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip })!;
    }

    LocalizedString IStringLocalizer.this[string name] => new(name, this[name], !EnIngles || ingles.ContainsKey(name));

    LocalizedString IStringLocalizer.this[string name, params object[] arguments] => new(name, F(name, arguments), !EnIngles || ingles.ContainsKey(name));

    IEnumerable<LocalizedString> IStringLocalizer.GetAllStrings(bool includeParentCultures) =>
        ingles.Select(p => new LocalizedString(p.Key, EnIngles ? p.Value : p.Key));
}
