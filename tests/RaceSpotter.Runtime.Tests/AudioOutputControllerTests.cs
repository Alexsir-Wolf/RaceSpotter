using RaceSpotter.Audio;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Escolha do dispositivo de saída e volta ao padrão do Windows (RN-29, CA-30).</summary>
public sealed class AudioOutputControllerTests
{
    private static readonly AudioDevice Speakers = new("{speakers}", "Alto-falantes");
    private static readonly AudioDevice Headset = new("{headset}", "Headset");

    private readonly FakeDevices _devices = new(Speakers, Headset);
    private readonly List<FakeOutput> _outputs = [];
    private readonly List<string> _log = [];
    private readonly HashSet<string?> _failing = [];

    [Fact]
    public void CA_30_dispositivo_escolhido_abre_a_saida_nele()
    {
        using var controller = Create();

        controller.Open(Headset.Id);

        var output = Assert.Single(_outputs);
        Assert.Equal(Headset.Id, output.DeviceId);
        Assert.True(output.Started);
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
        Assert.Null(controller.Error);
        Assert.Equal(48000, controller.Info?.SampleRate);
    }

    [Fact]
    public void Sem_escolha_abre_o_padrao_do_windows()
    {
        using var controller = Create();

        controller.Open(null);

        Assert.Null(Assert.Single(_outputs).DeviceId);
        Assert.Null(controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void CA_30_dispositivo_escolhido_desconectado_volta_ao_padrao()
    {
        _devices.Remove(Headset);
        using var controller = Create();

        controller.Open(Headset.Id);

        Assert.Null(Assert.Single(_outputs).DeviceId);
        Assert.Null(controller.ActiveDeviceId);
        Assert.True(controller.DeviceMissing);
        Assert.Null(controller.Error);
        Assert.Equal(Headset.Id, controller.RequestedDeviceId);
    }

    [Fact]
    public void CA_30_dispositivo_que_falha_ao_abrir_volta_ao_padrao()
    {
        _failing.Add(Headset.Id);
        using var controller = Create();

        controller.Open(Headset.Id);

        Assert.Equal([Headset.Id, null], _outputs.Select(o => o.DeviceId));
        Assert.True(_outputs[0].Disposed);
        Assert.True(_outputs[1].Started);
        Assert.Null(controller.ActiveDeviceId);
        Assert.True(controller.DeviceMissing);
        Assert.Null(controller.Error);
    }

    [Fact]
    public void Dispositivo_conectado_que_falha_ao_abrir_nao_derruba_o_padrao_a_cada_checagem()
    {
        _failing.Add(Headset.Id);
        using var controller = Create();
        controller.Open(Headset.Id);

        Assert.False(controller.Check());
        Assert.False(controller.Check());

        Assert.Equal(2, _outputs.Count);
        Assert.False(_outputs[1].Disposed);
        Assert.True(controller.DeviceMissing);
    }

    [Fact]
    public void Dispositivo_que_falhou_e_tentado_de_novo_quando_sai_e_volta_da_lista()
    {
        _failing.Add(Headset.Id);
        using var controller = Create();
        controller.Open(Headset.Id);

        _devices.Remove(Headset);
        Assert.False(controller.Check());
        _failing.Clear();
        _devices.Add(Headset);

        Assert.True(controller.Check());
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void Dispositivo_que_falhou_e_tentado_de_novo_ao_escolher_outra_vez()
    {
        _failing.Add(Headset.Id);
        using var controller = Create();
        controller.Open(Headset.Id);
        _failing.Clear();

        controller.Open(Headset.Id);

        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void Dispositivo_que_volta_depois_de_abrir_com_sucesso_continua_sendo_seguido()
    {
        using var controller = Create();
        controller.Open(Headset.Id);
        _devices.Remove(Headset);
        _outputs[0].IsFaulted = true;
        Assert.True(controller.Check());

        _devices.Add(Headset);
        Assert.True(controller.Check());
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);

        // Some e volta de novo: segue o escolhido outra vez.
        _devices.Remove(Headset);
        _outputs[^1].IsFaulted = true;
        Assert.True(controller.Check());
        _devices.Add(Headset);
        Assert.True(controller.Check());
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
    }

    [Fact]
    public void CA_30_dispositivo_removido_durante_o_uso_volta_ao_padrao()
    {
        using var controller = Create();
        controller.Open(Headset.Id);

        _devices.Remove(Headset);
        _outputs[0].IsFaulted = true;

        Assert.True(controller.Check());
        Assert.True(_outputs[0].Disposed);
        Assert.Null(_outputs[1].DeviceId);
        Assert.True(_outputs[1].Started);
        Assert.True(controller.DeviceMissing);
        Assert.Null(controller.ActiveDeviceId);
    }

    [Fact]
    public void Dispositivo_escolhido_que_volta_e_usado_de_novo()
    {
        _devices.Remove(Headset);
        using var controller = Create();
        controller.Open(Headset.Id);
        Assert.False(controller.Check());

        _devices.Add(Headset);

        Assert.True(controller.Check());
        Assert.True(_outputs[0].Disposed);
        Assert.Equal(Headset.Id, _outputs[1].DeviceId);
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void Saida_saudavel_nao_e_reaberta()
    {
        using var controller = Create();
        controller.Open(Headset.Id);

        Assert.False(controller.Check());
        Assert.False(controller.Check());

        Assert.Single(_outputs);
        Assert.False(_outputs[0].Disposed);
    }

    [Fact]
    public void Saida_do_padrao_que_falha_e_reaberta_no_padrao()
    {
        using var controller = Create();
        controller.Open(null);

        _outputs[0].IsFaulted = true;

        Assert.True(controller.Check());
        Assert.Equal([null, null], _outputs.Select(o => o.DeviceId));
        Assert.True(_outputs[0].Disposed);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void Trocar_de_dispositivo_fecha_a_saida_anterior_antes_de_abrir_a_nova()
    {
        using var controller = Create();
        controller.Open(null);

        controller.Open(Headset.Id);

        Assert.Equal(["criou padrão", "iniciou padrão", "fechou padrão", "criou {headset}", "iniciou {headset}"], _log);
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
    }

    [Fact]
    public void Voltar_ao_padrao_apaga_o_aviso_de_dispositivo_ausente()
    {
        _devices.Remove(Headset);
        using var controller = Create();
        controller.Open(Headset.Id);

        controller.Open(null);

        Assert.False(controller.DeviceMissing);
        Assert.Null(controller.RequestedDeviceId);
    }

    [Fact]
    public void Sem_nenhum_dispositivo_registra_o_erro_e_tenta_de_novo_na_checagem()
    {
        _failing.Add(null);
        _failing.Add(Headset.Id);
        using var controller = Create();

        controller.Open(Headset.Id);

        Assert.Equal("sem saída", controller.Error);
        Assert.Null(controller.Info);
        Assert.All(_outputs, o => Assert.True(o.Disposed));

        _failing.Clear();
        Assert.True(controller.Check());
        Assert.Null(controller.Error);
        Assert.Equal(Headset.Id, controller.ActiveDeviceId);
        Assert.False(controller.DeviceMissing);
    }

    [Fact]
    public void Enumerador_com_falha_tenta_o_dispositivo_escolhido_direto()
    {
        _devices.Fail = true;
        using var controller = Create();

        controller.Open(Headset.Id);

        Assert.Equal(Headset.Id, Assert.Single(_outputs).DeviceId);
        Assert.False(controller.DeviceMissing);
        Assert.False(controller.Check());
    }

    [Fact]
    public void Enumerador_com_falha_nao_reabre_a_saida_no_padrao_a_cada_checagem()
    {
        _devices.Remove(Headset);
        using var controller = Create();
        controller.Open(Headset.Id);

        _devices.Fail = true;

        Assert.False(controller.Check());
        Assert.Single(_outputs);
    }

    [Fact]
    public void Descartar_fecha_a_saida()
    {
        var controller = Create();
        controller.Open(null);

        controller.Dispose();

        Assert.True(_outputs[0].Disposed);
        Assert.Null(controller.Info);
        Assert.False(controller.Check());
        Assert.Single(_outputs);
    }

    [Fact]
    public void Checagem_antes_de_abrir_nao_abre_a_saida()
    {
        using var controller = Create();

        Assert.False(controller.Check());

        Assert.Empty(_outputs);
    }

    [Fact]
    public void CA_30_dispositivo_escolhido_e_salvo_no_settings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rs-settings-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new AppSettings { AudioDeviceId = Headset.Id });

            Assert.Equal(Headset.Id, store.Load().AudioDeviceId);
            Assert.Contains("\"audioDeviceId\"", File.ReadAllText(path), StringComparison.Ordinal);
            Assert.Null(new AppSettings().AudioDeviceId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Lista_os_dispositivos_do_enumerador()
    {
        using var controller = Create();

        Assert.Equal([Speakers, Headset], controller.Devices());

        _devices.Fail = true;
        Assert.Empty(controller.Devices());
    }

    private AudioOutputController Create() => new(_devices, id =>
    {
        var output = new FakeOutput(id, _failing.Contains(id), _log);
        _outputs.Add(output);
        _log.Add($"criou {id ?? "padrão"}");
        return output;
    });

    private sealed class FakeDevices(params AudioDevice[] devices) : IAudioDeviceList
    {
        private readonly List<AudioDevice> _devices = [.. devices];

        public bool Fail { get; set; }

        public void Add(AudioDevice device) => _devices.Add(device);

        public void Remove(AudioDevice device) => _devices.Remove(device);

        public IReadOnlyList<AudioDevice> List() =>
            Fail ? throw new InvalidOperationException("enumerador indisponível") : [.. _devices];
    }

    private sealed class FakeOutput(string? deviceId, bool fails, List<string> log) : IAudioOutput
    {
        public string? DeviceId { get; } = deviceId;

        public bool Started { get; private set; }

        public bool Disposed { get; private set; }

        public bool IsFaulted { get; set; }

        public AudioOutputInfo Start()
        {
            if (fails)
            {
                throw new InvalidOperationException("Não foi possível abrir a saída de áudio.", new IOException("sem saída"));
            }

            Started = true;
            log.Add($"iniciou {DeviceId ?? "padrão"}");
            return new AudioOutputInfo(48000, 2, 480, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(3), TimeSpan.Zero);
        }

        public void Dispose()
        {
            if (!Disposed)
            {
                log.Add($"fechou {DeviceId ?? "padrão"}");
            }

            Disposed = true;
        }
    }
}
