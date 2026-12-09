using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using RaceSpotter.Audio.Packs;

namespace RaceSpotter.Audio.Tests;

/// <summary>Pacotes hostis recusados no carregamento (RN-69, CA-70).</summary>
public class VoicePackSecurityTests
{
    private const int Rate = OpusClipCodec.SampleRate;

    [Theory]
    [InlineData(@"..\..\outro.rsop")]
    [InlineData("../fora.rsop")]
    [InlineData(@"sub\..\..\fora.rsop")]
    [InlineData(@"C:\a.rsop")]
    [InlineData("C:a.rsop")]
    [InlineData("/a.rsop")]
    [InlineData("clipe.rsop:fluxo")]
    public void CA_70_caminho_fora_da_raiz_e_recusado(string file)
    {
        var manifest = Manifest(("spotter.car_left", file));
        var clip = OpusClipCodec.Encode(Sine(0.1));

        var ex = Assert.Throws<InvalidDataException>(
            () => VoicePack.Load(name => name == "pack.json" ? manifest.ToJson() : clip, Rate));

        Assert.Contains("Caminho inválido", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Nome_com_pontos_dentro_da_raiz_continua_valido()
    {
        var manifest = Manifest(("spotter.car_left", "sub/clipe..v2.rsop"));
        var clip = OpusClipCodec.Encode(Sine(0.1));

        var pack = VoicePack.Load(name => name == "pack.json" ? manifest.ToJson() : clip, Rate);

        Assert.Single(pack.Phrases["spotter.car_left"]);
    }

    [Fact]
    public void CA_70_pacote_em_pasta_nao_le_fora_da_pasta()
    {
        var root = TempDir();
        try
        {
            var pack = Directory.CreateDirectory(Path.Combine(root, "pacote")).FullName;
            File.WriteAllBytes(Path.Combine(root, "fora.rsop"), OpusClipCodec.Encode(Sine(0.1)));
            File.WriteAllBytes(Path.Combine(pack, "pack.json"), Manifest(("spotter.car_left", "../fora.rsop")).ToJson());

            var ex = Assert.Throws<InvalidDataException>(() => VoicePack.Load(pack, Rate));

            Assert.Contains("Caminho inválido", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CA_70_arquivo_descompactado_acima_de_10_MB_e_recusado()
    {
        var path = TempFile();
        try
        {
            WriteZip(path, Manifest(("spotter.car_left", "grande.rsop")), ("grande.rsop", new byte[VoicePackLimits.MaxEntryBytes + 1]));

            var ex = Assert.Throws<InvalidDataException>(() => VoicePack.Load(path, Rate));

            Assert.Contains("maior que 10 MB", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CA_70_entrada_que_declara_1_KB_e_descompacta_11_MB_e_recusada()
    {
        var path = TempFile();
        try
        {
            WriteZip(path, Manifest(("spotter.car_left", "mente.rsop")), ("mente.rsop", new byte[11 * 1024 * 1024]));
            PatchDeclaredSize(path, "mente.rsop", 1024);

            using (var zip = ZipFile.OpenRead(path))
            {
                Assert.Equal(1024, zip.GetEntry("mente.rsop")!.Length); // o cabeçalho mente de fato
            }

            Assert.Throws<InvalidDataException>(() => VoicePack.Load(path, Rate));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CA_70_clipe_de_16_s_e_recusado()
    {
        var manifest = Manifest(("spotter.car_left", "longo.rsop"));
        var clip = OpusClipCodec.Encode(Sine(16));

        var ex = Assert.Throws<InvalidDataException>(
            () => VoicePack.Load(name => name == "pack.json" ? manifest.ToJson() : clip, Rate));

        Assert.Contains("mais de 15 s", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Clipe_de_15_s_ainda_e_aceito()
    {
        var decoded = OpusClipCodec.Decode(OpusClipCodec.Encode(Sine(VoicePackLimits.MaxClipSeconds)));

        Assert.Equal(VoicePackLimits.MaxClipSeconds * Rate, decoded.Length);
    }

    [Fact]
    public void Cabecalho_que_declara_horas_e_recusado_antes_de_alocar()
    {
        var clip = OpusClipCodec.Encode(Sine(0.1));
        BinaryPrimitives.WriteInt32LittleEndian(clip.AsSpan(13), int.MaxValue); // total de amostras

        var ex = Assert.Throws<InvalidDataException>(() => OpusClipCodec.Decode(clip));

        Assert.Contains("mais de 15 s", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Cabecalho_com_quadro_gigante_e_recusado()
    {
        var clip = OpusClipCodec.Encode(Sine(0.1));
        BinaryPrimitives.WriteInt32LittleEndian(clip.AsSpan(9), int.MaxValue); // amostras por pacote

        var ex = Assert.Throws<InvalidDataException>(() => OpusClipCodec.Decode(clip));

        Assert.Contains("Cabeçalho de clipe inválido", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Manifesto_malformado_vira_pacote_invalido()
    {
        Assert.Throws<InvalidDataException>(() => VoicePackManifest.Parse("{ \"id\": "u8));
        Assert.Throws<InvalidDataException>(() => VoicePackManifest.Parse("""{ "format": 1 }"""u8)); // sem campos obrigatórios
    }

    [Theory]
    [InlineData("pack.json")]
    [InlineData("sub/clipe.rsop")]
    [InlineData(@"sub\clipe.rsop")]
    public void Caminho_relativo_dentro_da_raiz_e_aceito(string name) => VoicePackLimits.CheckRelativePath(name);

    private static VoicePackManifest Manifest(params (string Key, string File)[] phrases) => new()
    {
        Id = "hostil",
        Name = "Hostil",
        Locale = "pt-BR",
        Type = VoicePackType.Human,
        Phrases = phrases.ToDictionary(p => p.Key, p => new[] { p.File }),
    };

    private static float[] Sine(double seconds)
    {
        var samples = new float[(int)(seconds * Rate)];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = 0.3f * MathF.Sin(2 * MathF.PI * 300f * i / Rate);
        }

        return samples;
    }

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}.rspack");

    private static string TempDir() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}")).FullName;

    private static void WriteZip(string path, VoicePackManifest manifest, params (string Name, byte[] Data)[] entries)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var stream = zip.CreateEntry("pack.json").Open())
        {
            stream.Write(manifest.ToJson());
        }

        foreach (var (name, data) in entries)
        {
            using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
            stream.Write(data);
        }
    }

    /// <summary>
    /// Reescreve o tamanho descompactado declarado de uma entrada no cabeçalho local (offset 22) e no diretório
    /// central (offset 24), simulando um zip forjado.
    /// </summary>
    private static void PatchDeclaredSize(string path, string entryName, uint size)
    {
        var bytes = File.ReadAllBytes(path);
        var name = Encoding.UTF8.GetBytes(entryName);
        var patched = 0;
        for (var i = 0; i + 46 < bytes.Length; i++)
        {
            var signature = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i));
            var (nameOffset, sizeOffset) = signature switch
            {
                0x04034b50 => (30, 22),
                0x02014b50 => (46, 24),
                _ => (0, 0),
            };

            if (nameOffset == 0)
            {
                continue;
            }

            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i + (signature == 0x04034b50 ? 26 : 28)));
            if (nameLength == name.Length && bytes.AsSpan(i + nameOffset, nameLength).SequenceEqual(name))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i + sizeOffset), size);
                patched++;
            }
        }

        Assert.Equal(2, patched);
        File.WriteAllBytes(path, bytes);
    }
}
