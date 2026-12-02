using System.Runtime.Versioning;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Perfis de configuração por jogo e migração do settings.json da 0.1.0 (RN-26, RN-10, CA-29).</summary>
public sealed class SpotterProfileTests
{
    /// <summary>Arquivo gravado pela 0.1.0 (formato 1), com valores fora do padrão.</summary>
    private const string Format1File = """
        {
          "format": 1,
          "uiLanguage": "en",
          "startWithWindows": true,
          "leMansUltimateEnabled": true,
          "automobilista2Enabled": false,
          "accEnabled": true,
          "iRacingEnabled": true,
          "spotterEnabled": false,
          "stillThereSeconds": 2.5,
          "clearDelayMs": 200,
          "ovalClearDelayMs": 700,
          "overlapConfirmMs": 40,
          "minSpeedKmh": 50,
          "threeWideCalls": false,
          "ovalMode": true,
          "ovalInsideIsLeft": false,
          "ignoreCarsInPit": false,
          "carLength": 5.1,
          "carWidth": 2,
          "voicePackId": "ptbr-piper-faber",
          "volume": 0.42,
          "radioEnabled": false,
          "radioIntensity": 0.3,
          "radioCompression": 0.2,
          "radioNoise": 0.05,
          "startBeep": false,
          "endBeep": true
        }
        """;

    private static readonly SpotterProfile Lmu = new() { CarLength = 5, CarWidth = 2 };
    private static readonly SpotterProfile Acc = new() { CarLength = 4.6, CarWidth = 1.9 };

    [Fact]
    public void CA_29_cada_jogo_usa_as_dimensoes_do_proprio_perfil()
    {
        var settings = new AppSettings()
            .WithProfile(GameId.LeMansUltimate, Lmu)
            .WithProfile(GameId.AssettoCorsaCompetizione, Acc);

        var lmu = settings.ToSpotterOptions(GameId.LeMansUltimate);
        var acc = settings.ToSpotterOptions(GameId.AssettoCorsaCompetizione);

        Assert.Equal(5f, lmu.CarLength);
        Assert.Equal(2f, lmu.CarWidth);
        Assert.Equal(4.6f, acc.CarLength);
        Assert.Equal(1.9f, acc.CarWidth);
    }

    [Theory]
    [InlineData(GameId.LeMansUltimate)]
    [InlineData(GameId.Automobilista2)]
    [InlineData(GameId.AssettoCorsaCompetizione)]
    [InlineData(GameId.IRacing)]
    public void Cada_jogo_guarda_o_proprio_perfil_sem_mexer_nos_outros(GameId game)
    {
        var profile = new SpotterProfile { CarLength = 5.5, MinSpeedKmh = 80 };
        var settings = new AppSettings { CarLength = 4.2 }.WithProfile(game, profile);

        Assert.Equal(profile, settings.ProfileFor(game));
        foreach (var other in Enum.GetValues<GameId>().Where(g => g != game))
        {
            Assert.Equal(settings.DefaultProfile, settings.ProfileFor(other));
        }

        Assert.Equal(4.2, settings.DefaultProfile.CarLength);
    }

    [Fact]
    public void Jogo_sem_perfil_e_nenhum_jogo_usam_o_perfil_padrao()
    {
        var settings = new AppSettings { CarLength = 4.8, OvalMode = true };

        Assert.Equal(settings.DefaultProfile, settings.ProfileFor(GameId.IRacing));
        Assert.Equal(settings.DefaultProfile, settings.ProfileFor(GameId.None));
        Assert.Equal(4.8f, settings.ToSpotterOptions(GameId.None).CarLength);
        Assert.Equal(settings.ToSpotterOptions(), settings.ToSpotterOptions(GameId.IRacing));
    }

    [Fact]
    public void Trocar_o_perfil_sem_jogo_troca_o_perfil_padrao()
    {
        var profile = new SpotterProfile { CarLength = 5.2, ClearDelayMs = 300, OvalMode = true, ThreeWideCalls = false };

        var settings = new AppSettings().WithProfile(GameId.None, profile);

        Assert.Equal(profile, settings.DefaultProfile);
        Assert.Null(settings.LeMansUltimateProfile);
    }

    [Fact]
    public void Perfil_padrao_de_fabrica_e_igual_ao_da_raiz_de_fabrica()
    {
        Assert.Equal(new SpotterProfile(), new AppSettings().DefaultProfile);
    }

