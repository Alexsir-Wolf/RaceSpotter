using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace RaceSpotter.Telemetry;

/// <summary>
/// Descobre qual jogo suportado está aberto pelo nome do processo. Pensado para ser chamado
/// cerca de uma vez por segundo, fora do caminho crítico.
/// </summary>
/// <remarks>
/// Usa um único snapshot de processos por chamada (<c>CreateToolhelp32Snapshot</c>), sem criar objetos
/// <see cref="System.Diagnostics.Process"/>: chamar <c>Process.GetProcessesByName</c> por nome
/// enumerava o sistema inteiro várias vezes por segundo e pesava no consumo ocioso.
/// </remarks>
public sealed partial class GameDetector
{
    private static readonly (GameId Game, string[] Processes)[] DefaultCatalog =
    [
        (GameId.LeMansUltimate, ["Le Mans Ultimate"]),
        (GameId.Automobilista2, ["AMS2AVX", "AMS2"]),
        (GameId.AssettoCorsaCompetizione, ["AC2-Win64-Shipping"]),
        (GameId.IRacing, ["iRacingSim64DX11"]),
    ];

    private readonly (GameId Game, string[] Processes)[] _catalog;
    private readonly Func<ProcessVisitor, bool>? _snapshot;
    private readonly Func<string, bool>? _isRunning;

    [SupportedOSPlatform("windows")]
    public GameDetector()
    {
        _catalog = DefaultCatalog;
        _snapshot = VisitWindowsProcesses;
    }

    internal GameDetector((GameId Game, string[] Processes)[] catalog, Func<string, bool> isRunning)
    {
        _catalog = catalog;
        _isRunning = isRunning;
    }

    /// <summary>Primeiro jogo suportado em execução, na ordem do catálogo, ou <see cref="GameId.None"/>.</summary>
    public GameId Detect()
    {
        if (_isRunning is not null)
        {
            foreach (var (game, processes) in _catalog)
            {
                if (processes.Any(_isRunning))
                {
                    return game;
                }
            }

            return GameId.None;
        }

        var found = GameId.None;
        var bestRank = int.MaxValue;
        _snapshot!(name =>
        {
            for (var rank = 0; rank < _catalog.Length && rank < bestRank; rank++)
            {
                foreach (var process in _catalog[rank].Processes)
                {
                    if (name.Equals(process.AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        found = _catalog[rank].Game;
                        bestRank = rank;
                        return bestRank == 0; // o primeiro do catálogo encerra a busca
                    }
                }
            }

            return false;
        });

        return found;
    }

    /// <summary>Percorre os processos chamando <paramref name="visit"/> com o nome sem ".exe"; para se ele devolver <c>true</c>.</summary>
    [SupportedOSPlatform("windows")]
    private static unsafe bool VisitWindowsProcesses(ProcessVisitor visit)
    {
        var snapshot = CreateToolhelp32Snapshot(SnapProcess, 0);
        if (snapshot == -1)
        {
            return false;
        }

        try
        {
            var entry = default(ProcessEntry32);
            entry.Size = (uint)sizeof(ProcessEntry32);
            for (var ok = Process32FirstW(snapshot, ref entry); ok; ok = Process32NextW(snapshot, ref entry))
            {
                var exe = new ReadOnlySpan<char>(entry.ExeFile, 260);
                var length = exe.IndexOf('\0');
                exe = length >= 0 ? exe[..length] : exe;
                if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    exe = exe[..^4];
                }

                if (visit(exe))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    private delegate bool ProcessVisitor(ReadOnlySpan<char> name);

    private const uint SnapProcess = 0x2;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        public fixed char ExeFile[260];
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint CreateToolhelp32Snapshot(uint flags, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32FirstW(nint snapshot, ref ProcessEntry32 entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Process32NextW(nint snapshot, ref ProcessEntry32 entry);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
