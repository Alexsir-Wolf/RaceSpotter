using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;
using static RaceSpotter.Core.Spotter.SpotterCall;

namespace RaceSpotter.Core.Tests.Spotter;

public class SpotterEngineTests
{
    // Rival 3 m/s mais rápido, saindo de 15 m atrás. Com carro de 4,5 m:
    // entra em sobreposição em t = 3,5 s e sai (4,5 + 0,5 de folga) em t ≈ 6,67 s.
    private static Func<double, Relative?> Overtaking(float lateral, float startBehind = 15f, float closing = 3f) =>
        t => new Relative(lateral, (float)(-startBehind + (closing * t)));

    private static SpotterCall[] Calls(List<(double Time, SpotterCall Call)> result) => [.. result.Select(r => r.Call)];

    [Fact]
    public void Ultrapassagem_pela_esquerda_anuncia_carro_ainda_ai_e_livre()
    {
        var result = new Scenario().Run(Overtaking(lateral: -3f));

        Assert.Equal([CarLeft, StillThere, ClearLeft], Calls(result));
        Assert.InRange(result[0].Time, 3.48, 3.53);
        Assert.InRange(result[1].Time, 6.48, 6.55);
        Assert.InRange(result[2].Time, 6.80, 6.86); // saída em 6,67 s + 150 ms de espera
    }

    [Fact]
    public void Jogador_ultrapassando_carro_a_direita()
    {
        var result = new Scenario().Run(t => new Relative(3f, (float)(15 - (3 * t))));

        Assert.Equal([CarRight, StillThere, ClearRight], Calls(result));
    }

    [Fact]
    public void Funciona_com_qualquer_rumo_do_jogador()
    {
        foreach (var yaw in new[] { 0.7f, 1.2f, MathF.PI, -2.4f })
        {
            var result = new Scenario { PlayerYaw = yaw }.Run(Overtaking(lateral: -3f));
            Assert.Equal([CarLeft, StillThere, ClearLeft], Calls(result));
        }
    }

    [Fact]
    public void Tres_lado_a_lado_com_jogador_no_meio()
    {
        var result = new Scenario().Run(Overtaking(-3f), Overtaking(3f));

        Assert.Equal([ThreeWideMiddle, StillThere, ClearAllRound], Calls(result));
    }

    [Fact]
    public void Dois_carros_a_esquerda_em_faixas_diferentes()
    {
        var result = new Scenario().Run(Overtaking(-2.5f), Overtaking(-5.5f));

        Assert.Equal([ThreeWideYouOnRight, StillThere, ClearLeft], Calls(result));
    }

    [Fact]
    public void Fila_indiana_do_mesmo_lado_conta_como_um_carro()
    {
        // Mesma faixa (0,3 m de diferença lateral), um 4 m atrás do outro.
        var result = new Scenario().Run(Overtaking(-3f), Overtaking(-3.3f, startBehind: 19f));

        Assert.Equal([CarLeft, StillThere, ClearLeft], Calls(result));
        Assert.InRange(result[^1].Time, 8.1, 8.2); // livre só quando o segundo sai (t = 8 s + 150 ms)
    }

    [Fact]
    public void De_um_carro_para_tres_lado_a_lado_e_volta()
    {
        // Esquerda entra em 3,5 s; direita em 4,5 s. Esquerda sai em 6,67 s; direita em 7,67 s.
        var result = new Scenario().Run(Overtaking(-3f), Overtaking(3f, startBehind: 18f));

        Assert.Equal([CarLeft, ThreeWideMiddle, ClearLeft, ClearRight], Calls(result));
    }

    [Fact]
    public void Segundo_carro_do_mesmo_lado_exige_confirmacao_de_tres_lado_a_lado()
    {
        // Faixa interna entra em 3,5 s; faixa externa em 4,0 s e precisa durar 500 ms.
        var result = new Scenario().Run(Overtaking(-2.5f), Overtaking(-5.5f, startBehind: 16.5f));

        Assert.Equal(CarLeft, result[0].Call);
        Assert.Equal(ThreeWideYouOnRight, result[1].Call);
        Assert.InRange(result[1].Time, 4.48, 4.55);
    }

    [Fact]
    public void Ordem_dos_carros_na_lista_nao_gera_avisos_falsos()
    {
        // CA-02: mesmos carros, ordem embaralhada a cada frame, mais dois rivais longe.
        Func<double, Relative?> far1 = t => new Relative(-2f, 60f);
        Func<double, Relative?> far2 = t => new Relative(4f, -80f);

        var baseline = new Scenario().Run(Overtaking(-3f), far1, far2);
        var shuffled = new Scenario { ShuffleOrder = true }.Run(Overtaking(-3f), far1, far2);

        Assert.Equal([CarLeft, StillThere, ClearLeft], Calls(shuffled));
        Assert.Equal(baseline, shuffled);
    }

