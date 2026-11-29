param(
    [string]$Version = '0.0.1',
    [string]$Dotnet = 'dotnet',
    [switch]$WindowsOnly
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a numeric release version.' }
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$release = Join-Path $root 'artifacts/release'
$publish = Join-Path $root 'artifacts/release-work/windows'
New-Item -ItemType Directory -Force $release | Out-Null
if (Test-Path -LiteralPath $publish) {
    $resolved = (Resolve-Path -LiteralPath $publish).Path
    $allowed = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')) + [IO.Path]::DirectorySeparatorChar
    if (-not $resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or
        ((Get-Item -LiteralPath $publish).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Unsafe publish cleanup target.'
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
& $Dotnet publish (Join-Path $root 'desktop/RemoteKeyboard.Windows') -c Release -r win-x64 --self-contained -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
$compiler = & (Join-Path $PSScriptRoot 'windows/Install-Inno.ps1')
& $compiler "/DAppVersion=$Version" "/DPublishDir=$publish" "/DReleaseDir=$release" (Join-Path $PSScriptRoot 'windows/KeyFlow.iss')
if ($LASTEXITCODE -ne 0) { throw 'Windows installer build failed.' }
if (-not $WindowsOnly) {
    foreach ($name in 'KEYFLOW_KEYSTORE_PATH', 'KEYFLOW_STORE_PASSWORD', 'KEYFLOW_KEY_PASSWORD') {
        if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
            throw "Missing protected signing setting $name."
        }
    }
    Push-Location (Join-Path $root 'android')
    try {
        & .\gradlew.bat --no-daemon lintRelease assembleRelease
        if ($LASTEXITCODE -ne 0) { throw 'Signed Android release build failed.' }
    } finally { Pop-Location }
    $apk = Join-Path $root 'android/app/build/outputs/apk/release/app-release.apk'
    $sdk = $env:ANDROID_HOME
    if (-not $sdk) { $sdk = $env:ANDROID_SDK_ROOT }
    $signer = Join-Path $sdk 'build-tools/36.0.0/apksigner.bat'
    & $signer verify --verbose --print-certs $apk
    if ($LASTEXITCODE -ne 0) { throw 'APK signature verification failed.' }
    $aapt = Join-Path $sdk 'build-tools/36.0.0/aapt.exe'
    $metadata = & $aapt dump badging $apk
    if ($LASTEXITCODE -ne 0 -or $metadata -match '^application-debuggable' -or
        -not (($metadata | Out-String).Contains("versionName='$Version'"))) {
        throw 'APK release version or debuggability validation failed.'
    }
    $manifest = & $aapt dump xmltree $apk AndroidManifest.xml
    if ($LASTEXITCODE -ne 0 -or $manifest -match 'ActivationProbeActivity|PairingProbeActivity|LanTestSurface|KeyboardTestService') {
        throw 'APK contains a debug-only component or an unreadable manifest.'
    }
    Copy-Item -LiteralPath $apk -Destination (Join-Path $release "KeyFlow-$Version-android.apk") -Force
}
Copy-Item -LiteralPath (Join-Path $root 'docs/THIRD-PARTY-NOTICES.txt') -Destination $release -Force
$names = @("KeyFlow-$Version-windows-x64-setup.exe", 'THIRD-PARTY-NOTICES.txt')
if (-not $WindowsOnly) { $names += "KeyFlow-$Version-android.apk" }
$lines = foreach ($name in ($names | Sort-Object)) {
    $hash = (Get-FileHash -LiteralPath (Join-Path $release $name) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name"
}
[IO.File]::WriteAllLines((Join-Path $release 'SHA256SUMS.txt'), [string[]]$lines, [Text.Encoding]::ASCII)
Write-Output "Release assets built in $release"
