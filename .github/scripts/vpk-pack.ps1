<#
.SYNOPSIS
  Roda o vpk pack do RaceSpotter com os mesmos argumentos na CI e na release.

.DESCRIPTION
  A assinatura em duas passadas (vpk-sign.ps1) depende de as duas execuções do vpk gerarem os mesmos
  binários. Por isso os argumentos do pack ficam só aqui: muda num lugar, muda nas duas passadas.

  -SignMode none    empacota sem assinar.
  -SignMode collect 1ª passada: junta em -Store os binários que precisam de assinatura.
  -SignMode apply   2ª passada: troca os binários pelas cópias assinadas de -Store.
  -DryRun           (com apply) aceita cópias sem assinatura; a CI usa para provar que as passadas batem.
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)] [string] $Version,
  [Parameter(Mandatory)] [string] $OutputDir,
  [string] $Notes,
  [ValidateSet('none', 'collect', 'apply')] [string] $SignMode = 'none',
  [string] $Store,
  [switch] $DryRun
)

$ErrorActionPreference = 'Stop'

$packArgs = @(
  'pack',
  '--packId', 'RaceSpotter',
  '--packVersion', $Version,
  '--packTitle', 'RaceSpotter',
  '--packDir', 'artifacts/publish/app',
  '--mainExe', 'RaceSpotter.exe',
  '--icon', 'assets/icons/ico/racespotter.ico',
  '--outputDir', $OutputDir
)
if ($Notes) { $packArgs += @('--releaseNotes', $Notes) }

if ($SignMode -ne 'none') {
  if (-not $Store) { throw '-SignMode collect/apply exige -Store.' }
  New-Item -ItemType Directory -Force -Path $Store | Out-Null
  $script = (Resolve-Path "$PSScriptRoot/vpk-sign.ps1").Path
  $storeFull = (Resolve-Path $Store).Path
  # O vpk monta o comando para o cmd.exe: caminhos com espaço quebrariam o modelo.
  if ("$script$storeFull" -match '\s') { throw "Caminho com espaço não é suportado no modelo de assinatura: $script / $storeFull" }
  $template = "pwsh -NoProfile -File $script -Mode $SignMode -Store $storeFull"
  if ($DryRun) { $template += ' -DryRun' }
  $template += ' {{file...}}'
  # Todos os arquivos numa chamada só; a ordem não importa para o script.
  $packArgs += @('--signTemplate', $template, '--signParallel', '100')
} elseif ($DryRun) {
  throw '-DryRun só vale com -SignMode apply.'
}

& vpk @packArgs
if ($LASTEXITCODE -ne 0) { throw "vpk pack falhou ($LASTEXITCODE)." }
