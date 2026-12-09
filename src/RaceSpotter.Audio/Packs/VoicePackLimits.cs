namespace RaceSpotter.Audio.Packs;

/// <summary>
/// Limites de segurança do carregamento de pacotes (RN-69, ADR-010). Valem para todos os pacotes, oficiais e de
/// terceiros: um pacote fora deles é recusado antes de decodificar qualquer clipe.
/// </summary>
public static class VoicePackLimits
{
    /// <summary>Tamanho máximo do arquivo <c>.rspack</c>.</summary>
    public const long MaxPackBytes = 200L * 1024 * 1024;

    /// <summary>Tamanho máximo de cada arquivo do pacote, já descompactado.</summary>
    public const int MaxEntryBytes = 10 * 1024 * 1024;

    /// <summary>Duração máxima de um clipe decodificado. Os oficiais têm menos de 2 s.</summary>
    public const int MaxClipSeconds = 15;

    /// <summary>
    /// Recusa um caminho do manifesto que não seja relativo à raiz do pacote: absoluto, com unidade (<c>C:</c>),
    /// com fluxo alternativo (<c>a.rsop:x</c>) ou com algum segmento <c>..</c>.
    /// </summary>
    public static void CheckRelativePath(string name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || Path.IsPathRooted(name)
            || name.Contains(':', StringComparison.Ordinal)
            || name.Split('/', '\\').Any(segment => segment == ".."))
        {
            throw new InvalidDataException($"Caminho inválido no pacote: {name}");
        }
    }
}
