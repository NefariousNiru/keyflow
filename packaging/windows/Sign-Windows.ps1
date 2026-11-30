#Requires -Version 7.4
param([Parameter(Mandatory)] [string]$Path)
$ErrorActionPreference = 'Stop'
$thumb = $env:KEYFLOW_WINDOWS_CERT_THUMBPRINT
$pin = $env:KEYFLOW_WINDOWS_PUBLISHER_SPKI_SHA256
if ($thumb -notmatch '^[a-fA-F0-9]{40}$' -or $pin -notmatch '^[a-fA-F0-9]{64}$') {
    throw 'Configure a protected code-signing certificate and its pinned SHA-256 public-key identity.'
}
$timestamp = $null
if (-not [Uri]::TryCreate($env:KEYFLOW_WINDOWS_TIMESTAMP_URL, [UriKind]::Absolute, [ref]$timestamp) -or
    $timestamp.Scheme -ne 'https' -or $timestamp.UserInfo -or $timestamp.Fragment) {
    throw 'An HTTPS RFC 3161 timestamp URL is required.'
}
$certificate = Get-Item -LiteralPath "Cert:/CurrentUser/My/$thumb"
if (-not $certificate.HasPrivateKey) { throw 'The code-signing private key is unavailable.' }
$actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($certificate.PublicKey.ExportSubjectPublicKeyInfo()))
if ($actual -ine $pin) { throw 'The signing certificate does not match the pinned publisher.' }
$tool = Get-Command signtool.exe -ErrorAction SilentlyContinue
if (-not $tool) {
    $sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
    $tool = Get-ChildItem -LiteralPath $sdk -Directory | Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64/signtool.exe' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
} else { $tool = $tool.Source }
if (-not $tool) { throw 'Windows SDK SignTool is required for signed builds.' }
$file = (Resolve-Path -LiteralPath $Path).Path
& $tool sign /sha1 $thumb /fd SHA256 /tr $timestamp.AbsoluteUri /td SHA256 $file
if ($LASTEXITCODE -ne 0) { throw 'Authenticode signing or timestamping failed.' }
$signature = Get-AuthenticodeSignature -LiteralPath $file
if ($signature.Status -ne 'Valid' -or $null -eq $signature.TimeStamperCertificate -or
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($signature.SignerCertificate.PublicKey.ExportSubjectPublicKeyInfo())) -ine $pin) {
    throw 'Signed artifact verification failed; a trusted timestamp and the intended publisher are required.'
}
