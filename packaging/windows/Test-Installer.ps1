param([Parameter(Mandatory)] [string]$Installer)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$target = Join-Path $root ('artifacts/install-test-' + [guid]::NewGuid().ToString('N'))
if (-not $target.StartsWith((Join-Path $root 'artifacts') + [IO.Path]::DirectorySeparatorChar,
    [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe installation test target.' }
$setup = (Resolve-Path -LiteralPath $Installer).Path
$arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/TASKS=""', ('/DIR="' + $target + '"'))
$startupKey = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Run'
$startup = (Get-ItemProperty -LiteralPath $startupKey -Name KeyFlow -ErrorAction SilentlyContinue).KeyFlow
$agent = $null
try {
    foreach ($phase in 'Install', 'Upgrade') {
        $process = Start-Process -FilePath $setup -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0) { throw "$phase failed." }
        foreach ($file in 'RemoteKeyboard.Windows.exe', 'coreclr.dll', 'hostfxr.dll',
            'Set-KeyflowFirewall.ps1', 'Remove-KeyFlowFirewall.ps1', 'THIRD-PARTY-NOTICES.txt', 'unins000.exe') {
            if (-not (Test-Path -LiteralPath (Join-Path $target $file))) { throw "$phase omitted $file." }
        }
        "$phase passed."
        if ($phase -eq 'Install') {
            $current = (Get-ItemProperty -LiteralPath $startupKey -Name KeyFlow -ErrorAction SilentlyContinue).KeyFlow
            if ($current -ne $startup) { throw 'Startup changed without opt-in.' }
            $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/TASKS=startup', ('/DIR="' + $target + '"'))
        }
    }
    if ((Get-ItemProperty -LiteralPath $startupKey -Name KeyFlow).KeyFlow -ne ('"' + (Join-Path $target 'RemoteKeyboard.Windows.exe') + '"')) {
        throw 'Startup opt-in was not registered.'
    }
    $exe = Join-Path $target 'RemoteKeyboard.Windows.exe'
    $agent = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 4
    if ($agent.HasExited) { throw 'Installed tray agent exited early or another instance is running.' }
    $runtime = $agent.Modules | Where-Object ModuleName -eq 'coreclr.dll'
    if ($runtime.FileName -ne (Join-Path $target 'coreclr.dll')) { throw 'Installed agent did not use its bundled runtime.' }
    $second = Start-Process -FilePath $exe -WindowStyle Hidden -Wait -PassThru
    if ($second.ExitCode -ne 0 -or $agent.HasExited) { throw 'Single-instance behavior failed.' }
    $exit = Start-Process -FilePath $exe -ArgumentList '--exit' -WindowStyle Hidden -Wait -PassThru
    if ($exit.ExitCode -ne 0 -or -not $agent.WaitForExit(10000)) { throw 'Installed agent shutdown failed.' }
    'Installed launch, single instance and graceful shutdown passed.'
    $uninstall = Start-Process -FilePath (Join-Path $target 'unins000.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -WindowStyle Hidden -Wait -PassThru
    if ($uninstall.ExitCode -ne 0) { throw 'Uninstall failed.' }
    if (Test-Path -LiteralPath $exe) { throw 'Uninstall retained application executable.' }
    if ((Get-ItemProperty -LiteralPath $startupKey -Name KeyFlow -ErrorAction SilentlyContinue).KeyFlow) {
        throw 'Uninstall retained startup registration.'
    }
    'Uninstall passed. Silent mode preserved existing pairing.'
} finally {
    if ($agent) {
        if (-not $agent.HasExited) { Stop-Process -Id $agent.Id }
        $agent.Dispose()
    }
    if ($null -ne $startup) {
        New-Item -Path $startupKey -Force | Out-Null
        Set-ItemProperty -LiteralPath $startupKey -Name KeyFlow -Value $startup
    }
}
