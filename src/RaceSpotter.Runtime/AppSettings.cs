using System.Text.Json;
using System.Text.Json.Serialization;
using RaceSpotter.Audio;
using RaceSpotter.Core.Spotter;

namespace RaceSpotter.Runtime;

/// <summary>Configurações do usuário (RF-22), salvas em JSON em %APPDATA%\RaceSpotter\settings.json.</summary>
public sealed record AppSettings
{
    public int Format { get; init; } = 1;

    // Interface
    public string UiLanguage { get; init; } = "pt-BR";
    public bool StartWithWindows { get; init; }

    // Jogos
    public bool LeMansUltimateEnabled { get; init; } = true;
    public bool Automobilista2Enabled { get; init; } = true;
    public bool AccEnabled { get; init; } = true;
    public bool IRacingEnabled { get; init; } = true;

    // Spotter
    public bool SpotterEnabled { get; init; } = true;
    public double StillThereSeconds { get; init; } = 3;
    public int ClearDelayMs { get; init; } = 150;
    public int OvalClearDelayMs { get; init; } = 500;
    public int OverlapConfirmMs { get; init; }
    public int MinSpeedKmh { get; init; } = 36;
    public bool ThreeWideCalls { get; init; } = true;
    public bool OvalMode { get; init; }
    public bool OvalInsideIsLeft { get; init; } = true;
    public bool IgnoreCarsInPit { get; init; } = true;
    public double CarLength { get; init; } = 4.5;
    public double CarWidth { get; init; } = 1.8;

    // Voz e áudio
    public string? VoicePackId { get; init; }
    public double Volume { get; init; } = 0.8;

    /// <summary>Id do dispositivo de saída escolhido (RN-29), ou <c>null</c> para o padrão do Windows.</summary>
    public string? AudioDeviceId { get; init; }
    public bool RadioEnabled { get; init; } = true;
    public double RadioIntensity { get; init; } = 0.6;
    public double RadioCompression { get; init; } = 0.5;
    public double RadioNoise { get; init; } = 0.15;
    public bool StartBeep { get; init; } = true;
    public bool EndBeep { get; init; }

    /// <summary>Converte para as opções do motor do spotter.</summary>
    public SpotterOptions ToSpotterOptions() => SpotterOptions.Default with
    {
        CarLength = (float)CarLength,
        CarWidth = (float)CarWidth,
        MinPlayerSpeed = MinSpeedKmh / 3.6f,
        IgnoreCarsInPit = IgnoreCarsInPit,
        OverlapConfirm = TimeSpan.FromMilliseconds(OverlapConfirmMs),
        ClearDelay = TimeSpan.FromMilliseconds(OvalMode ? OvalClearDelayMs : ClearDelayMs),
        StillThereInterval = TimeSpan.FromSeconds(StillThereSeconds),
    };

    public RadioSettings ToRadioSettings() => new()
    {
        Intensity = RadioEnabled ? (float)RadioIntensity : 0f,
        Compression = (float)RadioCompression,
        Noise = RadioEnabled ? (float)RadioNoise : 0f,
    };
}

/// <summary>Lê e grava <see cref="AppSettings"/>. Arquivo inválido ou ausente vira o padrão.</summary>
public sealed class SettingsStore
{
    public SettingsStore(string? path = null)
    {
        Path = path ?? System.IO.Path.Combine(AppDataFolder, "settings.json");
    }

    /// <summary>%APPDATA%\RaceSpotter.</summary>
    public static string AppDataFolder { get; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RaceSpotter");

    public string Path { get; }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                return JsonSerializer.Deserialize(File.ReadAllBytes(Path), SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
            }
        }
        catch (JsonException)
        {
            // Arquivo corrompido: volta ao padrão sem derrubar o app.
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJsonContext.Default.AppSettings));
        File.Move(temp, Path, overwrite: true); // grava inteiro ou nada
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
