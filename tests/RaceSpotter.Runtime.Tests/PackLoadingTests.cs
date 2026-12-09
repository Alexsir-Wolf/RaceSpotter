using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.Versioning;
using RaceSpotter.Audio.Packs;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Um pacote hostil na pasta é recusado sem impedir os outros de carregar (RN-69, CA-70).</summary>
[SupportedOSPlatform("windows")]
[Collection(TraceCollection.Name)]
public class PackLoadingTests
{
    private const int Rate = OpusClipCodec.SampleRate;

    [Theory]
    [InlineData(@"..\..\outro.rsop")]
    [InlineData(@"C:\a.rsop")]
    public void CA_70_pacote_hostil_e_recusado_e_os_outros_carregam(string hostileFile)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}")).FullName;
        try
        {
            WritePack(Path.Combine(folder, "a-hostil.rspack"), "hostil", hostileFile);
            WritePack(Path.Combine(folder, "b-valido.rspack"), "valido", "car_left.rsop");
            File.WriteAllText(Path.Combine(folder, "c-quebrado.rspack"), "não é zip");

            var packs = SpotterService.LoadPacksFrom([folder, Path.Combine(folder, "nao-existe")], Rate);

            var pack = Assert.Single(packs);
            Assert.Equal("valido", pack.Manifest.Id);
            Assert.Single(pack.Phrases["spotter.car_left"]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void CA_70_motivo_da_recusa_vai_para_o_log_sem_quebra_de_linha_forjada()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}")).FullName;
        var log = new CaptureListener();
        Trace.Listeners.Add(log);
        try
        {
            WritePack(Path.Combine(folder, "hostil.rspack"), "hostil", "..\\x\r\nFORJADO.rsop");

            var packs = SpotterService.LoadPacksFrom([folder], Rate);

            Assert.Empty(packs);
            var line = Assert.Single(log.Lines, l => l.Contains("hostil.rspack", StringComparison.Ordinal));
            Assert.Contains("Caminho inválido", line, StringComparison.Ordinal);
            Assert.DoesNotContain('\r', line);
            Assert.DoesNotContain('\n', line);
        }
        finally
        {
            Trace.Listeners.Remove(log);
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("a\r\nb", "a??b")]
    [InlineData("sem controle", "sem controle")]
    public void Log_troca_caracteres_de_controle(string text, string expected) =>
        Assert.Equal(expected, SpotterService.ForLog(text));

    private sealed class CaptureListener : TraceListener
    {
        private readonly System.Text.StringBuilder _current = new();

        public List<string> Lines { get; } = [];

        public override void Write(string? message) => _current.Append(message);

        public override void WriteLine(string? message)
        {
            _current.Append(message);
            Lines.Add(_current.ToString());
            _current.Clear();
        }
    }

    private static void WritePack(string path, string id, string clipFile)
    {
        var manifest = new VoicePackManifest
        {
            Id = id,
            Name = id,
            Locale = "pt-BR",
            Type = VoicePackType.Tts,
            Phrases = new() { ["spotter.car_left"] = [clipFile] },
        };

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var stream = zip.CreateEntry("pack.json").Open())
        {
            stream.Write(manifest.ToJson());
        }

        // A entrada existe com o nome do manifesto (inclusive o hostil): a recusa vem do caminho, não da ausência.
        using var clip = zip.CreateEntry(clipFile).Open();
        clip.Write(OpusClipCodec.Encode(new float[Rate / 10]));
    }
}
