# Mede CPU e memória de um processo por um tempo (T-29, CA-31: RN-32 e RN-33).
#
#   powershell -File tools/measure-process.ps1                       # RaceSpotter, 60 s
#   powershell -File tools/measure-process.ps1 -Seconds 120 -Label "tray com o LMU"
#
# CPU em % de UM núcleo (como a RN-32), média e pico de amostras de 1 s. Memória: working set (o que o Gerenciador
# de Tarefas chama de memória residente) e bytes privados, média e pico.
param(
    [string] $Name = 'RaceSpotter',
    [int] $Seconds = 60,
    [string] $Label = ''
)

$ErrorActionPreference = 'Stop'

$process = Get-Process -Name $Name -ErrorAction SilentlyContinue | Select-Object -First 1
if ($null -eq $process) { throw "Processo '$Name' não está rodando." }

$cpu = New-Object System.Collections.Generic.List[double]
$workingSet = New-Object System.Collections.Generic.List[double]
$private = New-Object System.Collections.Generic.List[double]

$process.Refresh()
$lastCpu = $process.TotalProcessorTime
$lastTime = [DateTime]::UtcNow
for ($i = 0; $i -lt $Seconds; $i++) {
    Start-Sleep -Seconds 1
    $process.Refresh()
    if ($process.HasExited) { throw "Processo '$Name' encerrou durante a medição." }

    $now = [DateTime]::UtcNow
    $cpuNow = $process.TotalProcessorTime
    $cpu.Add(100.0 * ($cpuNow - $lastCpu).TotalMilliseconds / ($now - $lastTime).TotalMilliseconds)
    $workingSet.Add($process.WorkingSet64 / 1MB)
    $private.Add($process.PrivateMemorySize64 / 1MB)
    $lastCpu = $cpuNow
    $lastTime = $now
}

function Get-Summary($values) {
    $stats = $values | Measure-Object -Average -Maximum
    return '{0:N2} / {1:N2}' -f $stats.Average, $stats.Maximum
}

$cpuAverage = ($cpu | Measure-Object -Average).Average
$workingSetMax = ($workingSet | Measure-Object -Maximum).Maximum

"| Situação | CPU % de um núcleo (média / pico) | Working set MB (média / pico) | Privados MB (média / pico) | RN-32 (< 1%) | RN-33 (< 150 MB) |"
'|---|---|---|---|---|---|'
'| {0} | {1} | {2} | {3} | {4} | {5} |' -f $(if ($Label) { $Label } else { "$Name, $Seconds s" }),
    (Get-Summary $cpu), (Get-Summary $workingSet), (Get-Summary $private),
    $(if ($cpuAverage -lt 1) { 'ok' } else { 'acima' }),
    $(if ($workingSetMax -lt 150) { 'ok' } else { 'acima' })
