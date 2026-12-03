<#
.SYNOPSIS
  Confere a assinatura Authenticode de todos os executáveis da release do Velopack.

.DESCRIPTION
  Olha o Setup.exe e cada .exe/.dll dentro do zip portátil e do pacote completo (.nupkg) desta versão,
  que é de onde o app instalado e as atualizações saem. Escreve a tabela no resumo do run.
  Sem -ReportOnly, falha se algum não tiver assinatura válida.
#>
[CmdletBinding()]
param(
  [string] $ReleasesDir,
  # Só o pacote desta versão: o vpk download deixa o da release anterior na mesma pasta.
  [string] $Version,
  [switch] $ReportOnly,
  [switch] $SelfTest
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-SignatureRows([string] $Dir, [string] $Ver) {
  $rows = [System.Collections.Generic.List[object]]::new()
  $add = {
    param($Where, $Path)
    $sig = Get-AuthenticodeSignature -LiteralPath $Path
    $subject = if ($sig.SignerCertificate) { ($sig.SignerCertificate.Subject -split ',')[0] } else { '' }
    $rows.Add([pscustomobject]@{ Onde = $Where; Arquivo = [IO.Path]::GetFileName($Path); Status = "$($sig.Status)"; Assinante = $subject })
  }

  $setup = @(Get-ChildItem -LiteralPath $Dir -Filter '*-Setup.exe' -File)
  $portable = @(Get-ChildItem -LiteralPath $Dir -Filter '*-Portable.zip' -File)
  $full = @(Get-ChildItem -LiteralPath $Dir -Filter "*-$Ver-full.nupkg" -File)
  if ($setup.Count -eq 0 -or $portable.Count -eq 0 -or $full.Count -eq 0) {
    throw "Faltam o Setup.exe, o zip portátil ou o pacote completo da $Ver em $Dir."
  }

  foreach ($s in $setup) { & $add 'release' $s.FullName }
  $tmp = Join-Path ([IO.Path]::GetTempPath()) ('vpk-verify-' + [guid]::NewGuid())
  try {
    foreach ($c in $portable + $full) {
      $dest = Join-Path $tmp $c.BaseName
      [IO.Compression.ZipFile]::ExtractToDirectory($c.FullName, $dest)
      Get-ChildItem -LiteralPath $dest -Recurse -File -Include *.exe, *.dll | ForEach-Object { & $add $c.Name $_.FullName }
    }
  } finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
  }
  return , $rows
}

function Assert-Signed($Rows, [bool] $Report) {
  $bad = @($Rows | Where-Object Status -ne 'Valid')
  if ($bad.Count -gt 0 -and -not $Report) {
    throw "$($bad.Count) executável(is) sem assinatura válida: $(($bad | ForEach-Object { "$($_.Onde)/$($_.Arquivo)" }) -join ', ')"
  }
}

if ($SelfTest) {
  $root = Join-Path ([IO.Path]::GetTempPath()) ('vpk-verify-test-' + [guid]::NewGuid())
  $fails = 0
  function Assert([bool] $ok, [string] $name) {
    if ($ok) { Write-Host "ok   $name" } else { Write-Host "FAIL $name"; $script:fails++ }
  }
  function Test-Throws([scriptblock] $Block) { try { & $Block; return $false } catch { return $true } }
  # Uma DLL do próprio .NET, assinada pela Microsoft, faz o papel de executável assinado.
  $signed = [System.Diagnostics.Process].Assembly.Location
  function New-Zip([string] $Path, [hashtable] $Files) {
    $src = Join-Path $root ('src-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach ($k in $Files.Keys) {
      $dest = Join-Path $src $k
      New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
      if ($Files[$k]) { Copy-Item -LiteralPath $signed -Destination $dest } else { Set-Content -LiteralPath $dest -Value 'sem assinatura' }
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($src, $Path)
  }
  try {
    $dir = New-Item -ItemType Directory -Path (Join-Path $root 'releases')
    Copy-Item -LiteralPath $signed -Destination (Join-Path $dir 'App-win-Setup.exe')
    New-Zip (Join-Path $dir 'App-win-Portable.zip') @{ 'Update.exe' = $true; 'current/App.exe' = $true }
    New-Zip (Join-Path $dir 'App-1.0.1-full.nupkg') @{ 'lib/app/App.exe' = $true }
    # Pacote da release anterior, sem assinatura: precisa ser ignorado.
    New-Zip (Join-Path $dir 'App-1.0.0-full.nupkg') @{ 'lib/app/App.exe' = $false }

    $rows = Get-SignatureRows $dir '1.0.1'
    Assert ($rows.Count -eq 4) 'confere Setup.exe, zip e só o pacote desta versão'
    Assert (-not (Test-Throws { Assert-Signed $rows $false })) 'tudo assinado passa'

    New-Zip (Join-Path $dir 'App-1.0.2-full.nupkg') @{ 'lib/app/App.exe' = $true; 'lib/app/Squirrel.exe' = $false }
    $rows = Get-SignatureRows $dir '1.0.2'
    Assert (Test-Throws { Assert-Signed $rows $false }) 'executável sem assinatura falha'
    Assert (-not (Test-Throws { Assert-Signed $rows $true })) '-ReportOnly não falha'

    Assert (Test-Throws { Get-SignatureRows $dir '9.9.9' }) 'falta o pacote da versão: falha'
    Remove-Item -LiteralPath (Join-Path $dir 'App-win-Portable.zip')
    Assert (Test-Throws { Get-SignatureRows $dir '1.0.1' }) 'falta o zip portátil: falha'
  } finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
  }
  if ($fails -gt 0) { throw "$fails caso(s) do self-test falharam." }
  Write-Host 'Self-test do vpk-verify.ps1 passou.'
  return
}

if (-not $ReleasesDir -or -not $Version) { throw 'Informe -ReleasesDir e -Version.' }
$rows = Get-SignatureRows $ReleasesDir $Version

$rows | Format-Table -AutoSize | Out-String | Write-Host
if ($env:GITHUB_STEP_SUMMARY) {
  $md = @('## Assinatura dos executáveis', '| Onde | Arquivo | Status | Assinante |', '|---|---|---|---|')
  $md += $rows | ForEach-Object { "| $($_.Onde) | $($_.Arquivo) | $($_.Status) | $($_.Assinante) |" }
  $md | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8
}
Assert-Signed $rows $ReportOnly.IsPresent
