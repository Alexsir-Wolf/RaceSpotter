using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime;

/// <summary>Uma opção do seletor de perfil da página Spotter (UI-04.perfil, RN-26).</summary>
/// <param name="Game">Jogo do perfil.</param>
/// <param name="Available">O jogo já tem adaptador; senão, o perfil só vale quando ele chegar ("em breve").</param>
/// <param name="Connected">É o jogo conectado agora, cujo perfil está em uso.</param>
public sealed record ProfileChoice(GameId Game, bool Available, bool Connected)
{
    /// <summary>Opções na ordem de <paramref name="games"/>, marcando as disponíveis e a conectada.</summary>
    public static IReadOnlyList<ProfileChoice> For(IReadOnlyList<GameId> games, IReadOnlyList<GameId> supported, GameId connected)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(supported);
        var choices = new ProfileChoice[games.Count];
        for (var i = 0; i < games.Count; i++)
        {
            choices[i] = new ProfileChoice(games[i], supported.Contains(games[i]), connected != GameId.None && games[i] == connected);
        }

        return choices;
    }
}

/// <summary>
/// Estado do serviço que as páginas de configuração mostram ao serem montadas. Com a página aberta, a janela compara o
/// estado atual com o da montagem e remonta a página quando ele muda (T-30).
/// </summary>
/// <param name="ActiveProfileGame">Jogo conectado, cujo perfil está em uso (dica da UI-04.perfil).</param>
/// <param name="AudioDeviceMissing">O dispositivo escolhido não está disponível (aviso da UI-06.dispositivoRemovido).</param>
public readonly record struct SettingsPageState(GameId ActiveProfileGame, bool AudioDeviceMissing)
{
    /// <summary>A página Spotter mostra algo diferente do que foi montado.</summary>
    public bool ChangesSpotterPage(SettingsPageState shown) => ActiveProfileGame != shown.ActiveProfileGame;

    /// <summary>A página Áudio e rádio mostra algo diferente do que foi montado.</summary>
    public bool ChangesAudioPage(SettingsPageState shown) => AudioDeviceMissing != shown.AudioDeviceMissing;
}
