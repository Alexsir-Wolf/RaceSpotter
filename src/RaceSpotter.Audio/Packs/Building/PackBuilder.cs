using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace RaceSpotter.Audio.Packs.Building;

/// <summary>Dados do pacote informados por quem monta (RN-59, RN-61).</summary>
public sealed record PackBuildOptions
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Locale { get; init; }

    public required VoicePackType Type { get; init; }

    public string Version { get; init; } = "1.0.0";

    /// <summary>O áudio já vem com o efeito de rádio.</summary>
    public bool RadioPrerendered { get; init; }

    /// <summary>Normaliza a −16 LUFS. Desligar só serve para comparar no PackTool.</summary>
    public bool Normalize { get; init; } = true;

    public string? Author { get; init; }

    public string? License { get; init; }

    public string? Credit { get; init; }
}

/// <summary>Um áudio que entrou no pacote.</summary>
public sealed record PackBuildClip(string SourceFile, string Key, string Entry, TimeSpan Duration);

/// <summary>Por que um arquivo ficou fora do pacote.</summary>
public enum PackSkipReason
{
    /// <summary>A chave do nome do arquivo não existe no catálogo.</summary>
    UnknownKey,
}

/// <summary>Um arquivo no formato do roteiro que ficou fora do pacote.</summary>
public sealed record PackSkippedFile(string SourceFile, PackSkipReason Reason);

/// <summary>Resultado da montagem.</summary>
public sealed record PackBuildReport(VoicePackManifest Manifest, IReadOnlyList<PackBuildClip> Clips, IReadOnlyList<PackSkippedFile> Skipped);

/// <summary>
/// Monta um <c>.rspack</c> a partir de uma pasta de áudios <c>&lt;chave&gt;_&lt;n&gt;.wav</c> (ADR-010).
/// Usado pelo app e pelo PackTool, para que os dois gerem o mesmo pacote.
/// </summary>
public static partial class PackBuilder
{
    /// <summary>Loudness alvo dos clipes (RN-61).</summary>
    public const double TargetLufs = -16;

    /// <summary>
    /// Processa um arquivo por vez (mono, 48 kHz, corte de silêncio, −16 LUFS, Opus) e grava cada clipe
    /// na entrada do zip antes do próximo: a memória fica em um clipe, não no pacote inteiro.
    /// </summary>
    /// <param name="folder">Pasta com os áudios no formato do roteiro.</param>
    /// <param name="options">Nome, idioma, tipo e textos opcionais do pacote.</param>
    /// <param name="validKeys">Chaves do catálogo. O Audio não depende do Localization: quem compõe passa as chaves.</param>
    /// <param name="output">Destino do zip. Continua aberto ao final.</param>
    public static PackBuildReport Build(string folder, PackBuildOptions options, IEnumerable<string> validKeys, Stream output)
    {
        ArgumentNullException.ThrowIfNull(options);
        var keys = validKeys.ToHashSet(StringComparer.Ordinal);
        var sources = FindSources(folder);
        if (sources.Count == 0)
        {
            throw new ArgumentException($"Nenhum WAV no formato <chave>_<n>.wav em {folder}.");
        }

        var clips = new List<PackBuildClip>();
        var skipped = new List<PackSkippedFile>();
        var phrases = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var (path, key) in sources)
        {
            if (!keys.Contains(key))
            {
                skipped.Add(new PackSkippedFile(path, PackSkipReason.UnknownKey));
                continue;
            }

            var audio = Process(path, options.Normalize);
            var entryName = Path.ChangeExtension(Path.GetFileName(path), ".rsop");
            using (var stream = zip.CreateEntry(entryName, CompressionLevel.NoCompression).Open())
            {
                stream.Write(OpusClipCodec.Encode(audio));
            }

            if (!phrases.TryGetValue(key, out var list))
            {
                phrases[key] = list = [];
            }

            list.Add(entryName);
            clips.Add(new PackBuildClip(path, key, entryName, TimeSpan.FromSeconds(audio.Length / (double)OpusClipCodec.SampleRate)));
        }

        if (clips.Count == 0)
        {
            throw new InvalidDataException($"Nenhum áudio de {folder} tem chave do catálogo.");
        }

        var manifest = new VoicePackManifest
        {
            Id = options.Id,
            Name = options.Name,
            Locale = options.Locale,
            Type = options.Type,
            Version = options.Version,
            RadioPrerendered = options.RadioPrerendered,
            Author = options.Author,
            License = options.License,
            Credit = options.Credit,
            Phrases = phrases.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal),
        };

        using (var stream = zip.CreateEntry("pack.json").Open())
        {
            stream.Write(manifest.ToJson());
        }

        return new PackBuildReport(manifest, clips, skipped);
    }

    /// <summary>Arquivos da pasta no formato do roteiro, em ordem de chave e de variação.</summary>
    internal static List<(string Path, string Key)> FindSources(string folder) =>
        [.. Directory.EnumerateFiles(folder)
            .Select(path => (path, match: SourceName().Match(Path.GetFileName(path))))
            .Where(x => x.match.Success)
            .OrderBy(x => x.match.Groups["key"].Value, StringComparer.Ordinal)
            .ThenBy(x => int.Parse(x.match.Groups["n"].Value, CultureInfo.InvariantCulture))
            .Select(x => (x.path, x.match.Groups["key"].Value))];

    private static float[] Process(string path, bool normalize)
    {
        var (samples, rate) = WavFile.ReadMono(path);
        var audio = AudioProcessing.Resample(samples, rate, OpusClipCodec.SampleRate);
        audio = AudioProcessing.TrimSilence(audio, OpusClipCodec.SampleRate);
        return normalize ? AudioProcessing.Normalize(audio, TargetLufs) : audio;
    }

    // n começa em 1 (RN-60); o teto de 5 dígitos evita estouro no int.Parse da ordenação.
    [GeneratedRegex(@"^(?<key>.+)_(?<n>[1-9][0-9]{0,4})\.wav$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SourceName();
}
