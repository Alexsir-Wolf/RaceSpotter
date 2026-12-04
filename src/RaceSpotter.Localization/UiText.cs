namespace RaceSpotter.Localization;

/// <summary>
/// Textos da interface (RF-16). Troca de idioma em tempo real: a UI escuta <see cref="LanguageChanged"/>
/// e remonta a tela atual. Chave ausente no idioma cai para o inglês e, por fim, para a própria chave.
/// </summary>
public static class UiText
{
    private static readonly Dictionary<string, Dictionary<string, string>> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt-BR"] = new()
        {
            ["app.tagline"] = "Spotter por voz para simracing",
            ["nav.dashboard"] = "Painel",
            ["nav.games"] = "Jogos",
            ["nav.spotter"] = "Spotter",
            ["nav.voice"] = "Voz e idioma",
            ["nav.audio"] = "Áudio e rádio",
            ["status.connected"] = "Conectado ao {0}",
            ["status.waiting"] = "Aguardando um jogo",
            ["status.awaitingSession"] = "Jogo aberto, aguardando sessão",
            ["status.paused"] = "Silenciado até {0}",
            ["status.rate"] = "{0} Hz",
            ["status.incompatible"] = "{0}: versão do jogo incompatível. Verifique se há atualização do RaceSpotter.",
            ["spotter.active"] = "Spotter ativo",
            ["spotter.paused"] = "Spotter pausado",
            ["tray.test"] = "Testar voz",
            ["tray.pause"] = "Silenciar por 10 minutos",
            ["tray.resume"] = "Voltar a falar",
            ["tray.settings"] = "Abrir configurações",
            ["tray.exit"] = "Sair do RaceSpotter",
            ["tray.update"] = "Atualização {0} pronta: reiniciar agora",
            ["dashboard.radar"] = "Radar lateral",
            ["dashboard.live"] = "ao vivo",
            ["dashboard.left"] = "ESQ",
            ["dashboard.right"] = "DIR",
            ["dashboard.you"] = "VOCÊ",
            ["dashboard.voice"] = "Voz ativa",
            ["dashboard.noPack"] = "Nenhum pacote de voz instalado",
            ["dashboard.performance"] = "Desempenho",
            ["dashboard.readRate"] = "Leitura",
            ["dashboard.history"] = "Últimos avisos",
            ["dashboard.noHistory"] = "Nenhum aviso ainda.",
            ["dashboard.audioError"] = "Sem saída de áudio: {0}",
            ["games.title"] = "Jogos",
            ["games.subtitle"] = "O RaceSpotter procura os jogos abertos a cada segundo e conecta sozinho. Nenhum plugin é necessário.",
            ["games.enable"] = "Ativar spotter neste jogo",
            ["games.available"] = "Disponível",
            ["games.soon"] = "Em breve",
            ["games.startup"] = "Inicialização",
            ["games.startWithWindows"] = "Iniciar com o Windows",
            ["games.startWithWindowsHint"] = "Abre minimizado no tray",
            ["spotterPage.subtitle"] = "Quando e como os avisos de carro ao lado são falados.",
            ["spotterPage.timing"] = "Tempos",
            ["spotterPage.stillThere"] = "Repetir “ainda aí” a cada",
            ["spotterPage.clearDelay"] = "Espera antes do “livre”",
            ["spotterPage.ovalClearDelay"] = "Espera do “livre” em oval",
            ["spotterPage.confirm"] = "Confirmar sobreposição por",
            ["spotterPage.minSpeed"] = "Velocidade mínima",
            ["spotterPage.behavior"] = "Comportamento",
            ["spotterPage.threeWide"] = "Avisar três lado a lado",
            ["spotterPage.threeWideHint"] = "Inclui “você no meio” e dois carros do mesmo lado.",
            ["spotterPage.oval"] = "Modo oval",
            ["spotterPage.ovalHint"] = "Fala “por dentro” e “por fora” em vez de esquerda e direita.",
            ["spotterPage.insideLeft"] = "Em oval, por dentro é a esquerda",
            ["spotterPage.insideLeftHint"] = "Ovais anti-horárias, como a maioria nos EUA.",
            ["spotterPage.pitCars"] = "Ignorar carros no pit lane",
            ["spotterPage.dimensions"] = "Dimensões do carro",
            ["spotterPage.dimensionsHint"] = "Usadas quando o jogo não informa o tamanho do carro.",
            ["spotterPage.length"] = "Comprimento",
            ["spotterPage.width"] = "Largura",
            ["spotterPage.profile"] = "Perfil do jogo",
            ["spotterPage.profileHint"] = "Cada jogo tem as próprias configurações, aplicadas sozinhas quando ele conecta.",
            ["spotterPage.profileActive"] = "Este é o jogo conectado: as mudanças valem na hora.",
            ["spotterPage.profileSoon"] = "{0} (em breve)",
            ["spotterPage.profileUnavailable"] = "Este jogo ainda não tem adaptador: o perfil vale quando ele chegar.",
            ["spotterPage.reset"] = "Restaurar padrão",
            ["voice.subtitle"] = "Escolha quem fala com você no rádio.",
            ["voice.uiLanguage"] = "Idioma da interface",
            ["voice.packs"] = "Pacotes instalados",
            ["voice.human"] = "Gravação humana",
            ["voice.tts"] = "TTS neural",
            ["voice.radioRecorded"] = "rádio já gravado",
            ["voice.radioLive"] = "rádio em tempo real",
            ["voice.noPacks"] = "Nenhum pacote encontrado. Coloque arquivos .rspack em: {0}",
            ["voice.try"] = "Ouvir uma frase",
            ["audio.subtitle"] = "Volume e o efeito de rádio aplicado às vozes neurais.",
            ["audio.output"] = "Saída",
            ["audio.device"] = "Dispositivo padrão do Windows",
            ["audio.deviceLabel"] = "Dispositivo de saída",
            ["audio.deviceDisconnected"] = "Dispositivo escolhido (desconectado)",
            ["audio.deviceMissing"] = "O dispositivo escolhido não está disponível. O áudio sai no padrão do Windows até ele voltar.",
            ["audio.volume"] = "Volume",
            ["audio.radio"] = "Efeito de rádio",
            ["audio.radioHint"] = "Aplicado só a pacotes sem rádio gravado. Faixa de voz de 300 a 3.400 Hz.",
            ["audio.intensity"] = "Intensidade",
            ["audio.compression"] = "Compressão",
            ["audio.noise"] = "Ruído de fundo",
            ["audio.beepOpen"] = "Bipe ao abrir o rádio",
            ["audio.beepOpenHint"] = "Só antes das mensagens comuns: o spotter nunca espera o bipe.",
            ["audio.beepClose"] = "Bipe ao fechar o rádio",
            ["audio.interruptHint"] = "O spotter sempre interrompe qualquer outra fala.",
        },
        ["en"] = new()
        {
            ["app.tagline"] = "Voice spotter for sim racing",
            ["nav.dashboard"] = "Dashboard",
            ["nav.games"] = "Games",
            ["nav.spotter"] = "Spotter",
            ["nav.voice"] = "Voice & language",
            ["nav.audio"] = "Audio & radio",
            ["status.connected"] = "Connected to {0}",
            ["status.waiting"] = "Waiting for a game",
            ["status.awaitingSession"] = "Game open, waiting for a session",
            ["status.paused"] = "Muted until {0}",
            ["status.rate"] = "{0} Hz",
            ["status.incompatible"] = "{0}: incompatible game version. Check for a RaceSpotter update.",
            ["spotter.active"] = "Spotter on",
            ["spotter.paused"] = "Spotter paused",
            ["tray.test"] = "Test voice",
            ["tray.pause"] = "Mute for 10 minutes",
            ["tray.resume"] = "Unmute",
            ["tray.settings"] = "Open settings",
            ["tray.exit"] = "Quit RaceSpotter",
            ["tray.update"] = "Update {0} ready: restart now",
            ["dashboard.radar"] = "Side radar",
            ["dashboard.live"] = "live",
            ["dashboard.left"] = "LEFT",
            ["dashboard.right"] = "RIGHT",
            ["dashboard.you"] = "YOU",
            ["dashboard.voice"] = "Active voice",
            ["dashboard.noPack"] = "No voice pack installed",
            ["dashboard.performance"] = "Performance",
            ["dashboard.readRate"] = "Read rate",
            ["dashboard.history"] = "Recent calls",
            ["dashboard.noHistory"] = "No calls yet.",
            ["dashboard.audioError"] = "No audio output: {0}",
            ["games.title"] = "Games",
            ["games.subtitle"] = "RaceSpotter checks for running games every second and connects automatically. No plugin required.",
            ["games.enable"] = "Enable spotter for this game",
            ["games.available"] = "Available",
            ["games.soon"] = "Coming soon",
            ["games.startup"] = "Startup",
            ["games.startWithWindows"] = "Start with Windows",
            ["games.startWithWindowsHint"] = "Starts minimized to the tray",
            ["spotterPage.subtitle"] = "When and how side-by-side calls are spoken.",
            ["spotterPage.timing"] = "Timing",
            ["spotterPage.stillThere"] = "Repeat “still there” every",
            ["spotterPage.clearDelay"] = "Delay before “clear”",
            ["spotterPage.ovalClearDelay"] = "Oval “clear” delay",
            ["spotterPage.confirm"] = "Confirm overlap for",
            ["spotterPage.minSpeed"] = "Minimum speed",
            ["spotterPage.behavior"] = "Behavior",
            ["spotterPage.threeWide"] = "Call three wide",
            ["spotterPage.threeWideHint"] = "Includes “in the middle” and two cars on one side.",
            ["spotterPage.oval"] = "Oval mode",
            ["spotterPage.ovalHint"] = "Says “inside” and “outside” instead of left and right.",
            ["spotterPage.insideLeft"] = "On ovals, inside is left",
            ["spotterPage.insideLeftHint"] = "Counter-clockwise ovals, like most in the US.",
            ["spotterPage.pitCars"] = "Ignore cars in the pit lane",
            ["spotterPage.dimensions"] = "Car dimensions",
            ["spotterPage.dimensionsHint"] = "Used when the game doesn't report the car size.",
            ["spotterPage.length"] = "Length",
            ["spotterPage.width"] = "Width",
            ["spotterPage.profile"] = "Game profile",
            ["spotterPage.profileHint"] = "Each game has its own settings, applied automatically when it connects.",
            ["spotterPage.profileActive"] = "This is the connected game: changes apply right away.",
            ["spotterPage.profileSoon"] = "{0} (coming soon)",
            ["spotterPage.profileUnavailable"] = "This game has no adapter yet: the profile applies once it arrives.",
            ["spotterPage.reset"] = "Restore defaults",
            ["voice.subtitle"] = "Choose who talks to you on the radio.",
            ["voice.uiLanguage"] = "Interface language",
            ["voice.packs"] = "Installed packs",
            ["voice.human"] = "Human recording",
            ["voice.tts"] = "Neural TTS",
            ["voice.radioRecorded"] = "radio recorded in",
            ["voice.radioLive"] = "real-time radio",
            ["voice.noPacks"] = "No packs found. Put .rspack files in: {0}",
            ["voice.try"] = "Try a phrase",
            ["audio.subtitle"] = "Volume and the radio effect applied to neural voices.",
            ["audio.output"] = "Output",
            ["audio.device"] = "Windows default device",
            ["audio.deviceLabel"] = "Output device",
            ["audio.deviceDisconnected"] = "Chosen device (disconnected)",
            ["audio.deviceMissing"] = "The chosen device is not available. Audio plays on the Windows default until it is back.",
            ["audio.volume"] = "Volume",
            ["audio.radio"] = "Radio effect",
            ["audio.radioHint"] = "Only for packs without recorded radio. Voice band 300–3,400 Hz.",
            ["audio.intensity"] = "Intensity",
            ["audio.compression"] = "Compression",
            ["audio.noise"] = "Background noise",
            ["audio.beepOpen"] = "Beep when the radio opens",
            ["audio.beepOpenHint"] = "Only before regular messages: the spotter never waits for the beep.",
            ["audio.beepClose"] = "Beep when the radio closes",
            ["audio.interruptHint"] = "The spotter always interrupts any other speech.",
        },
    };

    private static string _language = "pt-BR";

    /// <summary>Idiomas da interface disponíveis (código, nome nativo).</summary>
    public static IReadOnlyList<(string Code, string Name)> Available { get; } = [("pt-BR", "Português (Brasil)"), ("en", "English")];

    /// <summary>Disparado quando o idioma muda.</summary>
    public static event Action? LanguageChanged;

    public static string Language
    {
        get => _language;
        set
        {
            var code = Languages.ContainsKey(value) ? value : value.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "pt-BR";
            if (code == _language)
            {
                return;
            }

            _language = code;
            LanguageChanged?.Invoke();
        }
    }

    /// <summary>Texto da chave no idioma atual.</summary>
    public static string Get(string key) =>
        Languages[_language].TryGetValue(key, out var text) ? text
        : Languages["en"].TryGetValue(key, out var english) ? english
        : key;

    /// <summary>Texto formatado (ex.: <c>"Conectado ao {0}"</c>).</summary>
    public static string Format(string key, params object?[] args) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, Get(key), args);

    /// <summary>Chaves de <paramref name="language"/> ausentes em relação ao pt-BR (para testes).</summary>
    public static IReadOnlyList<string> MissingKeys(string language) =>
        [.. Languages["pt-BR"].Keys.Except(Languages[language].Keys)];
}
