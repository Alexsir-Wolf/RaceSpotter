using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Telemetry.Games.Lmu;

/// <summary>
/// Converte a memória do LMU para <see cref="TelemetryFrame"/>. Sem alocação: usa tabelas pré-alocadas por id.
/// </summary>
/// <remarks>
/// O mundo do jogo é de mão esquerda com +Y para cima, igual à convenção do RaceSpotter no plano X/Z.
/// No referencial do carro, +Z aponta para trás; a frente no mundo é a terceira coluna da matriz de
/// orientação com sinal trocado.
/// </remarks>
internal sealed class LmuMapper
{
    private const int MaxTrackedId = 1023;
    private const byte FormationPhase = 3;
    private const sbyte ControlReplay = 3;

    private readonly int[] _scoringGeneration = new int[MaxTrackedId + 1];
    private readonly short[] _scoringIndex = new short[MaxTrackedId + 1];
    private int _generation;

    /// <summary>Preenche <paramref name="frame"/> a partir de <paramref name="memory"/>. Devolve <c>false</c> se os dados forem implausíveis.</summary>
    public unsafe bool Map(LmuSharedMemory* memory, TelemetryFrame frame, long timeMicros)
    {
        ref var telemetry = ref memory->Telemetry;
        ref var scoring = ref memory->Scoring;

        var active = Math.Min((int)telemetry.ActiveVehicles, Math.Min(LmuSharedMemory.MaxVehicles, frame.Cars.Length));
        var scored = Math.Clamp(scoring.ScoringInfo.NumVehicles, 0, LmuSharedMemory.MaxVehicles);

        // Índice do scoring por id, sem limpar a tabela: a geração invalida as entradas antigas.
        _generation++;
        for (var j = 0; j < scored; j++)
        {
            var id = scoring.Vehicles[j].Id;
            if ((uint)id <= MaxTrackedId)
            {
                _scoringGeneration[id] = _generation;
                _scoringIndex[id] = (short)j;
            }
        }

        frame.TimeMicros = timeMicros;
        frame.SideHint = SideHint.Unavailable;
        frame.PlayerCarLength = 0;
        frame.PlayerCarWidth = 0;
        frame.CarCount = active;
        frame.PlayerIndex = telemetry.PlayerHasVehicle != 0 && telemetry.PlayerVehicleIdx < active
            ? telemetry.PlayerVehicleIdx
            : -1;

        for (var i = 0; i < active; i++)
        {
            ref var info = ref telemetry.TelemInfo[i];
            var x = info.Pos.X;
            var z = info.Pos.Z;
            if (!double.IsFinite(x) || !double.IsFinite(z))
            {
                frame.Cars[i] = default;
                continue;
            }

            var forwardX = -info.Ori[0].Z;
            var forwardZ = -info.Ori[2].Z;
            var vel = info.LocalVel;

            frame.Cars[i] = new CarSample
            {
                Id = info.Id,
                X = (float)x,
                Z = (float)z,
                Yaw = MathF.Atan2((float)forwardX, (float)forwardZ),
                HasYaw = (forwardX * forwardX) + (forwardZ * forwardZ) > 1e-6,
                Speed = (float)Math.Sqrt((vel.X * vel.X) + (vel.Y * vel.Y) + (vel.Z * vel.Z)),
                InPit = ScoringIndexOf(info.Id) is var s and >= 0 && scoring.Vehicles[s].InPits != 0,
                Valid = true,
            };
        }

        frame.Status = ComputeStatus(ref scoring, frame);
        return true;
    }

    private FrameStatus ComputeStatus(ref LmuScoringData scoring, TelemetryFrame frame)
    {
        var status = FrameStatus.None;
        if (scoring.ScoringInfo.InRealtime == 0 || frame.PlayerIndex < 0)
        {
            status |= FrameStatus.NotInSession;
        }

        if (scoring.ScoringInfo.GamePhase == FormationPhase)
        {
            status |= FrameStatus.Formation;
        }

        if (frame.PlayerIndex >= 0)
        {
            ref readonly var player = ref frame.Cars[frame.PlayerIndex];
            if (player.InPit)
            {
                status |= FrameStatus.PlayerInPit;
            }

            var s = ScoringIndexOf(player.Id);
            if (s >= 0 && scoring.Vehicles[s].Control == ControlReplay)
            {
                status |= FrameStatus.Replay;
            }
        }

        return status;
    }

    /// <summary>Posição do carro no array de scoring deste frame, ou −1.</summary>
    private int ScoringIndexOf(int id) =>
        (uint)id <= MaxTrackedId && _scoringGeneration[id] == _generation ? _scoringIndex[id] : -1;
}
