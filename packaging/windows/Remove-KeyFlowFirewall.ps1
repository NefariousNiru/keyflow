[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)] [string]$Program)
$ErrorActionPreference = 'Stop'
$exe = [IO.Path]::GetFullPath($Program)
if ([IO.Path]::GetFileName($exe) -ne 'RemoteKeyboard.Windows.exe') { throw 'Select the installed KeyFlow executable.' }
$bytes = [Text.Encoding]::UTF8.GetBytes($exe.ToUpperInvariant())
$hash = [Security.Cryptography.SHA256]::Create()
try { $suffix = [BitConverter]::ToString($hash.ComputeHash($bytes)).Replace('-', '').Substring(0, 16) }
finally { $hash.Dispose() }
foreach ($profile in 'Private', 'Public') {
    $name = "Keyflow-$profile-WiFi-$suffix"
    if ($PSCmdlet.ShouldProcess($name, 'Remove KeyFlow firewall rule')) {
        Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    }
}