    [Fact]
    public void Perfil_converte_tempos_e_velocidade_para_o_motor()
    {
        var profile = new SpotterProfile { MinSpeedKmh = 72, ClearDelayMs = 200, OvalClearDelayMs = 600, StillThereSeconds = 2.5, OverlapConfirmMs = 30, IgnoreCarsInPit = false };

        var normal = profile.ToSpotterOptions();
        var oval = (profile with { OvalMode = true }).ToSpotterOptions();

        Assert.Equal(20f, normal.MinPlayerSpeed, 0.01f);
        Assert.Equal(TimeSpan.FromMilliseconds(200), normal.ClearDelay);
        Assert.Equal(TimeSpan.FromMilliseconds(600), oval.ClearDelay);
        Assert.Equal(TimeSpan.FromSeconds(2.5), normal.StillThereInterval);
        Assert.Equal(TimeSpan.FromMilliseconds(30), normal.OverlapConfirm);
        Assert.False(normal.IgnoreCarsInPit);
    }

    [Fact]
    public void CA_29_arquivo_da_0_1_0_e_migrado_sem_perder_nada()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rs-settings-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Format1File);
            var store = new SettingsStore(path);

            var settings = store.Load();

            Assert.Equal(AppSettings.CurrentFormat, settings.Format);

            // O que era global continua igual.
            Assert.Equal("en", settings.UiLanguage);
            Assert.True(settings.StartWithWindows);
            Assert.False(settings.Automobilista2Enabled);
            Assert.False(settings.SpotterEnabled);
            Assert.Equal("ptbr-piper-faber", settings.VoicePackId);
            Assert.Equal(0.42, settings.Volume);
            Assert.False(settings.RadioEnabled);
            Assert.Equal(0.3, settings.RadioIntensity);
            Assert.Equal(0.2, settings.RadioCompression);
            Assert.Equal(0.05, settings.RadioNoise);
            Assert.False(settings.StartBeep);
            Assert.True(settings.EndBeep);

            // As configurações do spotter viram o perfil do LMU e seguem como padrão.
            var expected = new SpotterProfile
            {
                StillThereSeconds = 2.5,
                ClearDelayMs = 200,
                OvalClearDelayMs = 700,
                OverlapConfirmMs = 40,
                MinSpeedKmh = 50,
                ThreeWideCalls = false,
                OvalMode = true,
                OvalInsideIsLeft = false,
                IgnoreCarsInPit = false,
                CarLength = 5.1,
                CarWidth = 2,
            };
            Assert.Equal(expected, settings.LeMansUltimateProfile);
            Assert.Equal(expected, settings.DefaultProfile);
            Assert.Null(settings.AccProfile);

            // Gravado no formato novo, lê de volta igual.
            store.Save(settings);
            Assert.Equal(settings, store.Load());
            Assert.Contains("\"leMansUltimateProfile\"", File.ReadAllText(path), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Migracao_nao_sobrescreve_perfil_existente_e_nao_mexe_no_formato_atual()
    {
        var current = new AppSettings().WithProfile(GameId.LeMansUltimate, Lmu);
        Assert.Same(current, current.Migrate());

        var old = new AppSettings { Format = 1, CarLength = 4.9 }.WithProfile(GameId.LeMansUltimate, Lmu);
        var migrated = old.Migrate();
        Assert.Equal(Lmu, migrated.LeMansUltimateProfile);
        Assert.Equal(AppSettings.CurrentFormat, migrated.Format);
        Assert.Equal(4.9, migrated.DefaultProfile.CarLength);
    }

    [Fact]
    public void Novo_arquivo_ja_nasce_no_formato_atual_sem_perfis()
    {
        var settings = new AppSettings();

        Assert.Equal(2, settings.Format);
        Assert.Null(settings.LeMansUltimateProfile);
        Assert.Equal(settings, settings.Migrate());
    }
}

