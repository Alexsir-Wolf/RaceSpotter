using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using RaceSpotter.Audio.Packs;
using RaceSpotter.Localization;
using RaceSpotter.PackTool;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

// packtool: cria e valida pacotes de voz (.rspack) a partir do catálogo de frases.
Console.OutputEncoding = Encoding.UTF8;
var inv = CultureInfo.InvariantCulture;

try
{
    return args switch
    {
        ["script", var locale, .. var rest] => Script(locale, rest.FirstOrDefault()),
        ["tts", var locale, var piper, var model, var outDir, .. var rest] => Tts(locale, piper, model, outDir, Option(rest, "--velocidade", 0.9)),
        ["build", var wavDir, var output, .. var rest] => Build(wavDir, output, rest),
        ["validate", var pack] => Validate(pack),
        ["ouvir", var pack, .. var rest] => Listen(pack, rest),
        ["efeito", var input, var output, .. var rest] => RenderRadio(input, output, rest),
        _ => Usage(),
    };
}
catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine($"erro: {ex.Message}");
    return 2;
}

static int Usage()
{
    Console.Error.WriteLine("""
        uso:
          packtool script   <idioma> [roteiro.csv]
              Roteiro de gravação para locutor: arquivo, chave e frase de cada variação.

          packtool tts      <idioma> <piper.exe | python.exe> <modelo.onnx> <pasta-wav> [--velocidade 0.9]
              Gera um WAV por variação do catálogo com o Piper (processo externo).
              Com python.exe, usa o pacote piper-tts (python -m piper), necessário para vozes novas.

          packtool build    <pasta-wav> <saida.rspack> --id <id> --nome <nome> --idioma <pt-BR> --tipo <tts|human> [--radio-gravado] [--versao 1.0.0]
              Converte para 48 kHz, corta silêncio, normaliza a −16 LUFS, codifica em Opus e monta o pacote.

          packtool validate <pacote.rspack>
              Confere a cobertura do pacote contra o catálogo.

          packtool ouvir    <pacote.rspack> [prefixo-da-chave] [--sem-radio]
              Toca as frases do pacote na saída de áudio padrão, com o efeito de rádio do app.

          packtool efeito   <entrada.wav> <saida.wav> [--intensidade 0.6] [--compressao 0.5] [--ruido 0.15]
              Grava o WAV com o mesmo efeito de rádio do app (para comparar vozes e ajustes).
        """);
    return 1;
}

static int RenderRadio(string input, string output, string[] options)
{
    const int Rate = 48_000;
    var (samples, rate) = WavFile.ReadMono(input);
    var clip = new RaceSpotter.Audio.AudioClip("efeito", AudioProcessing.Resample(samples, rate, Rate), Rate);

    // Passa pelo mixer do app (o mesmo caminho da corrida), só que renderizando num buffer em vez do dispositivo.
    var mixer = new RaceSpotter.Audio.VoiceMixer
    {
        Radio = new RaceSpotter.Audio.RadioSettings
        {
            Intensity = (float)Option(options, "--intensidade", 0.6),
            Compression = (float)Option(options, "--compressao", 0.5),
            Noise = (float)Option(options, "--ruido", 0.15),
        },
    };
    mixer.Prepare(Rate, 1);
    mixer.TryPlay(clip, RaceSpotter.Audio.VoicePriority.Spotter, applyRadio: true);

    var rendered = new float[clip.Samples.Length];
    mixer.Render(rendered);
    WavFile.WriteMono16(output, rendered, Rate);
    return 0;
}

static int Listen(string packPath, string[] options)
{
    var filter = options.FirstOrDefault(o => !o.StartsWith("--", StringComparison.Ordinal)) ?? "";
    var mixer = new RaceSpotter.Audio.VoiceMixer { Volume = 0.8f };
    using var output = new RaceSpotter.Audio.Windows.WasapiOutput(mixer);
    var info = output.Start();
    var pack = VoicePack.Load(packPath, info.SampleRate);
    var radio = !options.Contains("--sem-radio") && !pack.Manifest.RadioPrerendered;

    Console.WriteLine($"{pack.Manifest.Name} · {pack.Manifest.Locale} · rádio {(radio ? "ligado" : "desligado")}");
    foreach (var (key, clips) in pack.Phrases.OrderBy(p => p.Key, StringComparer.Ordinal).Where(p => p.Key.StartsWith(filter, StringComparison.Ordinal)))
    {
        for (var i = 0; i < clips.Length; i++)
        {
            Console.WriteLine($"{key} ({i + 1}/{clips.Length})");
            mixer.TryPlay(clips[i], RaceSpotter.Audio.VoicePriority.Spotter, radio);
            Thread.Sleep(clips[i].Duration + TimeSpan.FromMilliseconds(450));
        }
    }

    output.Stop();
    return 0;
}

