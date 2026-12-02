using System.Text.Json;
using System.Text.Json.Serialization;
using RaceSpotter.Audio;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime;

/// <summary>Configurações do usuário (RF-22), salvas em JSON em %APPDATA%\RaceSpotter\settings.json.</summary>
/// <remarks>
/// <para>Formato 2 (T-25): as configurações do spotter ficam num perfil por jogo (RN-26), aplicado quando o jogo
/// conecta. Os campos do spotter na raiz são o perfil padrão: valem sem jogo conectado e para jogos ainda sem perfil.</para>
/// <para>O formato 1 (0.1.0) só tinha os campos na raiz. Ao carregar, ele vira o perfil do Le Mans Ultimate, o único
/// jogo daquela versão, e continua como perfil padrão: nada se perde (<see cref="Migrate"/>).</para>
/// </remarks>
public sealed record AppSettings
{
    /// <summary>Formato atual do arquivo.</summary>
    public const int CurrentFormat = 2;

    public int Format { get; init; } = CurrentFormat;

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

    // Perfil padrão do spotter (sem jogo conectado ou jogo sem perfil próprio).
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

    // Perfis por jogo (RN-26); null = usa o perfil padrão.
    public SpotterProfile? LeMansUltimateProfile { get; init; }
    public SpotterProfile? Automobilista2Profile { get; init; }
    public SpotterProfile? AccProfile { get; init; }
    public SpotterProfile? IRacingProfile { get; init; }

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

    /// <summary>Perfil padrão, a partir dos campos do spotter na raiz.</summary>
    public SpotterProfile DefaultProfile => new()
    {
        StillThereSeconds = StillThereSeconds,
        ClearDelayMs = ClearDelayMs,
        OvalClearDelayMs = OvalClearDelayMs,
        OverlapConfirmMs = OverlapConfirmMs,
        MinSpeedKmh = MinSpeedKmh,
        ThreeWideCalls = ThreeWideCalls,
        OvalMode = OvalMode,
        OvalInsideIsLeft = OvalInsideIsLeft,
        IgnoreCarsInPit = IgnoreCarsInPit,
        CarLength = CarLength,
        CarWidth = CarWidth,
    };

    /// <summary>Perfil do jogo (RN-26), ou o padrão se o jogo ainda não tem perfil ou nenhum jogo está conectado.</summary>
    public SpotterProfile ProfileFor(GameId game) => game switch
    {
        GameId.LeMansUltimate => LeMansUltimateProfile,
        GameId.Automobilista2 => Automobilista2Profile,
        GameId.AssettoCorsaCompetizione => AccProfile,
        GameId.IRacing => IRacingProfile,
        _ => null,
    } ?? DefaultProfile;

    /// <summary>Troca o perfil do jogo. Sem jogo (<see cref="GameId.None"/>), troca o perfil padrão.</summary>
    public AppSettings WithProfile(GameId game, SpotterProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return game switch
        {
            GameId.LeMansUltimate => this with { LeMansUltimateProfile = profile },
            GameId.Automobilista2 => this with { Automobilista2Profile = profile },
            GameId.AssettoCorsaCompetizione => this with { AccProfile = profile },
            GameId.IRacing => this with { IRacingProfile = profile },
            _ => this with
            {
                StillThereSeconds = profile.StillThereSeconds,
                ClearDelayMs = profile.ClearDelayMs,
                OvalClearDelayMs = profile.OvalClearDelayMs,
                OverlapConfirmMs = profile.OverlapConfirmMs,
                MinSpeedKmh = profile.MinSpeedKmh,
                ThreeWideCalls = profile.ThreeWideCalls,
                OvalMode = profile.OvalMode,
                OvalInsideIsLeft = profile.OvalInsideIsLeft,
                IgnoreCarsInPit = profile.IgnoreCarsInPit,
                CarLength = profile.CarLength,
                CarWidth = profile.CarWidth,
            },
        };
    }

    /// <summary>Opções do motor com o perfil do jogo (RN-26, RN-10).</summary>
    public SpotterOptions ToSpotterOptions(GameId game) => ProfileFor(game).ToSpotterOptions();

    /// <summary>Opções do motor com o perfil padrão.</summary>
    public SpotterOptions ToSpotterOptions() => DefaultProfile.ToSpotterOptions();

    /// <summary>
    /// Leva um arquivo de formato antigo ao atual. Formato 1 (0.1.0): os campos da raiz viram o perfil do Le Mans
    /// Ultimate e continuam como padrão.
    /// </summary>
    public AppSettings Migrate() => Format >= CurrentFormat
        ? this
        : this with { Format = CurrentFormat, LeMansUltimateProfile = LeMansUltimateProfile ?? DefaultProfile };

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
                return (JsonSerializer.Deserialize(File.ReadAllBytes(Path), SettingsJsonContext.Default.AppSettings) ?? new AppSettings()).Migrate();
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
[JsonSerializable(typeof(SpotterProfile))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
