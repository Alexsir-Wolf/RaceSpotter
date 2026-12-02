using RaceSpotter.Audio;

namespace RaceSpotter.Runtime;

/// <summary>
/// Abre a saída de áudio no dispositivo escolhido (RN-29). Se ele não estiver conectado ou falhar, usa o padrão do
/// Windows e marca <see cref="DeviceMissing"/>; quando ele volta, a <see cref="Check"/> reabre a saída nele.
/// </summary>
/// <remarks>Fora do caminho crítico: chamado pela UI e por uma checagem periódica, nunca pela thread de telemetria.</remarks>
public sealed class AudioOutputController : IDisposable
{
    private readonly IAudioDeviceList _devices;
    private readonly Func<string?, IAudioOutput> _create;
    private readonly Lock _lock = new();
    private IAudioOutput? _output;
    private bool _opened;

    /// <param name="devices">Enumerador dos dispositivos de saída ativos.</param>
    /// <param name="create">Cria a saída num dispositivo (<c>null</c> = padrão do Windows).</param>
    public AudioOutputController(IAudioDeviceList devices, Func<string?, IAudioOutput> create)
    {
        _devices = devices ?? throw new ArgumentNullException(nameof(devices));
        _create = create ?? throw new ArgumentNullException(nameof(create));
    }

    /// <summary>Dispositivo escolhido pelo usuário (<c>null</c> = padrão do Windows).</summary>
    public string? RequestedDeviceId { get; private set; }

    /// <summary>Dispositivo em uso (<c>null</c> = padrão do Windows).</summary>
    public string? ActiveDeviceId { get; private set; }

    /// <summary>O dispositivo escolhido não está disponível e a saída está no padrão do Windows.</summary>
    public bool DeviceMissing { get; private set; }

    /// <summary>Formato da saída aberta, ou <c>null</c> sem saída.</summary>
    public AudioOutputInfo? Info { get; private set; }

    /// <summary>Por que nenhuma saída pôde ser aberta, ou <c>null</c>.</summary>
    public string? Error { get; private set; }

    /// <summary>Dispositivos de saída conectados; vazio se o enumerador falhar.</summary>
    public IReadOnlyList<AudioDevice> Devices()
    {
        try
        {
            return _devices.List();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Fecha a saída atual e abre no dispositivo escolhido, ou no padrão se ele não puder ser usado.</summary>
    public void Open(string? deviceId)
    {
        lock (_lock)
        {
            RequestedDeviceId = deviceId;
            _opened = true;
            Reopen();
        }
    }

    /// <summary>
    /// Reabre a saída se ela parou sozinha (dispositivo removido), se não há saída aberta ou se o dispositivo escolhido
    /// voltou a ficar disponível. Devolve se reabriu.
    /// </summary>
    public bool Check()
    {
        lock (_lock)
        {
            if (!_opened)
            {
                return false;
            }

            var faulted = _output is null || _output.IsFaulted;
            var returned = DeviceMissing && RequestedDeviceId is not null && Contains(RequestedDeviceId) == true;
            if (!faulted && !returned)
            {
                return false;
            }

            Reopen();
            return true;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _opened = false;
            Close();
        }
    }

    private void Reopen()
    {
        Close();
        DeviceMissing = false;
        Error = null;

        var target = RequestedDeviceId;

        // Enumerador indisponível (null): tenta o escolhido direto, e a falha ao abrir leva ao padrão.
        if (target is not null && Contains(target) == false)
        {
            DeviceMissing = true;
            target = null;
        }

        if (TryStart(target))
        {
            return;
        }

        if (target is not null)
        {
            DeviceMissing = true;
            TryStart(null);
        }
    }

    private bool TryStart(string? deviceId)
    {
        var output = _create(deviceId);
        try
        {
            Info = output.Start();
            _output = output;
            ActiveDeviceId = deviceId;
            Error = null;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            output.Dispose();
            Error = ex.InnerException?.Message ?? ex.Message;
            return false;
        }
    }

    private void Close()
    {
        _output?.Dispose();
        _output = null;
        Info = null;
        ActiveDeviceId = null;
    }

    /// <summary>Se o dispositivo está conectado, ou <c>null</c> se o enumerador falhou.</summary>
    private bool? Contains(string deviceId)
    {
        IReadOnlyList<AudioDevice> devices;
        try
        {
            devices = _devices.List();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var device in devices)
        {
            if (device.Id == deviceId)
            {
                return true;
            }
        }

        return false;
    }
}