static int Script(string locale, string? output)
{
    var catalog = PhraseCatalog.Spotter;
    var lines = new List<string> { "arquivo;chave;frase" };
    foreach (var key in catalog.Keys)
    {
        var texts = catalog.Texts(key, locale);
        for (var i = 0; i < texts.Count; i++)
        {
            lines.Add($"{key}_{i + 1}.wav;{key};{texts[i]}");
        }
    }

    if (output is null)
    {
        lines.ForEach(Console.WriteLine);
    }
    else
    {
        File.WriteAllLines(output, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Console.WriteLine($"{lines.Count - 1} frases em {Path.GetFullPath(output)}");
    }

    WarnMissing(catalog, locale);
    return 0;
}

static int Tts(string locale, string piper, string model, string outDir, double speed)
{
    if (!File.Exists(piper) || !File.Exists(model))
    {
        throw new ArgumentException("Piper ou modelo não encontrado.");
    }

    Directory.CreateDirectory(outDir);
    var catalog = PhraseCatalog.Spotter;
    var count = 0;
    foreach (var key in catalog.Keys)
    {
        var texts = catalog.Texts(key, locale);
        for (var i = 0; i < texts.Count; i++)
        {
            var file = Path.GetFullPath(Path.Combine(outDir, $"{key}_{i + 1}.wav"));
            var start = new ProcessStartInfo(piper)
            {
                RedirectStandardInput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(piper))!,
                StandardInputEncoding = new UTF8Encoding(false),
            };

            // O Python no Windows lê a entrada padrão em cp1252: sem isto, "Três" vira "TrÃªs" e a voz
            // pronuncia lixo (frases com acento saíam com o dobro da duração).
            start.Environment["PYTHONUTF8"] = "1";
            start.Environment["PYTHONIOENCODING"] = "utf-8";
            // Aceita o executável antigo (piper.exe) ou um Python com o pacote piper-tts (python -m piper),
            // necessário para vozes treinadas com o Piper novo.
            if (Path.GetFileNameWithoutExtension(piper).StartsWith("python", StringComparison.OrdinalIgnoreCase))
            {
                start.ArgumentList.Add("-m");
                start.ArgumentList.Add("piper");
            }

            foreach (var arg in new[] { "--model", Path.GetFullPath(model), "--output_file", file, "--length_scale", speed.ToString(CultureInfo.InvariantCulture), "--sentence_silence", "0" })
            {
                start.ArgumentList.Add(arg);
            }

            using var process = Process.Start(start) ?? throw new InvalidOperationException("Não foi possível iniciar o Piper.");
            process.StandardInput.WriteLine(texts[i]);
            process.StandardInput.Close();
            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0 || !File.Exists(file))
            {
                throw new InvalidOperationException($"Piper falhou em \"{texts[i]}\": {stderr}");
            }

            Console.WriteLine($"{key}_{i + 1}: {texts[i]}");
            count++;
        }
    }

    Console.WriteLine($"{count} áudios gerados em {Path.GetFullPath(outDir)}");
    WarnMissing(catalog, locale);
    return 0;
}

