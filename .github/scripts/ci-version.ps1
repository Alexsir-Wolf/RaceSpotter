# Versão dos builds da CI (T-27): pré-release da próxima versão de patch, abaixo dela pela ordem SemVer.
# Ex.: última tag v0.1.0 e run 21 → 0.1.1-ci.21. Assim, quem instalou um build da CI recebe a release seguinte (CA-27).
#
#   pwsh .github/scripts/ci-version.ps1 -RunNumber 21            # imprime a versão
#   pwsh .github/scripts/ci-version.ps1 -SelfTest                # confere os casos fixos
param(
    [int] $RunNumber,
    [string] $LastTag,
    [switch] $SelfTest
)

$ErrorActionPreference = 'Stop'

function Get-CiVersion([string] $lastTag, [int] $runNumber) {
    if ($runNumber -lt 1) { throw "RunNumber inválido: $runNumber" }

    $last = if ([string]::IsNullOrWhiteSpace($lastTag)) {
        [System.Management.Automation.SemanticVersion]::new(0, 0, 0)
    } else {
        [System.Management.Automation.SemanticVersion]::new($lastTag.TrimStart('v'))
    }

    $next = [System.Management.Automation.SemanticVersion]::new($last.Major, $last.Minor, $last.Patch + 1)
    $ci = [System.Management.Automation.SemanticVersion]::new($next.Major, $next.Minor, $next.Patch, "ci.$runNumber")

    # Garantia da tarefa: acima da última release e abaixo da próxima.
    if (-not ($ci -gt $last -and $ci -lt $next)) { throw "Versão da CI $ci fora do intervalo ($last, $next)" }
    return $ci.ToString()
}

if ($SelfTest) {
    $cases = @(
        @{ Tag = 'v0.1.0'; Run = 21; Expected = '0.1.1-ci.21' },
        @{ Tag = 'v1.2.9'; Run = 3; Expected = '1.2.10-ci.3' },
        @{ Tag = ''; Run = 7; Expected = '0.0.1-ci.7' }
    )
    foreach ($case in $cases) {
        $actual = Get-CiVersion $case.Tag $case.Run
        if ($actual -ne $case.Expected) { throw "Tag '$($case.Tag)', run $($case.Run): esperado $($case.Expected), veio $actual" }
    }

    # Ordem numérica dos runs (ci.10 > ci.9) e release seguinte acima de qualquer build da CI.
    $nine = [System.Management.Automation.SemanticVersion]::new((Get-CiVersion 'v0.1.0' 9))
    $ten = [System.Management.Automation.SemanticVersion]::new((Get-CiVersion 'v0.1.0' 10))
    $release = [System.Management.Automation.SemanticVersion]::new('0.1.1')
    if (-not ($ten -gt $nine)) { throw 'ci.10 precisa ser maior que ci.9' }
    if (-not ($release -gt $ten)) { throw 'a release 0.1.1 precisa ser maior que 0.1.1-ci.10' }

    $threw = $false
    try { Get-CiVersion 'v0.1.0' 0 | Out-Null } catch { $threw = $true }
    if (-not $threw) { throw 'RunNumber 0 precisa falhar' }

    Write-Host 'ci-version: casos ok'
    return
}

if (-not $PSBoundParameters.ContainsKey('LastTag')) {
    $LastTag = git tag --list 'v*.*.*' --sort=-v:refname | Select-Object -First 1
}

Get-CiVersion $LastTag $RunNumber