    [Fact]
    public void Carro_passando_rapido_demais_nao_e_anunciado()
    {
        var result = new Scenario().Run(Overtaking(-3f, startBehind: 30f, closing: 20f));

        Assert.Empty(result);
    }

    [Fact]
    public void Rival_atravessado_nao_e_anunciado()
    {
        var result = new Scenario().Run(t => new Relative(-3f, (float)(-15 + (3 * t)), YawOffset: MathF.PI / 2));

        Assert.Empty(result);
    }

    [Fact]
    public void Rival_no_pit_lane_e_ignorado()
    {
        var result = new Scenario().Run(t => new Relative(-3f, (float)(-15 + (3 * t)), InPit: true));

        Assert.Empty(result);
    }

    [Theory]
    [InlineData(FrameStatus.PlayerInPit)]
    [InlineData(FrameStatus.Replay)]
    [InlineData(FrameStatus.SpectatingOtherCar)]
    [InlineData(FrameStatus.Formation)]
    public void Silencia_quando_a_sessao_nao_permite(FrameStatus status)
    {
        var result = new Scenario { Status = status }.Run(Overtaking(-3f));

        Assert.Empty(result);
    }

    [Fact]
    public void Silencia_abaixo_da_velocidade_minima()
    {
        var result = new Scenario { PlayerSpeed = 5f }.Run(Overtaking(-3f));

        Assert.Empty(result);
    }

    [Fact]
    public void Toque_rapido_e_filtrado_pela_confirmacao_de_sobreposicao()
    {
        // O rival encosta na zona de sobreposição em t = 2 s e recua: fica "ao lado" por ~67 ms
        // (entra a −4,4 m e só sai além de 5 m por causa da folga de 0,5 m).
        Func<double, Relative?> touch = t =>
            new Relative(-3f, (float)(-5.2 + (0.8 * Math.Max(0, 1 - (Math.Abs(t - 2) / 0.1)))));

        var withConfirm = new Scenario { Options = SpotterOptions.Default with { OverlapConfirm = TimeSpan.FromMilliseconds(100) } }.Run(touch);
        var withoutConfirm = new Scenario().Run(touch);

        Assert.Empty(withConfirm);
        Assert.Equal([CarLeft, ClearLeft], Calls(withoutConfirm));
    }

    [Fact]
    public void Livre_so_e_falado_para_lado_anunciado()
    {
        // Sem nenhuma sobreposição real nunca deve haver "livre".
        var result = new Scenario().Run(t => new Relative(-3f, 10f), t => new Relative(5f, -12f));

        Assert.Empty(result);
    }

    [Fact]
    public void Indicacao_nativa_do_jogo_passa_pela_mesma_maquina_de_estados()
    {
        var scenario = new Scenario
        {
            Duration = 6,
            Hint = t => t switch
            {
                < 1 => SideHint.Clear,
                < 2 => SideHint.CarLeft,
                < 3 => SideHint.TwoCarsLeft,
                < 4 => SideHint.CarLeftRight,
                _ => SideHint.Clear,
            },
        };

        var result = scenario.Run();

        Assert.Equal([CarLeft, ThreeWideYouOnRight, ThreeWideMiddle, ClearAllRound], Calls(result));
    }

    [Fact]
    public void Troca_de_opcoes_em_tempo_real_vale_no_proximo_frame()
    {
        var engine = new SpotterEngine();
        var faster = SpotterOptions.Default with { StillThereInterval = TimeSpan.FromSeconds(1) };

        engine.Options = faster;

        Assert.Same(faster, engine.Options);
        Assert.Throws<ArgumentNullException>(() => engine.Options = null!);
    }

    [Fact]
    public void Update_nao_aloca_memoria()
    {
        // RNF-05: zero alocação no caminho crítico, com 64 carros.
        var engine = new SpotterEngine();
        var frame = new TelemetryFrame();
        frame.PlayerIndex = 0;
        frame.CarCount = 64;

        void Fill(int n)
        {
            frame.TimeMicros = n * 16_667L;
            for (var i = 0; i < 64; i++)
            {
                var lane = i % 4;
                frame.Cars[i] = new CarSample
                {
                    Id = i,
                    X = i == 0 ? 0 : (lane - 1.5f) * 3f,
                    Z = (n * 0.67f) + (i == 0 ? 0 : ((i / 4) - 8) * 2.5f),
                    Yaw = 0,
                    HasYaw = true,
                    Speed = 40,
                    Valid = true,
                };
            }
        }

        for (var n = 0; n < 200; n++)
        {
            Fill(n);
            engine.Update(frame);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var n = 200; n < 1200; n++)
        {
            frame.TimeMicros = n * 16_667L;
            engine.Update(frame);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }
}
