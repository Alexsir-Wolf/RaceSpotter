using RaceSpotter.Core.Spotter;
using RaceSpotter.Localization;
using RaceSpotter.Runtime;
using static RaceSpotter.Core.Spotter.SpotterCall;

namespace RaceSpotter.Runtime.Tests;

public class CallPhrasesTests
{
    [Theory]
    [InlineData(CarLeft, "spotter.car_left")]
    [InlineData(CarRight, "spotter.car_right")]
    [InlineData(ThreeWideMiddle, "spotter.three_wide_middle")]
    [InlineData(ThreeWideYouOnLeft, "spotter.three_wide_you_on_left")]
    [InlineData(StillThere, "spotter.still_there")]
    [InlineData(ClearAllRound, "spotter.clear_all_round")]
    public void Modo_normal_usa_esquerda_e_direita(SpotterCall call, string key)
    {
        Assert.Equal(key, CallPhrases.KeyFor(call, ovalMode: false, insideIsLeft: true, threeWideCalls: true));
    }

    [Theory]
    [InlineData(true, CarLeft, "spotter.car_inside")]
    [InlineData(true, CarRight, "spotter.car_outside")]
    [InlineData(true, ClearLeft, "spotter.clear_inside")]
    [InlineData(true, ThreeWideYouOnLeft, "spotter.three_wide_you_on_inside")]
    [InlineData(false, CarLeft, "spotter.car_outside")]
    [InlineData(false, ClearRight, "spotter.clear_inside")]
    public void Modo_oval_traduz_para_dentro_e_fora(bool insideIsLeft, SpotterCall call, string key)
    {
        Assert.Equal(key, CallPhrases.KeyFor(call, ovalMode: true, insideIsLeft, threeWideCalls: true));
    }

    [Fact]
    public void Sem_tres_lado_a_lado_avisa_so_o_lado_com_carro()
    {
        Assert.Equal("spotter.car_right", CallPhrases.KeyFor(ThreeWideYouOnLeft, false, true, threeWideCalls: false));
        Assert.Equal("spotter.car_left", CallPhrases.KeyFor(ThreeWideYouOnRight, false, true, threeWideCalls: false));
    }

    [Fact]
    public void Toda_chave_gerada_existe_no_catalogo()
    {
        var keys = PhraseCatalog.Spotter.Keys.ToHashSet();
        foreach (var call in Enum.GetValues<SpotterCall>().Where(c => c != None))
        {
            foreach (var oval in new[] { false, true })
            {
                foreach (var insideLeft in new[] { false, true })
                {
                    var key = CallPhrases.KeyFor(call, oval, insideLeft, threeWideCalls: true);
                    Assert.True(key is not null && keys.Contains(key), $"{call} (oval={oval}, dentro=esq:{insideLeft}) → {key}");
                }
            }
        }
    }
}

public class SettingsTests
{
    [Fact]
    public void Converte_para_as_opcoes_do_motor()
    {
        var settings = new AppSettings { MinSpeedKmh = 72, ClearDelayMs = 200, OvalClearDelayMs = 600, StillThereSeconds = 2.5, CarLength = 5 };

        var normal = settings.ToSpotterOptions();
        var oval = (settings with { OvalMode = true }).ToSpotterOptions();

        Assert.Equal(20f, normal.MinPlayerSpeed, 0.01f);
        Assert.Equal(TimeSpan.FromMilliseconds(200), normal.ClearDelay);
        Assert.Equal(TimeSpan.FromMilliseconds(600), oval.ClearDelay);
        Assert.Equal(TimeSpan.FromSeconds(2.5), normal.StillThereInterval);
        Assert.Equal(5f, normal.CarLength);
    }

    [Fact]
    public void Radio_desligado_zera_intensidade_e_chiado()
    {
        var radio = new AppSettings { RadioEnabled = false }.ToRadioSettings();

        Assert.Equal(0f, radio.Intensity);
        Assert.Equal(0f, radio.Noise);
    }

    [Fact]
    public void Grava_e_le_o_arquivo_de_configuracoes()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rs-settings-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            var original = new AppSettings { UiLanguage = "en", OvalMode = true, Volume = 0.42, VoicePackId = "ptbr-piper-faber" };

            store.Save(original);

            Assert.Equal(original, store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Arquivo_ausente_ou_corrompido_volta_ao_padrao()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rs-settings-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            Assert.Equal(new AppSettings(), store.Load());

            File.WriteAllText(path, "{ isto não é json");
            Assert.Equal(new AppSettings(), store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }
}

[Collection(UiTextCollection.Name)]
public class UiTextTests
{
    [Fact]
    public void Ingles_tem_todos_os_textos_do_portugues()
    {
        Assert.Empty(UiText.MissingKeys("en"));
    }

    [Fact]
    public void Troca_de_idioma_avisa_a_interface()
    {
        var changed = 0;
        void Handler() => changed++;
        UiText.LanguageChanged += Handler;
        try
        {
            UiText.Language = "pt-BR";
            UiText.Language = "en";
            Assert.Equal("Dashboard", UiText.Get("nav.dashboard"));
            UiText.Language = "pt-BR";
            Assert.Equal("Painel", UiText.Get("nav.dashboard"));
            Assert.True(changed >= 2);
        }
        finally
        {
            UiText.LanguageChanged -= Handler;
        }
    }
}
