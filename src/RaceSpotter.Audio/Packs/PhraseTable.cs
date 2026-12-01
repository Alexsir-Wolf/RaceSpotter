namespace RaceSpotter.Audio.Packs;

/// <summary>Frase pronta para tocar: variações, se aplica rádio e de qual pacote veio.</summary>
public sealed class Phrase
{
    private int _last = -1;
    private uint _random;

    internal Phrase(string key, AudioClip[] variants, bool applyRadio, string packId, bool isFallback)
    {
        Key = key;
        Variants = variants;
        ApplyRadio = applyRadio;
        PackId = packId;
        IsFallback = isFallback;
        _random = (uint)key.GetHashCode(StringComparison.Ordinal) | 1u;
    }

    public string Key { get; }

#pragma warning disable CA1819 // Imutável após o carregamento.
    public AudioClip[] Variants { get; }
#pragma warning restore CA1819

    /// <summary>Aplicar o efeito de rádio em tempo real (o pacote não traz o rádio gravado).</summary>
    public bool ApplyRadio { get; }

    public string PackId { get; }

    /// <summary>Veio de um pacote de reserva, e não do pacote escolhido.</summary>
    public bool IsFallback { get; }

    /// <summary>Escolhe uma variação sem repetir a anterior (RF-11). Sem alocação; uma thread por vez.</summary>
    public AudioClip Next()
    {
        if (Variants.Length == 1)
        {
            return Variants[0];
        }

        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        var index = (int)(_random % (uint)(Variants.Length - 1));
        if (index >= _last && _last >= 0)
        {
            index++; // pula a última tocada
        }

        _last = index;
        return Variants[index];
    }
}

/// <summary>
/// Tabela chave → frase, com as reservas resolvidas no carregamento (RF-12). Durante a corrida só há consulta.
/// </summary>
public sealed class PhraseTable
{
    private readonly Dictionary<string, Phrase> _phrases;

    private PhraseTable(Dictionary<string, Phrase> phrases, IReadOnlyList<string> missing, IReadOnlyList<Phrase> fallbacks)
    {
        _phrases = phrases;
        Missing = missing;
        Fallbacks = fallbacks;
    }

    /// <summary>Chaves pedidas que nenhum pacote tem (RF-15).</summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>Frases que vieram de um pacote de reserva (para log).</summary>
    public IReadOnlyList<Phrase> Fallbacks { get; }

    public int Count => _phrases.Count;

    public bool TryGet(string key, out Phrase phrase) => _phrases.TryGetValue(key, out phrase!);

    /// <summary>
    /// Monta a tabela para <paramref name="keys"/>. Ordem de procura por chave:
    /// <list type="number">
    /// <item>o pacote escolhido;</item>
    /// <item>outros pacotes do mesmo idioma;</item>
    /// <item>pacotes em inglês.</item>
    /// </list>
    /// </summary>
    public static PhraseTable Build(IEnumerable<string> keys, VoicePack primary, IEnumerable<VoicePack> others)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(others);

        var otherList = others.Where(p => !ReferenceEquals(p, primary)).ToList();
        var chain = new List<VoicePack> { primary };
        chain.AddRange(otherList.Where(p => SameLanguageAndRegion(p, primary)));
        chain.AddRange(otherList.Where(p => IsEnglish(p) && !chain.Contains(p)));

        var phrases = new Dictionary<string, Phrase>(StringComparer.Ordinal);
        var missing = new List<string>();
        var fallbacks = new List<Phrase>();

        foreach (var key in keys.Distinct(StringComparer.Ordinal))
        {
            var pack = chain.FirstOrDefault(p => p.Phrases.ContainsKey(key));
            if (pack is null)
            {
                missing.Add(key);
                continue;
            }

            var phrase = new Phrase(key, pack.Phrases[key], !pack.Manifest.RadioPrerendered, pack.Manifest.Id, !ReferenceEquals(pack, primary));
            phrases[key] = phrase;
            if (phrase.IsFallback)
            {
                fallbacks.Add(phrase);
            }
        }

        return new PhraseTable(phrases, missing, fallbacks);
    }

    private static bool SameLanguageAndRegion(VoicePack pack, VoicePack primary) =>
        string.Equals(pack.Manifest.Locale, primary.Manifest.Locale, StringComparison.OrdinalIgnoreCase);

    private static bool IsEnglish(VoicePack pack) =>
        pack.Manifest.Locale.Equals("en", StringComparison.OrdinalIgnoreCase)
        || pack.Manifest.Locale.StartsWith("en-", StringComparison.OrdinalIgnoreCase);
}
