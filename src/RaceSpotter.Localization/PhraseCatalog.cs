using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaceSpotter.Localization;

/// <summary>
/// Catálogo central de frases (RF-10): chave estável → textos por idioma. O código só referencia chaves;
/// os textos alimentam o TTS e o roteiro de gravação humana.
/// </summary>
public sealed class PhraseCatalog
{
    private readonly Dictionary<string, Dictionary<string, string[]>> _phrases;

    private PhraseCatalog(Dictionary<string, Dictionary<string, string[]>> phrases)
    {
        _phrases = phrases;
    }

    /// <summary>Todas as chaves, em ordem estável.</summary>
    public IReadOnlyList<string> Keys => [.. _phrases.Keys.Order(StringComparer.Ordinal)];

    /// <summary>Catálogo do spotter embutido no app.</summary>
    public static PhraseCatalog Spotter { get; } = LoadEmbedded("spotter.json");

    /// <summary>
    /// Variações de texto de <paramref name="key"/> em <paramref name="locale"/>. Procura o idioma exato
    /// (ex.: <c>pt-BR</c>) e depois só a língua (ex.: <c>pt</c>, <c>en</c>).
    /// </summary>
    public IReadOnlyList<string> Texts(string key, string locale)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(locale);
        if (!_phrases.TryGetValue(key, out var byLocale))
        {
            return [];
        }

        if (byLocale.TryGetValue(locale, out var exact))
        {
            return exact;
        }

        var language = locale.Split('-')[0];
        foreach (var (candidate, texts) in byLocale)
        {
            if (candidate.Equals(language, StringComparison.OrdinalIgnoreCase)
                || candidate.Split('-')[0].Equals(language, StringComparison.OrdinalIgnoreCase))
            {
                return texts;
            }
        }

        return [];
    }

    /// <summary>Chaves que não têm texto em <paramref name="locale"/>.</summary>
    public IReadOnlyList<string> MissingFor(string locale) => [.. Keys.Where(k => Texts(k, locale).Count == 0)];

    public static PhraseCatalog Parse(ReadOnlySpan<byte> json)
    {
        var file = JsonSerializer.Deserialize(json, CatalogJsonContext.Default.CatalogFile)
            ?? throw new InvalidDataException("Catálogo vazio.");
        if (file.Format != 1)
        {
            throw new InvalidDataException($"Formato de catálogo não suportado: {file.Format}.");
        }

        var phrases = new Dictionary<string, Dictionary<string, string[]>>(StringComparer.Ordinal);
        foreach (var (key, byLocale) in file.Phrases)
        {
            phrases[key] = new Dictionary<string, string[]>(byLocale, StringComparer.OrdinalIgnoreCase);
        }

        return new PhraseCatalog(phrases);
    }

    public static PhraseCatalog Load(string path) => Parse(File.ReadAllBytes(path));

    private static PhraseCatalog LoadEmbedded(string name)
    {
        using var stream = typeof(PhraseCatalog).Assembly.GetManifestResourceStream($"RaceSpotter.Localization.Catalog.{name}")
            ?? throw new InvalidOperationException($"Catálogo embutido ausente: {name}");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Parse(buffer.ToArray());
    }

    internal sealed record CatalogFile(int Format, Dictionary<string, Dictionary<string, string[]>> Phrases);
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(PhraseCatalog.CatalogFile))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
