using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using RaceSpotter.App.Ui;
using RaceSpotter.Audio.Packs;
using RaceSpotter.Runtime;
using RaceSpotter.Telemetry;
using static RaceSpotter.App.Ui.UiKit;
using static RaceSpotter.Localization.UiText;

namespace RaceSpotter.App.Pages;

/// <summary>Telas de configuração: Jogos, Spotter, Voz e idioma, Áudio e rádio.</summary>
internal static class SettingsPages
{
    public static Control Games(SettingsController settings)
    {
        var s = settings.Current;
        Control GameCard(GameId game, bool available, bool enabled, Func<AppSettings, bool, AppSettings> set)
        {
            var badge = new Border
            {
                Background = available ? Brush.Parse("#0F2A20") : Palette.SurfaceRaised,
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = Label(Get(available ? "games.available" : "games.soon"), 12.5, available ? Brush.Parse("#7FEBC0") : Palette.TextSecondary),
            };

            return Card(GameName(game), badge, ToggleRow(Get("games.enable"), null, enabled, v => settings.Update(x => set(x, v))));
        }

        var grid = new UniformGrid { Columns = 2, ColumnSpacing = 16, RowSpacing = 16 };
        foreach (var card in new[]
        {
            GameCard(GameId.LeMansUltimate, true, s.LeMansUltimateEnabled, (x, v) => x with { LeMansUltimateEnabled = v }),
            GameCard(GameId.Automobilista2, false, s.Automobilista2Enabled, (x, v) => x with { Automobilista2Enabled = v }),
            GameCard(GameId.AssettoCorsaCompetizione, false, s.AccEnabled, (x, v) => x with { AccEnabled = v }),
            GameCard(GameId.IRacing, false, s.IRacingEnabled, (x, v) => x with { IRacingEnabled = v }),
        })
        {
            grid.Children.Add(card);
        }

        var startup = Card(Get("games.startup"), ToggleRow(Get("games.startWithWindows"), Get("games.startWithWindowsHint"), s.StartWithWindows, v =>
        {
            StartupRegistration.Set(v);
            settings.Update(x => x with { StartWithWindows = v });
        }));

        return Page(Get("games.title"), Get("games.subtitle"), grid, startup);
    }

    /// <summary>Jogos com perfil próprio na página Spotter (RN-26), na ordem do seletor.</summary>
    private static readonly GameId[] ProfileGames = [GameId.LeMansUltimate, GameId.Automobilista2, GameId.AssettoCorsaCompetizione, GameId.IRacing];

