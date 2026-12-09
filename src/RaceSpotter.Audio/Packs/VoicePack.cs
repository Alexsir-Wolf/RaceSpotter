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
    /// <remarks>Aplica os limites de <see cref="VoicePackLimits"/> (RN-69): tamanho do pacote e de cada arquivo, e caminhos
    /// que não saem da raiz do pacote.</remarks>
    public static VoicePack Load(string path, int deviceSampleRate)
    {
        if (Directory.Exists(path))
        {
            var root = Path.GetFullPath(path);
            return Load(name => ReadFromFolder(root, name), deviceSampleRate);
        }

        if (new FileInfo(path).Length > VoicePackLimits.MaxPackBytes)
        {
            throw new InvalidDataException($"Pacote maior que {VoicePackLimits.MaxPackBytes / (1024 * 1024)} MB.");
        }

        using var zip = ZipFile.OpenRead(path);
        return Load(
            name =>
            {
                var entry = zip.GetEntry(name) ?? throw new InvalidDataException($"Arquivo ausente no pacote: {name}");
                if (entry.Length > VoicePackLimits.MaxEntryBytes)
                {
                    throw EntryTooLarge(name);
                }

                using var stream = entry.Open();
                return ReadBounded(stream, name);
            },
            deviceSampleRate);
    }

    private static byte[] ReadFromFolder(string root, string name)
    {
        VoicePackLimits.CheckRelativePath(name);
        var full = Path.GetFullPath(Path.Combine(root, name));

        // Defesa em profundidade: com o CheckRelativePath acima, nenhum nome aceito resolve para fora da raiz. Fica
        // aqui para o caso de uma regra de caminho do Windows escapar da checagem textual.
        if (!full.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Caminho inválido no pacote: {name}");
        }

        if (new FileInfo(full).Length > VoicePackLimits.MaxEntryBytes)
        {
            throw EntryTooLarge(name);
        }

        return File.ReadAllBytes(full);
    }

    /// <summary>
    /// Lê no máximo <see cref="VoicePackLimits.MaxEntryBytes"/>, sem confiar no tamanho declarado no zip: uma entrada
    /// que declara 1 KB e descompacta mais que o limite é recusada no meio da leitura.
    /// </summary>
    internal static byte[] ReadBounded(Stream stream, string name)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81_920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > VoicePackLimits.MaxEntryBytes)
            {
                throw EntryTooLarge(name);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static InvalidDataException EntryTooLarge(string name) =>
        new($"Arquivo maior que {VoicePackLimits.MaxEntryBytes / (1024 * 1024)} MB no pacote: {name}");

    /// <summary>Carrega a partir de uma função que lê cada arquivo do pacote pelo nome relativo.</summary>
    public static VoicePack Load(Func<string, byte[]> readFile, int deviceSampleRate)
    {
        ArgumentNullException.ThrowIfNull(readFile);
        var manifest = VoicePackManifest.Parse(readFile("pack.json"));

        // Todos os caminhos antes de ler o primeiro clipe (ADR-010): um pacote hostil é recusado sem decodificar nada.
        foreach (var files in manifest.Phrases.Values)
        {
            foreach (var file in files)
            {
                VoicePackLimits.CheckRelativePath(file);
            }
        }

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
                var samples = OpusClipCodec.Decode(readFile(files[i]));
                clips[i] = new AudioClip(key, samples, OpusClipCodec.SampleRate).ResampleTo(deviceSampleRate);
            }

            phrases[key] = clips;
        }

        return new VoicePack(manifest, phrases);
    }
}
