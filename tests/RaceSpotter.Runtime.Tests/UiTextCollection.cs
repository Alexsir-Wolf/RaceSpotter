namespace RaceSpotter.Runtime.Tests;

/// <summary>Testes que leem ou trocam o idioma global da interface (<c>UiText.Language</c>) rodam em série.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiTextCollection
{
    public const string Name = "UiText";
}
