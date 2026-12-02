using System.Runtime.Versioning;
using RaceSpotter.Telemetry.Games.Lmu;
using RaceSpotter.Telemetry.Tests.Lmu;

namespace RaceSpotter.Telemetry.Tests;

/// <summary>Guarda de zero alocação por adaptador de telemetria (RN-34, ADR-002).</summary>
[SupportedOSPlatform("windows")]
public sealed class AllocationGuardTests
{
    /// <summary>
    /// Adaptadores com teste de 0 B no <c>Read</c> e no <c>Map</c> e com benchmark de leitura em
    /// <c>tests/RaceSpotter.Benchmarks</c>. Adaptador novo entra aqui junto com os testes e o benchmark dele.
    /// </summary>
    private static readonly Dictionary<Type, (string Read, string Map, string Benchmark)> Covered = new()
    {
        [typeof(LmuTelemetrySource)] = (
            $"{nameof(LmuReadAllocationTests)}.{nameof(LmuReadAllocationTests.Read_nao_aloca_memoria)}",
            $"{nameof(LmuMapperTests)}.{nameof(LmuMapperTests.Map_nao_aloca_memoria)}",
            "LmuMapperBenchmarks"),
    };

    [Fact]
    public void CA_31_todo_adaptador_tem_guarda_de_zero_alocacao()
    {
        var adapters = typeof(ITelemetrySource).Assembly.GetTypes()
            .Where(type => typeof(ITelemetrySource).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false })
            .ToList();

        Assert.NotEmpty(adapters);
        Assert.All(adapters, adapter => Assert.True(
            Covered.ContainsKey(adapter),
            $"{adapter.Name} não tem teste de alocação do Read e do Map nem benchmark (RN-34)."));
    }

    [Fact]
    public void CA_31_todo_jogo_suportado_tem_guarda_de_zero_alocacao()
    {
        Assert.All(TelemetrySources.Supported, game =>
        {
            using var source = TelemetrySources.Create(game);
            Assert.NotNull(source);
            Assert.Contains(source.GetType(), Covered.Keys);
        });
    }
}
