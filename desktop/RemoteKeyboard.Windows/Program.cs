using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using RemoteKeyboard.Core.Pairing;
using RemoteKeyboard.Core.Protocol;
using RemoteKeyboard.Core.Sessions;
using RemoteKeyboard.Windows.Network;
using RemoteKeyboard.Windows.Native;
using Microsoft.Win32;

namespace RemoteKeyboard.Windows;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        string identityName = @"Local\KeyFlow-" + System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value;
        if (args is ["--exit"])
        {
            if (EventWaitHandle.TryOpenExisting(identityName + "-exit", out var signal))
                using (signal) signal.Set();
            // Installers need shutdown completion, not just delivery of the exit signal.
            using var ending = new Mutex(false, identityName);
            bool acquired;
            try { acquired = ending.WaitOne(TimeSpan.FromSeconds(15)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (acquired) ending.ReleaseMutex();
            else Environment.ExitCode = 1;
            return;
        }
        using var instance = new Mutex(true, identityName, out bool first);
        if (!first)
        {
            if (EventWaitHandle.TryOpenExisting(identityName + "-show", out var signal))
                using (signal) signal.Set();
            return;
        }
        ApplicationConfiguration.Initialize();
        using var dispatcher = new Control();
        _ = dispatcher.Handle;
        using var exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, identityName + "-exit");
        var shutdown = ThreadPool.RegisterWaitForSingleObject(exitSignal,
            (_, _) => dispatcher.BeginInvoke(Application.ExitThread), null, Timeout.Infinite, false);
        using var icon = new Icon(typeof(Program), "KeyFlow.ico");
        using var menu = new ContextMenuStrip();
        using var tray = new NotifyIcon
        {
            Icon = icon,
            Text = "KeyFlow",
            ContextMenuStrip = menu,
            Visible = true
        };

        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Keyflow");
        var preference = Path.Combine(root, "wifi.json");
        var store = new WindowsTrustStore(root);
        using var identity = store.LoadOrCreateIdentity();
        var pairing = new PairingWindow(TimeProvider.System);
        var trust = new DesktopTrust(store, pairing, TimeProvider.System);
        var exclusions = Path.Combine(root, "excluded.json");
        using var input = new WindowsInput(File.Exists(exclusions)
            ? JsonSerializer.Deserialize<string[]>(File.ReadAllText(exclusions)) : []);
        using var hooks = new FocusHooks(input.Refresh);
        var host = new LanHost(trust, pairing, identity, input, focusEvents: input.FocusEvents);
        using var delayedAction = new System.Windows.Forms.Timer { Interval = 500 };
        bool exclude = false;
        delayedAction.Tick += (_, _) =>
        {
            delayedAction.Stop();
            if (exclude)
            {
                input.ExcludeCurrent();
                Directory.CreateDirectory(root);
                File.WriteAllText(exclusions, JsonSerializer.Serialize(input.ExcludedApplications));
            }
            else input.ArmManual();
        };
        CancellationTokenSource? running = null;
        Task? listening = null;
        WifiSelection? selection = LoadSelection(preference);

        (TrustedPeer? Peer, bool CanPair, bool Unavailable) ReadTrustState()
        {
            try { return (trust.Peer, trust.CanPair, false); }
            catch (Exception error) when (error is IOException or System.Security.Cryptography.CryptographicException or JsonException)
            {
                // Retain failed trust and offer explicit removal; never silently authorize replacement.
                return (null, false, true);
            }
        }

        void PairPhone()
        {
            if (host.Listening?.Address is { } address && host.ArmPairing() is { } code)
            {
                using var dialog = new PairDialog(address.ToString(), code, () => host.Listening is not null && pairing.IsOpen);
                dialog.ShowDialog();
                pairing.Cancel();
            }
        }

        void RemovePhone()
        {
            if (MessageBox.Show("Remove the authorized phone? It will need a new pairing code to connect again.",
                "Remove phone", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                trust.Revoke();
        }

        void Stop()
        {
            if (running is null)
                return;
            running.Cancel();
            input.SetPaused(true);
            try
            {
                listening?.GetAwaiter().GetResult();
            }
            finally
            {
                running.Dispose();
                running = null;
            }
        }

        void Start()
        {
            if (selection is not { } selected)
                return;
            running = new CancellationTokenSource();
            input.SetPaused(false);
            var token = running.Token;
            listening = Task.Run(() => host.RunAsync(selected, token), token);
        }

        void Select(WifiSelection? chosen)
        {
            Stop();
            if (chosen is null)
                File.Delete(preference);
            else
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(preference, JsonSerializer.Serialize(chosen));
            }
            selection = chosen;
            Start();
        }

        using var automaticUpdates = new Updates.AutomaticUpdates(() => !pairing.IsOpen && (running is null || !host.Connected), () => running is null,
            message => tray.ShowBalloonTip(8000, "KeyFlow updates", message, ToolTipIcon.Info));
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            menu.Items.Add(selection is null ? "Select a trusted Wi-Fi profile" : host.Status).Enabled = false;
            var networks = new ToolStripMenuItem("Trusted Wi-Fi");
            try
            {
                foreach (var link in WindowsWifi.ListEligible())
                {
                    var choice = new ToolStripMenuItem(link.IsPublic ? $"{link.Label} (Public)" : link.Label)
                    {
                        Checked = selection?.Profile == link.Selection.Profile &&
                            selection.Adapter == link.Selection.Adapter &&
                            (selection.PublicPeer is not null) == link.IsPublic
                    };
                    choice.Click += (_, _) =>
                    {
                        if (!link.IsPublic)
                            Select(link.Selection);
                        else if (ChoosePublicPeer(link, selection?.PublicPeer, icon) is { } chosen)
                            Select(chosen);
                    };
                    networks.DropDownItems.Add(choice);
                }
            }
            catch (COMException)
            {
                networks.DropDownItems.Add("Windows network status unavailable").Enabled = false;
            }
            if (networks.DropDownItems.Count == 0)
                networks.DropDownItems.Add("Connect to eligible Wi-Fi").Enabled = false;
            if (selection is not null)
                networks.DropDownItems.Add("Forget selection", null, (_, _) => Select(null));
            menu.Items.Add(networks);
            menu.Items.Add("Configure selected Wi-Fi firewall…", null, async (_, _) => await FirewallSetup.ConfigureAsync(selection));

            var saved = ReadTrustState();
            var pair = menu.Items.Add("Pair phone", null, (_, _) => PairPhone());
            pair.Visible = saved.CanPair;
            pair.Enabled = host.Listening is not null && saved.CanPair;

            menu.Items.Add("Remove phone", null, (_, _) => RemovePhone()).Enabled = saved.Peer is not null || saved.Unavailable;
            menu.Items.Add(input.Paused ? "Resume" : "Pause", null, (_, _) =>
            {
                if (running != null) Stop(); else Start();
            });
            menu.Items.Add("Manual keyboard for current window", null, (_, _) =>
            {
                exclude = false;
                delayedAction.Start();
            });
            menu.Items.Add("Exclude current application", null, (_, _) =>
            {
                exclude = true;
                delayedAction.Start();
            });
            var excludedMenu = new ToolStripMenuItem("Excluded applications");
            foreach (var application in input.ExcludedApplications)
                excludedMenu.DropDownItems.Add("Allow " + application, null, (_, _) =>
                {
                    input.RemoveExclusion(application);
                    File.WriteAllText(exclusions, JsonSerializer.Serialize(input.ExcludedApplications));
                });
            menu.Items.Add(excludedMenu);
            using var startup = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            bool enabled = startup?.GetValue("KeyFlow") is string;
            menu.Items.Add(enabled ? "Disable startup" : "Enable startup", null, (_, _) =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                if (enabled) key.DeleteValue("KeyFlow", false);
                else key.SetValue("KeyFlow", "\"" + Environment.ProcessPath + "\"");
            });
            menu.Items.Add("Exit", null, (_, _) => Application.ExitThread());
            menu.Items.Insert(menu.Items.Count - 1, new ToolStripMenuItem("About / Check for updates…", null, (_, _) =>
            {
                using var dialog = new Updates.UpdateDialog(icon, automaticUpdates.Refresh);
                dialog.ShowDialog();
            }));
        };

        using var window = new DesktopWindow(icon, () =>
        {
            var saved = ReadTrustState();
            var peer = saved.Peer;
            WifiLink[] networks;
            try { networks = WindowsWifi.ListEligible().ToArray(); }
            catch (COMException) { networks = []; }
            return new DesktopState(running is null, host.Connected, saved.Unavailable || (peer is not null && !saved.CanPair),
                peer is not null || saved.Unavailable, saved.CanPair, peer?.PairedAt.AddDays(30),
                saved.Unavailable ? "Saved authorization could not be verified. Remove the saved phone explicitly to pair again."
                    : selection is null ? "Choose the Wi-Fi shared with your phone to get started." : host.Status,
                running is null ? null : host.Listening?.Address.ToString(), selection is not null, selection, networks,
                peer is null ? "Phone" : "ID " + peer.Pin[..12].ToUpperInvariant());
        }, PairPhone, RemovePhone, () => { if (running is null) Start(); else Stop(); }, chosen =>
        {
            if (chosen is null) Select(null);
            else if (!chosen.IsPublic) Select(chosen.Selection);
            else if (ChoosePublicPeer(chosen, selection?.PublicPeer, icon) is { } approved) Select(approved);
        }, async () => await FirewallSetup.ConfigureAsync(selection),
            () => menu.Show(Cursor.Position));
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, identityName + "-show");
        var showRequest = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) => dispatcher.BeginInvoke(() =>
        {
            window.Show(); window.WindowState = FormWindowState.Normal; window.Activate();
        }), null, Timeout.Infinite, false);
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) { window.Show(); window.WindowState = FormWindowState.Normal; window.Activate(); }
        };
        if (args is ["--start-paused"]) input.SetPaused(true); else Start();
        if (selection is null) window.Show();
        try
        {
            Application.Run();
        }
        finally
        {
            shutdown.Unregister(null);
            showRequest.Unregister(null);
            Stop();
        }
    }

    private static WifiSelection? ChoosePublicPeer(WifiLink link, string? existing, Icon icon)
    {
        using var dialog = new Form
        {
            Text = "KeyFlow on Public Wi-Fi", Icon = icon, ClientSize = new Size(420, 240),
            AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96, 96),
            StartPosition = FormStartPosition.CenterScreen, MinimizeBox = false
        };
        if (!SystemInformation.HighContrast)
        {
            dialog.BackColor = Color.FromArgb(237, 242, 252);
            dialog.ForeColor = Color.FromArgb(24, 31, 53);
        }
        using var explanation = new Label
        {
            Text = "Enter the phone's Wi-Fi IPv4 address. Use the same address in the scoped firewall rule.",
            AutoSize = true, Dock = DockStyle.Top, MaximumSize = new Size(365, 0)
        };
        using var address = new TextBox { Dock = DockStyle.Top, Text = existing ?? "", AccessibleName = "Phone Wi-Fi IPv4 address" };
        using var apply = new Button { Text = "Trust Wi-Fi", Dock = DockStyle.Top, AutoSize = true,
            DialogResult = DialogResult.OK, Enabled = link.SelectPublicPeer(address.Text) is not null };
        address.TextChanged += (_, _) => apply.Enabled = link.SelectPublicPeer(address.Text) is not null;
        var content = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(16) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.Controls.Add(explanation); content.Controls.Add(address); content.Controls.Add(apply);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(content); dialog.Controls.Add(scroll);
        dialog.AcceptButton = apply;
        return dialog.ShowDialog() == DialogResult.OK ? link.SelectPublicPeer(address.Text) : null;
    }

    private static WifiSelection? LoadSelection(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonSerializer.Deserialize<WifiSelection>(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null; // A corrupt preference requires a fresh explicit selection.
        }
    }

}
