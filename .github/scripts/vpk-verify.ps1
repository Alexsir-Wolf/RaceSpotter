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
      # Filtro explícito: no PowerShell 5.1, -Include com -LiteralPath é ignorado.
      Get-ChildItem -LiteralPath $dest -Recurse -File | Where-Object { $_.Extension -in '.exe', '.dll' } | ForEach-Object { & $add $c.Name $_.FullName }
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
  function Test-Throws([scriptblock] $Block) { try { & $Block | Out-Null; return $false } catch { return $true } }
  # Uma DLL do próprio .NET, assinada pela Microsoft, faz o papel de executável assinado.
  $signed = [System.Diagnostics.Process].Assembly.Location
  New-Item -ItemType Directory -Path $root | Out-Null
  # PE de verdade sem assinatura (status NotSigned, como os binários do vpk antes da SignPath).
  $unsigned = Join-Path $root 'sem-assinatura.dll'
  Add-Type -TypeDefinition 'public static class VpkVerifySelfTest { }' -OutputAssembly $unsigned -OutputType Library
  # PE assinado e alterado depois (status HashMismatch).
  $tampered = Join-Path $root 'alterado.dll'
  # Muda um byte no início da imagem: o fim do arquivo é o bloco da assinatura, que não entra no hash.
  $bytes = [IO.File]::ReadAllBytes($signed); $i = [int]($bytes.Length / 4); $bytes[$i] = $bytes[$i] -bxor 0xFF
  [IO.File]::WriteAllBytes($tampered, $bytes)
  function New-Zip([string] $Path, [hashtable] $Files) {
    $src = Join-Path $root ('src-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $src | Out-Null
    foreach ($k in $Files.Keys) {
      $dest = Join-Path $src $k
      New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
      if ($Files[$k] -eq 'texto') { Set-Content -LiteralPath $dest -Value 'metadados'; continue }
      $from = switch ($Files[$k]) { 'assinado' { $signed } 'sem' { $unsigned } 'alterado' { $tampered } }
      Copy-Item -LiteralPath $from -Destination $dest
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($src, $Path)
  }
  # Roda o script como o release.yml roda; devolve $true se ele falhou.
  function Test-ScriptFails([string] $Dir, [string] $Ver, [switch] $Report) {
    $exe = (Get-Process -Id $PID).Path
    $cmd = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath, '-ReleasesDir', $Dir, '-Version', $Ver)
    if ($Report) { $cmd += '-ReportOnly' }
    $env:GITHUB_STEP_SUMMARY = $null
    # O erro do filho sai no stderr; no PowerShell 5.1, com Stop, isso viraria exceção aqui.
    $ErrorActionPreference = 'Continue'
    $script:childOutput = (& $exe @cmd 2>&1 | Out-String)
    return $LASTEXITCODE -ne 0
  }
  try {
    $dir = New-Item -ItemType Directory -Path (Join-Path $root 'releases')
    Copy-Item -LiteralPath $signed -Destination (Join-Path $dir 'App-win-Setup.exe')
    New-Zip (Join-Path $dir 'App-win-Portable.zip') @{ 'Update.exe' = 'assinado'; 'current/App.exe' = 'assinado'; 'current/lib.dll' = 'assinado' }
    New-Zip (Join-Path $dir 'App-1.0.1-full.nupkg') @{ 'lib/app/App.exe' = 'assinado'; 'RaceSpotter.nuspec' = 'texto' }
    # Pacote da release anterior, sem assinatura: precisa ser ignorado.
    New-Zip (Join-Path $dir 'App-1.0.0-full.nupkg') @{ 'lib/app/App.exe' = 'sem' }

    $rows = Get-SignatureRows $dir '1.0.1'
    Assert ($rows.Count -eq 5) 'confere Setup.exe, .exe e .dll, ignora o que não é executável e só o pacote desta versão'
    Assert (-not (Test-Throws { Assert-Signed $rows $false })) 'tudo assinado passa'
    Assert (-not (Test-ScriptFails $dir '1.0.1')) 'script: tudo assinado termina sem erro'

    New-Zip (Join-Path $dir 'App-1.0.2-full.nupkg') @{ 'lib/app/App.exe' = 'assinado'; 'lib/app/Squirrel.exe' = 'sem' }
    $rows = Get-SignatureRows $dir '1.0.2'
    Assert (@($rows | Where-Object Status -eq 'NotSigned').Count -eq 1) 'PE sem assinatura aparece como NotSigned'
    Assert (Test-Throws { Assert-Signed $rows $false }) 'executável sem assinatura falha'
    Assert (-not (Test-Throws { Assert-Signed $rows $true })) '-ReportOnly não falha'
    Assert (Test-ScriptFails $dir '1.0.2') 'script: sem -ReportOnly falha'
    Assert (-not (Test-ScriptFails $dir '1.0.2' -Report)) 'script: com -ReportOnly termina sem erro'

    New-Zip (Join-Path $dir 'App-1.0.3-full.nupkg') @{ 'lib/app/App.exe' = 'assinado'; 'lib/app/lib.dll' = 'sem' }
    Assert (Test-ScriptFails $dir '1.0.3') 'DLL sem assinatura falha'
    New-Zip (Join-Path $dir 'App-1.0.4-full.nupkg') @{ 'lib/app/App.exe' = 'alterado' }
    Assert (Test-ScriptFails $dir '1.0.4') 'executável alterado depois de assinado (HashMismatch) falha'

    Assert (Test-Throws { Get-SignatureRows $dir '9.9.9' }) 'falta o pacote da versão: falha'
    $exe = (Get-Process -Id $PID).Path
    $ErrorActionPreference = 'Continue'
    $out = & $exe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -ReleasesDir $dir 2>&1 | Out-String
    Assert ($LASTEXITCODE -ne 0 -and $out -match 'Informe -ReleasesDir') 'script: sem -Version falha pedindo a versão'
    $out = & $exe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Version '1.0.1' 2>&1 | Out-String
    Assert ($LASTEXITCODE -ne 0 -and $out -match 'Informe -ReleasesDir') 'script: sem -ReleasesDir falha pedindo a pasta'
    $ErrorActionPreference = 'Stop'
    Move-Item -LiteralPath (Join-Path $dir 'App-win-Setup.exe') -Destination (Join-Path $root 'setup.bak')
    Assert (Test-Throws { Get-SignatureRows $dir '1.0.1' }) 'falta o Setup.exe: falha'
    Move-Item -LiteralPath (Join-Path $root 'setup.bak') -Destination (Join-Path $dir 'App-win-Setup.exe')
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
