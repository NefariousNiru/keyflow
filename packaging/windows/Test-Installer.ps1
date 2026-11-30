param([Parameter(Mandatory)] [string]$Installer, [string]$BaselineInstaller)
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
$uninstallName = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{584B6B8F-78EF-4B9C-A698-B58497AA993F}_is1'
$oldUninstall = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($uninstallName)
$uninstallValues = @()
if ($oldUninstall) {
    foreach ($name in $oldUninstall.GetValueNames()) {
        $uninstallValues += @{Name=$name; Value=$oldUninstall.GetValue($name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames); Kind=$oldUninstall.GetValueKind($name)}
    }
    $oldUninstall.Dispose()
}
$dataRoot = Join-Path $env:LOCALAPPDATA 'Keyflow'
$preserved = @{}
foreach ($name in 'identity.bin','wifi.json','excluded.json','updates.json') {
    $file = Join-Path $dataRoot $name
    if (Test-Path -LiteralPath $file) { $preserved[$name] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
}
function Pairing-Snapshot {
    $peer = Join-Path $dataRoot 'peer.bin'
    if (-not (Test-Path -LiteralPath $peer)) { return $null }
    Add-Type -AssemblyName System.Security
    $decoded = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($peer),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    try {
        $record = [Text.Encoding]::UTF8.GetString($decoded) | ConvertFrom-Json
        @{Pin=$record.Pin; PairedAt=([DateTimeOffset]$record.PairedAt).ToUnixTimeMilliseconds()}
    } finally { [Array]::Clear($decoded,0,$decoded.Length) }
}
$paired = Pairing-Snapshot
try {
    foreach ($phase in 'Install', 'Upgrade') {
        $selected = if ($phase -eq 'Install' -and $BaselineInstaller) { (Resolve-Path -LiteralPath $BaselineInstaller).Path } else { $setup }
        $process = Start-Process -FilePath $selected -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0) { throw "$phase failed." }
        foreach ($file in 'RemoteKeyboard.Windows.exe', 'coreclr.dll', 'hostfxr.dll',
            'Set-KeyflowFirewall.ps1', 'Remove-KeyFlowFirewall.ps1', 'THIRD-PARTY-NOTICES.txt', 'unins000.exe') {
            if (-not (Test-Path -LiteralPath (Join-Path $target $file))) { throw "$phase omitted $file." }
        }
        "$phase passed."
        if ($phase -eq 'Install') {
            $current = (Get-ItemProperty -LiteralPath $startupKey -Name KeyFlow -ErrorAction SilentlyContinue).KeyFlow
            if ($current -ne $startup) { throw 'Startup changed without opt-in.' }
            # Deny replacement of the installed executable. Setup must fail safely, then allow retry.
            $installedExe = Join-Path $target 'RemoteKeyboard.Windows.exe'
            $beforeFailure = (Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash
            $lock = [IO.File]::Open($installedExe,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
            try {
                $failed = Start-Process -FilePath $setup -ArgumentList ($arguments + '/NOCLOSEAPPLICATIONS') -WindowStyle Hidden -Wait -PassThru
                if ($failed.ExitCode -eq 0) { throw 'Replacement denial did not fail setup as expected.' }
            } finally { $lock.Dispose() }
            if ((Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash -ne $beforeFailure) { throw 'Failed setup damaged the existing executable.' }
            'Failed upgrade retained the existing executable; retrying setup.'
            $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/TASKS=startup', ('/DIR="' + $target + '"'))
        }
        if ($phase -eq 'Upgrade') {
            if (-not (Test-Path -LiteralPath (Join-Path $target 'LICENSE.txt'))) { throw 'Chosen project license was not installed.' }
            $registration = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($uninstallName)
            if (-not $registration) { throw "Installer registration was not found in the current registry view: HKCU\$uninstallName. Check the installer log and registry view before continuing validation." }
            try { if ($registration.GetValue('DisplayName') -ne 'KeyFlow') { throw 'Installed display name must be KeyFlow.' } }
            finally { $registration.Dispose() }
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
    foreach ($name in $preserved.Keys) {
        if ((Get-FileHash -LiteralPath (Join-Path $dataRoot $name) -Algorithm SHA256).Hash -ne $preserved[$name]) { throw "Upgrade/uninstall changed $name." }
    }
    $after = Pairing-Snapshot
    if ($paired -and (-not $after -or $after.Pin -ne $paired.Pin -or $after.PairedAt -ne $paired.PairedAt)) { throw 'Upgrade/uninstall replaced pairing or renewed its authorization.' }
    if (Test-Path -LiteralPath $target) {
        $remaining = @(Get-ChildItem -LiteralPath $target -Recurse -Force | ForEach-Object FullName)
        if ($remaining.Count) { $remaining | Write-Output; throw 'Installer-owned test files remain; inspect the exact paths above.' }
    }
    'Existing protected identity/settings and any original pairing issue time were retained. No test application files remain.'
} finally {
    if ($agent) {
        if (-not $agent.HasExited) { Stop-Process -Id $agent.Id }
        $agent.Dispose()
    }
    if ($null -ne $startup) {
        New-Item -Path $startupKey -Force | Out-Null
        Set-ItemProperty -LiteralPath $startupKey -Name KeyFlow -Value $startup
    }
    if ($uninstallValues.Count -gt 0) {
        $restore = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($uninstallName)
        try { foreach ($entry in $uninstallValues) { $restore.SetValue($entry.Name,$entry.Value,$entry.Kind) } }
        finally { $restore.Dispose() }
    }
}
