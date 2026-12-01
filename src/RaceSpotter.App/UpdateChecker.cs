using System.Diagnostics;
using Velopack;
using Velopack.Sources;

namespace RaceSpotter.App;

/// <summary>
/// Atualização automática com Velopack (RNF-09). Só roda no app instalado; em desenvolvimento não faz nada.
/// </summary>
/// <remarks>
/// <para>A origem pode ser definida pela variável de ambiente <c>RACESPOTTER_UPDATE_URL</c>, que aponta para uma pasta web
/// com os arquivos do <c>vpk pack</c>. Sem ela, usa as releases do GitHub do projeto.</para>
/// <para>Releases de repositório privado exigem token e não funcionam para usuários: ver T065.</para>
/// </remarks>
internal sealed class UpdateChecker
{
    public const string EnvironmentVariable = "RACESPOTTER_UPDATE_URL";
    private const string GithubRepository = "https://github.com/Alexsir-Wolf/RaceSpotter";

    private UpdateManager? _manager;
    private UpdateInfo? _ready;

    /// <summary>Versão baixada e pronta para aplicar, ou <c>null</c>.</summary>
    public string? ReadyVersion => _ready?.TargetFullRelease.Version.ToString();

    /// <summary>Disparado (fora da thread de UI) quando uma atualização termina de baixar.</summary>
    public event Action? UpdateReady;

    /// <summary>Verifica e baixa em segundo plano. Falhas de rede são ignoradas: o app continua normalmente.</summary>
    public void CheckInBackground() => _ = Task.Run(async () =>
    {
        try
        {
            var url = Environment.GetEnvironmentVariable(EnvironmentVariable);
            IUpdateSource source = string.IsNullOrWhiteSpace(url)
                ? new GithubSource(GithubRepository, null, false, null)
                : new SimpleWebSource(url, null, 30);

            var manager = new UpdateManager(source, null, null);
            if (!manager.IsInstalled)
            {
                return;
            }

            var update = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update is null)
            {
                return;
            }

            await manager.DownloadUpdatesAsync(update, null, CancellationToken.None).ConfigureAwait(false);
            _manager = manager;
            _ready = update;
            UpdateReady?.Invoke();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            Trace.TraceWarning($"Verificação de atualização falhou: {ex.Message}");
        }
    });

    /// <summary>Aplica a atualização baixada e reinicia o app.</summary>
    public void ApplyAndRestart()
    {
        if (_manager is not null && _ready is not null)
        {
            _manager.ApplyUpdatesAndRestart(_ready.TargetFullRelease, []);
        }
    }
}
