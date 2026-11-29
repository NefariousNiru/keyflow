param(
    [Parameter(Mandatory)] [string]$Executable,
    [int]$Seconds = 300
)
$ErrorActionPreference = 'Stop'
if ($Seconds -lt 300) { throw 'Use at least five minutes for idle measurements.' }
$path = (Resolve-Path -LiteralPath $Executable).Path
$process = Start-Process -FilePath $path -WindowStyle Hidden -PassThru
try {
    Start-Sleep -Seconds 15
    $process.Refresh()
    if ($process.HasExited) { throw 'Agent exited before measurement; check for an existing instance.' }
    $cpu = $process.TotalProcessorTime.TotalMilliseconds
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $workingSets = [Collections.Generic.List[double]]::new()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        Start-Sleep -Seconds 10
        $process.Refresh()
        if ($process.HasExited) { throw 'Agent exited during measurement.' }
        $workingSets.Add($process.WorkingSet64 / 1MB)
    }
    [pscustomobject]@{
        Seconds = [math]::Round($watch.Elapsed.TotalSeconds, 1)
        CpuPercent = [math]::Round(($process.TotalProcessorTime.TotalMilliseconds - $cpu) /
            $watch.Elapsed.TotalMilliseconds / [Environment]::ProcessorCount * 100, 3)
        MeanWorkingSetMiB = [math]::Round(($workingSets | Measure-Object -Average).Average, 2)
        PeakWorkingSetMiB = [math]::Round(($workingSets | Measure-Object -Maximum).Maximum, 2)
        LogicalProcessors = [Environment]::ProcessorCount
        WindowsBuild = [Environment]::OSVersion.Version.Build
    } | ConvertTo-Json
} finally {
    # Only the process created above belongs to this measurement.
    if (-not $process.HasExited) { Stop-Process -Id $process.Id }
    $process.Dispose()
}
