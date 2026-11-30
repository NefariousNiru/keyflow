param(
    [string]$Version = '0.0.2',
    [string]$Dotnet = 'dotnet',
    [switch]$WindowsOnly,
    [switch]$RequireSignedWindows,
    [switch]$AuthenticatedRelease
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a numeric release version.' }
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$AuthenticatedRelease = $AuthenticatedRelease -or -not $WindowsOnly
if ($AuthenticatedRelease -and (-not (Test-Path -LiteralPath (Join-Path $root 'LICENSE')) -or
    -not (Test-Path -LiteralPath (Join-Path $root 'packaging/update-public-key.pem')) -or
    [string]::IsNullOrWhiteSpace($env:KEYFLOW_UPDATE_SIGNING_KEY_BASE64))) {
    throw 'Authenticated releases require the chosen license, pinned public key and protected project update-signing secret.'
}
if ($RequireSignedWindows -and (-not (Test-Path -LiteralPath (Join-Path $root 'LICENSE')) -or
    $env:KEYFLOW_WINDOWS_PUBLISHER_SPKI_SHA256 -notmatch '^[a-fA-F0-9]{64}$' -or
    $env:KEYFLOW_WINDOWS_CERT_THUMBPRINT -notmatch '^[a-fA-F0-9]{40}$')) {
    throw 'Signed releases require the chosen project LICENSE, trusted signing identity and pinned publisher.'
}
$release = Join-Path $root 'artifacts/release'
$publish = Join-Path $root 'artifacts/release-work/windows'
New-Item -ItemType Directory -Force $release | Out-Null
if ((Get-Item -LiteralPath $release).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Release directory cannot be a link.' }
foreach ($file in Get-ChildItem -LiteralPath $release -File) {
    if ($file.Name -match '^KeyFlow-\d+\.\d+\.\d+-(android\.apk|windows-x64-setup\.exe)$|^(SHA256SUMS\.txt|THIRD-PARTY-NOTICES\.txt|LICENSE\.txt|release-manifest\.(json|sig))$') {
        Remove-Item -LiteralPath $file.FullName
    }
}
if (Test-Path -LiteralPath $publish) {
    $resolved = (Resolve-Path -LiteralPath $publish).Path
    $allowed = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')) + [IO.Path]::DirectorySeparatorChar
    if (-not $resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or
        ((Get-Item -LiteralPath $publish).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Unsafe publish cleanup target.'
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
$publishArguments = @('publish', (Join-Path $root 'desktop/RemoteKeyboard.Windows'), '-c', 'Release', '-r', 'win-x64', '--self-contained', '-o', $publish)
if ($RequireSignedWindows) { $publishArguments += "/p:KeyFlowPublisherSpkiSha256=$env:KEYFLOW_WINDOWS_PUBLISHER_SPKI_SHA256" }
& $Dotnet @publishArguments
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
if ($RequireSignedWindows) { & (Join-Path $PSScriptRoot 'windows/Sign-Windows.ps1') -Path (Join-Path $publish 'RemoteKeyboard.Windows.exe') }
$compiler = & (Join-Path $PSScriptRoot 'windows/Install-Inno.ps1')
$compileArguments = @("/DAppVersion=$Version", "/DPublishDir=$publish", "/DReleaseDir=$release")
if ($RequireSignedWindows) {
    $signCache = Join-Path $root ('artifacts/release-work/signed-uninstaller/' + $env:KEYFLOW_WINDOWS_PUBLISHER_SPKI_SHA256)
    New-Item -ItemType Directory -Force $signCache | Out-Null
    $signCommand = '"' + (Get-Command pwsh).Source + '" -NoProfile -NonInteractive -File "' +
        (Join-Path $PSScriptRoot 'windows/Sign-Windows.ps1') + '" -Path $f'
    $compileArguments += '/DRequireSignedWindows=1', ("/DSignedCacheDir=$signCache"), ('/SKeyFlowSign=' + $signCommand)
}
& $compiler @compileArguments (Join-Path $PSScriptRoot 'windows/KeyFlow.iss')
if ($LASTEXITCODE -ne 0) { throw 'Windows installer build failed.' }
if ($RequireSignedWindows) {
    $signature = Get-AuthenticodeSignature -LiteralPath (Join-Path $release "KeyFlow-$Version-windows-x64-setup.exe")
    if ($signature.Status -ne 'Valid' -or $null -eq $signature.TimeStamperCertificate) { throw 'Installer signature/timestamp is invalid.' }
} else { Write-Output 'Windows artifacts are UNSIGNED development builds.' }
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
if (Test-Path -LiteralPath (Join-Path $root 'LICENSE')) {
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $release 'LICENSE.txt')
    $names += 'LICENSE.txt'
}
if (-not $WindowsOnly) { $names += "KeyFlow-$Version-android.apk" }
if ($AuthenticatedRelease) {
    & $Dotnet run --project (Join-Path $root 'packaging/KeyFlow.Release') -c Release -- sign $Version $release (Join-Path $root 'packaging/update-public-key.pem')
    if ($LASTEXITCODE -ne 0) { throw 'Project release-manifest signing failed.' }
    $names += 'release-manifest.json', 'release-manifest.sig'
} else { Write-Output 'Development build: authenticated update metadata is not produced without release signing.' }
$lines = foreach ($name in ($names | Sort-Object)) {
    $hash = (Get-FileHash -LiteralPath (Join-Path $release $name) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name"
}
[IO.File]::WriteAllLines((Join-Path $release 'SHA256SUMS.txt'), [string[]]$lines, [Text.Encoding]::ASCII)
Write-Output "Release assets built in $release"