/// <summary>O serviço aplica o perfil do jogo conectado no motor e nas frases (RN-26, CA-29).</summary>
[SupportedOSPlatform("windows")]
public sealed class SpotterServiceProfileTests
{
    [Fact]
    public void CA_29_ao_conectar_em_cada_jogo_o_motor_usa_o_perfil_dele()
    {
        var settings = new AppSettings { CarLength = 4.5 }
            .WithProfile(GameId.LeMansUltimate, new SpotterProfile { CarLength = 5 })
            .WithProfile(GameId.AssettoCorsaCompetizione, new SpotterProfile { CarLength = 4.6 });
        using var service = new SpotterService(settings);
        service.Apply(settings);
        Assert.Equal(4.5f, service.EngineOptions.CarLength);

        // O mesmo caminho que o loop de telemetria chama ao conectar e desconectar.
        service.OnConnectionChanged(true, GameId.LeMansUltimate);
        Assert.Equal(5f, service.EngineOptions.CarLength);
        Assert.Equal(GameId.LeMansUltimate, service.ActiveProfileGame);

        service.OnConnectionChanged(false, GameId.None);
        Assert.Equal(4.5f, service.EngineOptions.CarLength);
        Assert.Equal(GameId.None, service.ActiveProfileGame);

        service.OnConnectionChanged(true, GameId.AssettoCorsaCompetizione);
        Assert.Equal(4.6f, service.EngineOptions.CarLength);
        Assert.Equal(GameId.AssettoCorsaCompetizione, service.ActiveProfileGame);

        service.OnConnectionChanged(false, GameId.None);
    }

    [Fact]
    public void Desconectar_volta_ao_perfil_padrao_mesmo_com_o_jogo_informado()
    {
        var settings = new AppSettings().WithProfile(GameId.LeMansUltimate, new SpotterProfile { CarLength = 5 });
        using var service = new SpotterService(settings);
        service.OnConnectionChanged(true, GameId.LeMansUltimate);

        service.OnConnectionChanged(false, GameId.LeMansUltimate);

        Assert.Equal(GameId.None, service.ActiveProfileGame);
        Assert.Equal(4.5f, service.EngineOptions.CarLength);
    }

    [Fact]
    public void Mudar_o_perfil_do_jogo_conectado_vale_na_hora_e_o_de_outro_jogo_nao_mexe_no_motor()
    {
        var settings = new AppSettings();
        using var service = new SpotterService(settings);
        service.SetActiveGame(GameId.LeMansUltimate);

        var withLmu = settings.WithProfile(GameId.LeMansUltimate, new SpotterProfile { CarLength = 5.3 });
        service.Apply(withLmu);
        Assert.Equal(5.3f, service.EngineOptions.CarLength, 0.001f);

        service.Apply(withLmu.WithProfile(GameId.IRacing, new SpotterProfile { CarLength = 4.1 }));
        Assert.Equal(5.3f, service.EngineOptions.CarLength, 0.001f);
    }

    [Fact]
    public void Frases_seguem_o_modo_oval_e_o_tres_lado_a_lado_do_perfil_do_jogo()
    {
        var settings = new AppSettings { OvalMode = false, ThreeWideCalls = true }
            .WithProfile(GameId.LeMansUltimate, new SpotterProfile { OvalMode = true, OvalInsideIsLeft = false, ThreeWideCalls = false });
        using var service = new SpotterService(settings);
        service.Apply(settings);

        var road = CallPhrases.KeyFor(SpotterCall.CarLeft, ovalMode: false, insideIsLeft: true, threeWideCalls: true);
        var oval = CallPhrases.KeyFor(SpotterCall.CarLeft, ovalMode: true, insideIsLeft: false, threeWideCalls: false);
        Assert.NotEqual(road, oval);
        Assert.Equal(road, service.PhraseKeyFor(SpotterCall.CarLeft));

        service.SetActiveGame(GameId.LeMansUltimate);
        Assert.Equal(oval, service.PhraseKeyFor(SpotterCall.CarLeft));

        // Sem três lado a lado no perfil, o aviso do meio vira o do lado com carro.
        Assert.Equal(
            CallPhrases.KeyFor(SpotterCall.ThreeWideYouOnLeft, ovalMode: true, insideIsLeft: false, threeWideCalls: false),
            service.PhraseKeyFor(SpotterCall.ThreeWideYouOnLeft));
        Assert.NotEqual(
            CallPhrases.KeyFor(SpotterCall.ThreeWideYouOnLeft, ovalMode: true, insideIsLeft: false, threeWideCalls: true),
            service.PhraseKeyFor(SpotterCall.ThreeWideYouOnLeft));

        service.SetActiveGame(GameId.None);
        Assert.Equal(road, service.PhraseKeyFor(SpotterCall.CarLeft));
    }
}