    /// <summary>
    /// Página Spotter: edita o perfil do jogo escolhido no seletor (UI-04.perfil). O perfil do jogo conectado é aplicado
    /// sozinho (RN-26).
    /// </summary>
    public static Control Spotter(SettingsController settings, SpotterService service, GameId game, Action<GameId> select)
    {
        var s = settings.Current.ProfileFor(game);
        void Set(Func<SpotterProfile, SpotterProfile> change) =>
            settings.Update(x => x.WithProfile(game, change(x.ProfileFor(game))));

        var choices = ProfileChoice.For(ProfileGames, TelemetrySources.Supported, service.ActiveProfileGame);
        var names = choices.Select(c => c.Available ? GameName(c.Game) : Format("spotterPage.profileSoon", GameName(c.Game))).ToList();
        var games = new ComboBox { ItemsSource = names, MinWidth = 260, SelectedIndex = Math.Max(0, Array.IndexOf(ProfileGames, game)) };
        var current = choices[Math.Max(0, Array.IndexOf(ProfileGames, game))];
        games.SelectionChanged += (_, _) =>
        {
            var chosen = ProfileGames[Math.Max(0, games.SelectedIndex)];
            if (chosen != game)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => select(chosen));
            }
        };
        var profileRow = new StackPanel { Spacing = 6 };
        profileRow.Children.Add(Hint(Get("spotterPage.profile")));
        profileRow.Children.Add(games);
        profileRow.Children.Add(Hint(Get(current.Connected ? "spotterPage.profileActive" : current.Available ? "spotterPage.profileHint" : "spotterPage.profileUnavailable")));

        var timing = Card(
            Get("spotterPage.timing"),
            SliderRow(Get("spotterPage.stillThere"), 1, 8, 0.5, s.StillThereSeconds, Seconds, v => Set(x => x with { StillThereSeconds = v })),
            SliderRow(Get("spotterPage.clearDelay"), 0, 1000, 50, s.ClearDelayMs, Ms, v => Set(x => x with { ClearDelayMs = (int)v })),
            SliderRow(Get("spotterPage.ovalClearDelay"), 0, 1500, 50, s.OvalClearDelayMs, Ms, v => Set(x => x with { OvalClearDelayMs = (int)v })),
            SliderRow(Get("spotterPage.confirm"), 0, 300, 10, s.OverlapConfirmMs, Ms, v => Set(x => x with { OverlapConfirmMs = (int)v })),
            SliderRow(Get("spotterPage.minSpeed"), 0, 100, 2, s.MinSpeedKmh, Kmh, v => Set(x => x with { MinSpeedKmh = (int)v })));

        var behavior = Card(
            Get("spotterPage.behavior"),
            ToggleRow(Get("spotterPage.threeWide"), Get("spotterPage.threeWideHint"), s.ThreeWideCalls, v => Set(x => x with { ThreeWideCalls = v })),
            Divider(),
            ToggleRow(Get("spotterPage.oval"), Get("spotterPage.ovalHint"), s.OvalMode, v => Set(x => x with { OvalMode = v })),
            Divider(),
            ToggleRow(Get("spotterPage.insideLeft"), Get("spotterPage.insideLeftHint"), s.OvalInsideIsLeft, v => Set(x => x with { OvalInsideIsLeft = v })),
            Divider(),
            ToggleRow(Get("spotterPage.pitCars"), null, s.IgnoreCarsInPit, v => Set(x => x with { IgnoreCarsInPit = v })));

        var dimensions = Card(
            Get("spotterPage.dimensions"),
            Hint(Get("spotterPage.dimensionsHint")),
            SliderRow(Get("spotterPage.length"), 3.5, 6, 0.1, s.CarLength, Meters, v => Set(x => x with { CarLength = Math.Round(v, 1) })),
            SliderRow(Get("spotterPage.width"), 1.5, 2.3, 0.05, s.CarWidth, Meters, v => Set(x => x with { CarWidth = Math.Round(v, 2) })));

        var reset = SecondaryButton(Get("spotterPage.reset"), () =>
        {
            settings.Update(x => x.WithProfile(game, new SpotterProfile()));
            select(game);
        });
        reset.HorizontalAlignment = HorizontalAlignment.Right;

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var right = new StackPanel { Spacing = 20, Margin = new Thickness(20, 0, 0, 0) };
        right.Children.Add(behavior);
        right.Children.Add(dimensions);
        columns.Children.Add(timing);
        Grid.SetColumn(right, 1);
        columns.Children.Add(right);

        return Page(Get("nav.spotter"), Get("spotterPage.subtitle"), Card(null, profileRow), columns, reset);
    }

    public static Control Voice(SettingsController settings, SpotterService service, Action rebuild)
    {
        var languages = new ComboBox { ItemsSource = Available.Select(a => a.Name).ToList(), MinWidth = 260 };
        languages.SelectedIndex = Math.Max(0, Available.ToList().FindIndex(a => a.Code.Equals(settings.Current.UiLanguage, StringComparison.OrdinalIgnoreCase)));
        languages.SelectionChanged += (_, _) =>
        {
            var code = Available[Math.Max(0, languages.SelectedIndex)].Code;
            settings.Update(x => x with { UiLanguage = code });
            Language = code; // a janela remonta pelo evento de idioma
        };

        var languageRow = new StackPanel { Spacing = 6 };
        languageRow.Children.Add(Hint(Get("voice.uiLanguage")));
        languageRow.Children.Add(languages);

        var packs = new StackPanel { Spacing = 10 };
        if (service.Packs.Count == 0)
        {
            packs.Children.Add(Hint(Format("voice.noPacks", string.Join("  ·  ", SpotterService.PackFolders))));
        }

        var selectedId = settings.Current.VoicePackId ?? service.Status.VoicePackName;
        foreach (var pack in service.Packs)
        {
            var manifest = pack.Manifest;
            var selected = manifest.Id == settings.Current.VoicePackId || (settings.Current.VoicePackId is null && manifest.Name == selectedId);
            var details = $"{manifest.Locale} · {Get(manifest.Type == VoicePackType.Human ? "voice.human" : "voice.tts")} · {Get(manifest.RadioPrerendered ? "voice.radioRecorded" : "voice.radioLive")}";
            var info = new StackPanel { Spacing = 3 };
            info.Children.Add(Label(manifest.Name, 16));
            info.Children.Add(Hint(details));

            var button = new Button
            {
                Content = info,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(18, 14),
                Background = selected ? Palette.AmberSoft : Palette.Surface,
                BorderBrush = selected ? Palette.Amber : Palette.Border,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
            };
            button.Click += (_, _) =>
            {
                settings.Update(x => x with { VoicePackId = manifest.Id });
                rebuild();
            };
            packs.Children.Add(button);
        }

        var tryRow = new WrapPanel();
        foreach (var key in new[] { "spotter.car_left", "spotter.car_right", "spotter.three_wide_middle", "spotter.still_there", "spotter.clear_all_round" })
        {
            var text = Localization.PhraseCatalog.Spotter.Texts(key, Language).FirstOrDefault() ?? key;
            var button = SecondaryButton(text, () => service.Say(key));
            button.Margin = new Thickness(0, 0, 8, 8);
            tryRow.Children.Add(button);
        }

        return Page(
            Get("nav.voice"),
            Get("voice.subtitle"),
            Card(null, languageRow),
            Card(Get("voice.packs"), packs),
            Card(Get("voice.try"), tryRow));
    }

    public static Control Audio(SettingsController settings, SpotterService service, Action rebuild)
    {
        var s = settings.Current;
        var output = Card(
            Get("audio.output"),
            OutputDevice(settings, service, rebuild),
            SliderRow(Get("audio.volume"), 0, 1, 0.05, s.Volume, Percent, v => settings.Update(x => x with { Volume = v })),
            Hint(Get("audio.interruptHint")));

        var radio = Card(
            Get("audio.radio"),
            ToggleRow(Get("audio.radio"), Get("audio.radioHint"), s.RadioEnabled, v => settings.Update(x => x with { RadioEnabled = v })),
            SliderRow(Get("audio.intensity"), 0, 1, 0.05, s.RadioIntensity, Percent, v => settings.Update(x => x with { RadioIntensity = v })),
            SliderRow(Get("audio.compression"), 0, 1, 0.05, s.RadioCompression, Percent, v => settings.Update(x => x with { RadioCompression = v })),
            SliderRow(Get("audio.noise"), 0, 1, 0.05, s.RadioNoise, Percent, v => settings.Update(x => x with { RadioNoise = v })),
            Divider(),
            ToggleRow(Get("audio.beepOpen"), Get("audio.beepOpenHint"), s.StartBeep, v => settings.Update(x => x with { StartBeep = v })),
            ToggleRow(Get("audio.beepClose"), null, s.EndBeep, v => settings.Update(x => x with { EndBeep = v })));

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        columns.Children.Add(output);
        radio.Margin = new Thickness(20, 0, 0, 0);
        Grid.SetColumn(radio, 1);
        columns.Children.Add(radio);
        return Page(Get("nav.audio"), Get("audio.subtitle"), columns);
    }

    /// <summary>
    /// Escolha do dispositivo de saída (UI-06.dispositivo) e aviso de volta ao padrão (UI-06.dispositivoRemovido).
    /// Com um dispositivo só e nada escolhido, mostra o texto fixo do padrão do Windows.
    /// </summary>
    private static Control OutputDevice(SettingsController settings, SpotterService service, Action rebuild)
    {
        var choices = AudioDeviceChoices.For(service.AudioDevices(), settings.Current.AudioDeviceId);
        var panel = new StackPanel { Spacing = 6 };
        if (!choices.ShowSelector)
        {
            panel.Children.Add(Label(Get("audio.device"), 14.5, Palette.TextSecondary));
        }
        else
        {
            var names = choices.Items.Select(c => c.Kind switch
            {
                AudioChoiceKind.WindowsDefault => Get("audio.device"),
                AudioChoiceKind.Disconnected => Get("audio.deviceDisconnected"),
                _ => c.Name ?? c.Id ?? "",
            }).ToList();
            var combo = new ComboBox { ItemsSource = names, MinWidth = 260, SelectedIndex = choices.Selected };
            combo.SelectionChanged += (_, _) =>
            {
                var choice = choices.Items[Math.Max(0, combo.SelectedIndex)];
                settings.Update(x => x with { AudioDeviceId = choice.Id });

                // Remonta depois do evento, para não trocar o seletor enquanto ele ainda trata a seleção.
                Avalonia.Threading.Dispatcher.UIThread.Post(rebuild);
            };
            panel.Children.Add(Hint(Get("audio.deviceLabel")));
            panel.Children.Add(combo);
        }

        if (service.AudioDeviceMissing)
        {
            panel.Children.Add(Label(Get("audio.deviceMissing"), 13, Palette.Danger));
        }

        return panel;
    }

    internal static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);
}
