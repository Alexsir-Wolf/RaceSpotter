using System.IO.Compression;
using System.Runtime.Versioning;
using RaceSpotter.Audio.Packs;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Um pacote hostil na pasta é recusado sem impedir os outros de carregar (RN-69, CA-70).</summary>
[SupportedOSPlatform("windows")]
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
