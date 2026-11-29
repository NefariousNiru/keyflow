using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using RemoteKeyboard.Windows.Network;

namespace RemoteKeyboard.Windows;

internal static class FirewallSetup
{
    public static async Task ConfigureAsync(WifiSelection? selection)
    {
        var link = selection is null ? null : WindowsWifi.Find(selection);
        if (link is null) { MessageBox.Show("Select connected trusted Wi-Fi first.", "KeyFlow"); return; }
        // EncodedCommand protects spaces and quoting in the installed path and interface name.
        static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
        var script = Path.Combine(AppContext.BaseDirectory, "Set-KeyflowFirewall.ps1");
        var command = "& " + Quote(script) + " -Program " + Quote(Environment.ProcessPath!) +
            " -InterfaceAlias " + Quote(link.InterfaceName);
        if (selection?.PublicPeer is { } peer) command += " -PublicPeer " + Quote(peer);
        try
        {
            var info = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                Arguments = "-NoProfile -ExecutionPolicy RemoteSigned -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command))
            };
            using var process = Process.Start(info);
            if (process is null) return;
            await process.WaitForExitAsync();
            if (process.ExitCode != 0)
            {
                MessageBox.Show("Windows could not configure this firewall rule. Check administrator policy and the selected Wi-Fi.", "KeyFlow");
                return;
            }
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Keyflow");
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "firewall-configured"), "1");
            MessageBox.Show("The firewall rule is scoped to the selected Wi-Fi. Public Wi-Fi is restricted to the approved phone address.", "KeyFlow");
        }
        catch (Win32Exception)
        {
            MessageBox.Show("Firewall setup was canceled or unavailable. KeyFlow needs local access on the selected Wi-Fi.", "KeyFlow");
        }
    }
}
