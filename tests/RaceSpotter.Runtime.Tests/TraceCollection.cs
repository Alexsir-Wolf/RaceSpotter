namespace RaceSpotter.Runtime.Tests;

/// <summary>Testes que trocam os ouvintes globais do <c>Trace</c> rodam em série.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TraceCollection
{
    public const string Name = "Trace";
}
