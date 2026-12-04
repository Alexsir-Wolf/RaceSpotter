<#
.SYNOPSIS
  Modelo de assinatura do vpk (--signTemplate) para a assinatura em duas passadas com a SignPath.

.DESCRIPTION
  O vpk chama este script com os arquivos que ele assinaria. A SignPath só assina artefatos enviados
  pelo GitHub Actions e cada pedido exige aprovação manual, então o vpk não consegue assinar sozinho.

  -Mode collect (1ª passada): copia cada arquivo para <Store>/<sha256>/<nome>. É o que vai para a SignPath.
  -Mode apply   (2ª passada): troca cada arquivo pela cópia assinada de <Store>/<sha256 do original>/<nome>.
                              Falha se não houver cópia: o vpk gerou um binário diferente da 1ª passada.

  O Setup.exe é ignorado nos dois modos: ele embute o pacote e só existe depois do vpk pack, então é
  assinado num segundo pedido à SignPath.

  -DryRun (só no apply) aceita cópias sem assinatura. A CI usa para provar que as duas passadas geram
  os mesmos binários, sem a SignPath.

.EXAMPLE
  vpk pack ... --signTemplate "pwsh -NoProfile -File D:\...\vpk-sign.ps1 -Mode collect -Store D:\...\to-sign {{file...}}"
#>
# Sem parâmetros posicionais: todo argumento sem nome é arquivo do vpk.
[CmdletBinding(PositionalBinding = $false)]
param(
  [ValidateSet('collect', 'apply')]
  [string] $Mode,
  [string] $Store,
  [switch] $DryRun,
  [switch] $SelfTest,
  [Parameter(ValueFromRemainingArguments)]
  [string[]] $Files
)

$ErrorActionPreference = 'Stop'

function Test-SetupFile([string] $Path) {
  return [IO.Path]::GetFileName($Path) -like '*-Setup.exe'
}

