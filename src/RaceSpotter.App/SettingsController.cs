using Avalonia.Threading;
using RaceSpotter.Runtime;

namespace RaceSpotter.App;

/// <summary>
/// Fonte única das configurações na UI: aplica cada mudança no serviço na hora e grava o arquivo
/// com atraso de 600 ms (evita escrever a cada passo de um controle deslizante).
/// </summary>
internal sealed class SettingsController
{
    private readonly SettingsStore _store;
    private readonly SpotterService _service;
    private readonly DispatcherTimer _saveTimer;

    public SettingsController(SettingsStore store, SpotterService service, AppSettings initial)
    {
        _store = store;
        _service = service;
        Current = initial;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => Flush();
    }

    public AppSettings Current { get; private set; }

    public event Action<AppSettings>? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var next = change(Current);
        if (next == Current)
        {
            return;
        }

        Current = next;
        _service.Apply(next);
        Changed?.Invoke(next);
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Grava agora (também chamado ao sair).</summary>
    public void Flush()
    {
        _saveTimer.Stop();
        try
        {
            _store.Save(Current);
        }
        catch (IOException ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Não foi possível salvar as configurações: {ex.Message}");
        }
    }
}
