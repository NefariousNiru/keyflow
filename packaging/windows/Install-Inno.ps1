param([string]$ToolsDirectory = "$PSScriptRoot/../../artifacts/tools")
$ErrorActionPreference = 'Stop'
$tools = [IO.Path]::GetFullPath($ToolsDirectory)
New-Item -ItemType Directory -Force $tools | Out-Null
$download = Join-Path $tools 'innosetup-6.7.4.exe'
if (-not (Test-Path -LiteralPath $download)) {
    Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' -OutFile $download
}
$expected = 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) {
    throw 'Inno Setup SHA-256 mismatch.'
}
if ((Get-AuthenticodeSignature -LiteralPath $download).Status -ne 'Valid') {
    throw 'Inno Setup Authenticode verification failed.'
}
$destination = Join-Path $tools 'inno'
if (-not (Test-Path -LiteralPath (Join-Path $destination 'ISCC.exe'))) {
    $process = Start-Process -FilePath $download -ArgumentList @(
        '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/NOICONS',
        ('/DIR="' + $destination + '"')
    ) -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw 'Inno Setup tool installation failed.' }
}
Join-Path $destination 'ISCC.exe'