function Get-StorePath([string] $StoreDir, [string] $File) {
  $hash = (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant()
  return Join-Path (Join-Path $StoreDir $hash) ([IO.Path]::GetFileName($File))
}

function Invoke-Collect([string] $StoreDir, [string[]] $Paths) {
  foreach ($f in $Paths) {
    if (Test-SetupFile $f) { Write-Host "Setup.exe fica para o 2º pedido: $f"; continue }
    $dest = Get-StorePath $StoreDir $f
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    Copy-Item -LiteralPath $f -Destination $dest -Force
    Write-Host "Para assinar: $f -> $dest"
  }
}

function Invoke-Apply([string] $StoreDir, [string[]] $Paths, [bool] $AllowUnsigned) {
  foreach ($f in $Paths) {
    if (Test-SetupFile $f) { Write-Host "Setup.exe fica para o 2º pedido: $f"; continue }
    $src = Get-StorePath $StoreDir $f
    if (-not (Test-Path -LiteralPath $src)) {
      throw "Sem cópia assinada para $f (esperada em $src): a 2ª passada do vpk gerou um binário diferente da 1ª."
    }
    if (-not $AllowUnsigned) {
      $status = (Get-AuthenticodeSignature -LiteralPath $src).Status
      if ($status -ne 'Valid') { throw "A cópia de $f em $src não tem assinatura válida ($status)." }
    }
    Copy-Item -LiteralPath $src -Destination $f -Force
    Write-Host "Assinado: $f"
  }
}

if ($SelfTest) {
  $root = Join-Path ([IO.Path]::GetTempPath()) ("vpk-sign-" + [guid]::NewGuid())
  $fails = 0
  function Assert([bool] $ok, [string] $name) {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name"; $script:fails++ }
  }
  # Roda o script como o vpk roda (pwsh -File ... arquivos); devolve $true se ele falhou.
  function Test-ScriptFails([string[]] $ScriptArgs) {
    $exe = (Get-Process -Id $PID).Path
    # O erro do filho sai no stderr; no PowerShell 5.1, com Stop, isso viraria exceção aqui.
    $ErrorActionPreference = 'Continue'
    $script:childOutput = (& $exe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath @ScriptArgs 2>&1 | Out-String)
    return $LASTEXITCODE -ne 0
  }
  try {
    $work = New-Item -ItemType Directory -Path (Join-Path $root 'work')
    $store = Join-Path $root 'store'
    $app = Join-Path $work 'RaceSpotter.exe'; Set-Content -LiteralPath $app -Value 'app' -NoNewline
    $upd = Join-Path $work 'Squirrel.exe'; Set-Content -LiteralPath $upd -Value 'update' -NoNewline
    $setup = Join-Path $work 'RaceSpotter-win-Setup.exe'; Set-Content -LiteralPath $setup -Value 'setup' -NoNewline

    Invoke-Collect $store @($app, $upd, $setup)
    $appCopy = Get-StorePath $store $app
    Assert (Test-Path -LiteralPath $appCopy) 'collect copia para <sha256>/<nome>'
    Assert ((Get-Content -LiteralPath $appCopy -Raw) -eq 'app') 'collect copia os bytes do original'
    Assert ((Get-Content -LiteralPath (Get-StorePath $store $upd) -Raw) -eq 'update') 'collect copia cada arquivo com o próprio conteúdo'
    Assert ((Get-ChildItem -LiteralPath $store -Directory).Count -eq 2) 'collect ignora o Setup.exe'

    # Simula a assinatura: a cópia muda de conteúdo, mas continua na pasta do hash original.
    Set-Content -LiteralPath $appCopy -Value 'app+assinatura' -NoNewline
    Invoke-Apply $store @($app, $upd, $setup) $true
    Assert ((Get-Content -LiteralPath $app -Raw) -eq 'app+assinatura') 'apply troca pelo arquivo da pasta do hash'
    Assert ((Get-Content -LiteralPath $upd -Raw) -eq 'update') 'apply usa a cópia do próprio hash'
    Assert ((Get-Content -LiteralPath $setup -Raw) -eq 'setup') 'apply ignora o Setup.exe'

    # Mesmo nome, outro conteúdo: a 2ª passada gerou um binário diferente e precisa falhar.
    Set-Content -LiteralPath $app -Value 'app-mudou' -NoNewline
    $threw = $false
    try { Invoke-Apply $store @($app) $true } catch { $threw = $true }
    Assert $threw 'apply falha com o mesmo nome e outro conteúdo'

    $other = Join-Path $work 'Outro.exe'; Set-Content -LiteralPath $other -Value 'novo' -NoNewline
    $threw = $false
    try { Invoke-Apply $store @($other) $true } catch { $threw = $true }
    Assert $threw 'apply falha sem cópia para o hash'

    Set-Content -LiteralPath $upd -Value 'update' -NoNewline
    $threw = $false
    try { Invoke-Apply $store @($upd) $false } catch { $threw = $true }
    Assert $threw 'apply sem -DryRun falha com cópia sem assinatura'

    # Ponto de entrada, como na release e na CI.
    $entry = New-Item -ItemType Directory -Path (Join-Path $root 'entry')
    $entryStore = Join-Path $root 'entry-store'
    $bin = Join-Path $entry 'Update.exe'; Set-Content -LiteralPath $bin -Value 'bin' -NoNewline
    Assert (-not (Test-ScriptFails @('-Mode', 'collect', '-Store', $entryStore, $bin))) 'script: collect termina sem erro'
    Assert (Test-Path -LiteralPath (Get-StorePath $entryStore $bin)) 'script: collect grava a cópia'
    Set-Content -LiteralPath (Get-StorePath $entryStore $bin) -Value 'bin+copia' -NoNewline
    Assert (Test-ScriptFails @('-Mode', 'apply', '-Store', $entryStore, $bin)) 'script: apply sem -DryRun falha com cópia sem assinatura'
    Assert ((Get-Content -LiteralPath $bin -Raw) -eq 'bin') 'script: apply que falhou não troca o arquivo'
    Assert (-not (Test-ScriptFails @('-Mode', 'apply', '-Store', $entryStore, '-DryRun', $bin))) 'script: apply com -DryRun aceita a cópia'
    Assert ((Get-Content -LiteralPath $bin -Raw) -eq 'bin+copia') 'script: apply com -DryRun troca o arquivo'
    Assert (Test-ScriptFails @('-Mode', 'collect', '-Store', $entryStore, '-DryRun', $bin)) 'script: -DryRun com collect falha'
    # Sem arquivos, a prova das duas passadas passaria em vão.
    Assert ((Test-ScriptFails @('-Mode', 'collect', '-Store', $entryStore)) -and $childOutput -match 'nenhum arquivo') 'script: collect sem arquivos falha'
    Assert ((Test-ScriptFails @('-Mode', 'apply', '-Store', $entryStore, '-DryRun')) -and $childOutput -match 'nenhum arquivo') 'script: apply sem arquivos falha'
    # O arquivo não pode virar o -Store: o erro precisa apontar o parâmetro que falta.
    Assert ((Test-ScriptFails @('-Mode', 'collect', $bin)) -and $childOutput -match 'Informe -Mode') 'script: sem -Store falha pedindo o -Store'
    Assert ((Test-ScriptFails @('-Store', $entryStore, $bin)) -and $childOutput -match 'Informe -Mode') 'script: sem -Mode falha pedindo o -Mode'
  } finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
  }
  if ($fails -gt 0) { throw "$fails caso(s) do self-test falharam." }
  Write-Host 'Self-test do vpk-sign.ps1 passou.'
  return
}

if (-not $Mode -or -not $Store) { throw 'Informe -Mode collect|apply e -Store <pasta>.' }
if ($DryRun -and $Mode -ne 'apply') { throw '-DryRun só vale com -Mode apply.' }
# Sem argumentos, $Files é $null e @($null) teria um item.
$Files = @($Files | Where-Object { $_ })
if ($Files.Count -eq 0) { throw 'O vpk não passou nenhum arquivo.' }

if ($Mode -eq 'collect') { Invoke-Collect $Store $Files } else { Invoke-Apply $Store $Files $DryRun.IsPresent }
