using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaceSpotter.Audio.Packs;

/// <summary>Tipo de voz de um pacote (RF-11).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<VoicePackType>))]
public enum VoicePackType
{
    /// <summary>Gravado por um locutor.</summary>
    [JsonStringEnumMemberName("human")]
    Human,

    /// <summary>Gerado por TTS neural (pré-gerado pelo PackTool).</summary>
    [JsonStringEnumMemberName("tts")]
    Tts,
}

/// <summary>Manifesto <c>pack.json</c> de um pacote de voz.</summary>
public sealed record VoicePackManifest
{
    /// <summary>Versão do formato do manifesto.</summary>
    public int Format { get; init; } = 1;

    /// <summary>Identificador estável (ex.: <c>ptbr-piper-faber</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Nome exibido (ex.: <c>Faber</c>).</summary>
    public required string Name { get; init; }

    /// <summary>Idioma BCP-47 (ex.: <c>pt-BR</c>).</summary>
    public required string Locale { get; init; }

    public required VoicePackType Type { get; init; }

    /// <summary>Versão do pacote (semver).</summary>
    public string Version { get; init; } = "1.0.0";

    /// <summary>O efeito de rádio já vem gravado; se <c>false</c>, o app aplica em tempo real.</summary>
    public bool RadioPrerendered { get; init; }

    /// <summary>Autor do pacote, em texto livre. Opcional e só exibido (RN-59).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Author { get; init; }

    /// <summary>Licença declarada, em texto livre. Opcional e só exibida, sem verificação (RN-59).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? License { get; init; }

    /// <summary>Crédito da voz ou da ferramenta, em texto livre. Opcional e só exibido (RN-59).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Credit { get; init; }

    /// <summary>Chave da frase → arquivos de variação dentro do pacote.</summary>
    public required Dictionary<string, string[]> Phrases { get; init; }

    public static VoicePackManifest Parse(ReadOnlySpan<byte> json)
    {
        VoicePackManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(json, VoicePackJsonContext.Default.VoicePackManifest);
        }
        catch (JsonException ex)
        {
            // Um pack.json malformado recusa só este pacote; quem carrega trata InvalidDataException (RN-69).
            throw new InvalidDataException($"pack.json inválido: {ex.Message}", ex);
        }

        if (manifest is null)
        {
            throw new InvalidDataException("pack.json vazio.");
        }

        if (manifest.Format != 1)
        {
            throw new InvalidDataException($"Formato de pack.json não suportado: {manifest.Format}.");
        }

        return manifest;
    }

    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, VoicePackJsonContext.Default.VoicePackManifest);
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(VoicePackManifest))]
internal sealed partial class VoicePackJsonContext : JsonSerializerContext;
