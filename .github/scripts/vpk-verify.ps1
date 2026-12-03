<#
.SYNOPSIS
  Confere a assinatura Authenticode de todos os executáveis da release do Velopack.

.DESCRIPTION
  Olha o Setup.exe e cada .exe/.dll dentro do zip portátil e do pacote completo (.nupkg), que é de
  onde o app instalado e as atualizações saem. Escreve a tabela no resumo do run.
  Sem -ReportOnly, falha se algum não tiver assinatura válida.
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)] [string] $ReleasesDir,
  # Só o pacote desta versão: o vpk download deixa o da release anterior na mesma pasta.
  [Parameter(Mandatory)] [string] $Version,
  [switch] $ReportOnly
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$rows = [System.Collections.Generic.List[object]]::new()
function Add-Row([string] $Where, [string] $Path) {
  $sig = Get-AuthenticodeSignature -LiteralPath $Path
  $subject = if ($sig.SignerCertificate) { ($sig.SignerCertificate.Subject -split ',')[0] } else { '' }
  $rows.Add([pscustomobject]@{ Onde = $Where; Arquivo = [IO.Path]::GetFileName($Path); Status = "$($sig.Status)"; Assinante = $subject })
}

$setup = Get-ChildItem -LiteralPath $ReleasesDir -Filter '*-Setup.exe' -File
$containers = @(Get-ChildItem -LiteralPath $ReleasesDir -File | Where-Object { $_.Name -like '*-Portable.zip' -or $_.Name -like "*-$Version-full.nupkg" })
if (-not $setup -or $containers.Count -lt 2) { throw "Faltam o Setup.exe, o zip portátil ou o pacote completo em $ReleasesDir." }

foreach ($s in $setup) { Add-Row 'release' $s.FullName }

$tmp = Join-Path ([IO.Path]::GetTempPath()) ('vpk-verify-' + [guid]::NewGuid())
try {
  foreach ($c in $containers) {
    $dest = Join-Path $tmp $c.BaseName
    [IO.Compression.ZipFile]::ExtractToDirectory($c.FullName, $dest)
    Get-ChildItem -LiteralPath $dest -Recurse -File -Include *.exe, *.dll | ForEach-Object { Add-Row $c.Name $_.FullName }
  }
} finally {
  Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

$rows | Format-Table -AutoSize | Out-String | Write-Host
if ($env:GITHUB_STEP_SUMMARY) {
  $md = @('## Assinatura dos executáveis', '| Onde | Arquivo | Status | Assinante |', '|---|---|---|---|')
  $md += $rows | ForEach-Object { "| $($_.Onde) | $($_.Arquivo) | $($_.Status) | $($_.Assinante) |" }
  $md | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8
}

$bad = @($rows | Where-Object Status -ne 'Valid')
if ($bad.Count -gt 0 -and -not $ReportOnly) {
  throw "$($bad.Count) executável(is) sem assinatura válida: $(($bad | ForEach-Object { "$($_.Onde)/$($_.Arquivo)" }) -join ', ')"
}
