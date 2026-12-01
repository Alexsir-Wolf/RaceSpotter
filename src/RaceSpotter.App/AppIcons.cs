using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Microsoft.Win32;

namespace RaceSpotter.App;

/// <summary>
/// Ícones do logo (assets/icons). O do tray segue o tema da barra de tarefas do Windows:
/// R claro na barra escura, R grafite na barra clara.
/// </summary>
internal static class AppIcons
{
    private const string Base = "avares://RaceSpotter/Assets/";
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Ícone do app (janela e barra de tarefas).</summary>
    public static WindowIcon App() => new(AssetLoader.Open(new Uri(Base + "racespotter.ico")));

    /// <summary>Ícone do tray para o tema atual da barra de tarefas.</summary>
    public static WindowIcon Tray(bool lightTaskbar) =>
        new(AssetLoader.Open(new Uri(Base + (lightTaskbar ? "tray-claro.ico" : "tray-escuro.ico"))));

    /// <summary>Símbolo para fundo escuro (menu lateral).</summary>
    public static Bitmap SymbolForDarkBackground() => new(AssetLoader.Open(new Uri(Base + "simbolo-escuro.png")));

    /// <summary>A barra de tarefas está no tema claro? (SystemUsesLightTheme = 1). Sem a chave, assume escuro.</summary>
    public static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is int value && value == 1;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
