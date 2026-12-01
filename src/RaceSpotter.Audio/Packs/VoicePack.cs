using System.IO.Compression;

namespace RaceSpotter.Audio.Packs;

/// <summary>Pacote de voz carregado: manifesto e clipes já decodificados na taxa do dispositivo.</summary>
public sealed class VoicePack
{
    private readonly Dictionary<string, AudioClip[]> _phrases;

    private VoicePack(VoicePackManifest manifest, Dictionary<string, AudioClip[]> phrases)
    {
        Manifest = manifest;
        _phrases = phrases;
    }

    public VoicePackManifest Manifest { get; }

    public IReadOnlyDictionary<string, AudioClip[]> Phrases => _phrases;

    /// <summary>
    /// Carrega um pacote de um arquivo <c>.rspack</c> (zip) ou de uma pasta com <c>pack.json</c>.
    /// Decodifica todos os clipes; chame fora da thread de áudio (é o carregamento em segundo plano da spec).
    /// </summary>
    public static VoicePack Load(string path, int deviceSampleRate)
    {
        if (Directory.Exists(path))
        {
            return Load(name => File.ReadAllBytes(Path.Combine(path, name)), deviceSampleRate);
        }

        using var zip = ZipFile.OpenRead(path);
        return Load(
            name =>
            {
                var entry = zip.GetEntry(name) ?? throw new InvalidDataException($"Arquivo ausente no pacote: {name}");
                using var stream = entry.Open();
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                return buffer.ToArray();
            },
            deviceSampleRate);
    }

    /// <summary>Carrega a partir de uma função que lê cada arquivo do pacote pelo nome relativo.</summary>
    public static VoicePack Load(Func<string, byte[]> readFile, int deviceSampleRate)
    {
        ArgumentNullException.ThrowIfNull(readFile);
        var manifest = VoicePackManifest.Parse(readFile("pack.json"));
        var phrases = new Dictionary<string, AudioClip[]>(StringComparer.Ordinal);

        foreach (var (key, files) in manifest.Phrases)
        {
            if (files.Length == 0)
            {
                continue;
            }

            var clips = new AudioClip[files.Length];
            for (var i = 0; i < files.Length; i++)
            {
                if (files[i].Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(files[i]))
                {
                    throw new InvalidDataException($"Caminho inválido no pacote: {files[i]}");
                }

                var samples = OpusClipCodec.Decode(readFile(files[i]));
                clips[i] = new AudioClip(key, samples, OpusClipCodec.SampleRate).ResampleTo(deviceSampleRate);
            }

            phrases[key] = clips;
        }

        return new VoicePack(manifest, phrases);
    }
}