static int Build(string wavDir, string output, string[] options)
{
    var id = Required(options, "--id");
    var manifestLocale = Required(options, "--idioma");
    var type = Required(options, "--tipo") switch
    {
        "tts" => VoicePackType.Tts,
        "human" => VoicePackType.Human,
        var other => throw new ArgumentException($"Tipo inválido: {other} (use tts ou human)."),
    };

    var pattern = new Regex(@"^(?<key>.+)_(?<n>\d+)\.wav$", RegexOptions.IgnoreCase);
    var files = Directory.GetFiles(wavDir, "*.wav")
        .Select(path => (path, match: pattern.Match(Path.GetFileName(path))))
        .Where(x => x.match.Success)
        .OrderBy(x => x.match.Groups["key"].Value, StringComparer.Ordinal)
        .ThenBy(x => int.Parse(x.match.Groups["n"].Value, CultureInfo.InvariantCulture))
        .ToList();
    if (files.Count == 0)
    {
        throw new ArgumentException($"Nenhum WAV no formato <chave>_<n>.wav em {wavDir}.");
    }

    var normalize = !options.Contains("--sem-normalizar");
    var phrases = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    if (File.Exists(output))
    {
        File.Delete(output);
    }

    using (var zip = ZipFile.Open(output, ZipArchiveMode.Create))
    {
        foreach (var (path, match) in files)
        {
            var key = match.Groups["key"].Value;
            var (samples, rate) = WavFile.ReadMono(path);
            var audio = AudioProcessing.Resample(samples, rate, OpusClipCodec.SampleRate);
            audio = AudioProcessing.TrimSilence(audio, OpusClipCodec.SampleRate);
            if (normalize)
            {
                audio = AudioProcessing.Normalize(audio, targetLufs: -16);
            }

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
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{entryName}: {audio.Length / (double)OpusClipCodec.SampleRate:F2} s"));
        }

        var manifest = new VoicePackManifest
        {
            Id = id,
            Name = Option(options, "--nome", id),
            Locale = manifestLocale,
            Type = type,
            Version = Option(options, "--versao", "1.0.0"),
            RadioPrerendered = options.Contains("--radio-gravado"),
            Phrases = phrases.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal),
        };

        using var manifestStream = zip.CreateEntry("pack.json").Open();
        manifestStream.Write(manifest.ToJson());
    }

    Console.WriteLine($"Pacote criado: {Path.GetFullPath(output)} ({new FileInfo(output).Length / 1024.0:F0} KB, {files.Count} áudios)");
    return Validate(output);
}

static int Validate(string packPath)
{
    var pack = VoicePack.Load(packPath, OpusClipCodec.SampleRate);
    var catalog = PhraseCatalog.Spotter;
    var keys = catalog.Keys;
    var missing = keys.Where(k => !pack.Phrases.ContainsKey(k)).ToList();
    var extra = pack.Phrases.Keys.Where(k => !keys.Contains(k)).ToList();
    var coverage = 100.0 * (keys.Count - missing.Count) / keys.Count;

    Console.WriteLine($"{pack.Manifest.Name} ({pack.Manifest.Id}) · {pack.Manifest.Locale} · {pack.Manifest.Type} · rádio {(pack.Manifest.RadioPrerendered ? "gravado" : "em tempo real")}");
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Cobertura do catálogo: {coverage:F0}% ({keys.Count - missing.Count}/{keys.Count})"));
    foreach (var key in missing)
    {
        Console.WriteLine($"  falta: {key}");
    }

    foreach (var key in extra)
    {
        Console.WriteLine($"  fora do catálogo: {key}");
    }

    // Avisos do spotter precisam ser curtos para não ficarem desatualizados enquanto tocam.
    foreach (var (key, clips) in pack.Phrases.Where(p => p.Key.StartsWith("spotter.car_", StringComparison.Ordinal) || p.Key.StartsWith("spotter.clear_", StringComparison.Ordinal)))
    {
        var longest = clips.Max(c => c.Duration.TotalSeconds);
        if (longest > 1.2)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  aviso: {key} tem variação de {longest:F2} s (o ideal é ≤ 1,2 s)"));
        }
    }

    return missing.Count == 0 ? 0 : 3;
}

static void WarnMissing(PhraseCatalog catalog, string locale)
{
    var missing = catalog.MissingFor(locale);
    if (missing.Count > 0)
    {
        Console.Error.WriteLine($"aviso: {missing.Count} chaves sem texto em {locale}: {string.Join(", ", missing)}");
    }
}

static string Required(string[] options, string name) =>
    Option<string?>(options, name, null) ?? throw new ArgumentException($"Opção obrigatória: {name}");

static T Option<T>(string[] options, string name, T fallback)
{
    var index = Array.IndexOf(options, name);
    if (index < 0 || index + 1 >= options.Length)
    {
        return fallback;
    }

    var raw = options[index + 1];
    return typeof(T) == typeof(double)
        ? (T)(object)double.Parse(raw, CultureInfo.InvariantCulture)
        : (T)(object)raw;
}
