using RemoteKeyboard.Windows.Network;

namespace RemoteKeyboard.Windows;

/// <summary>Modeless, per-monitor-aware connection controls; closing returns to the tray.</summary>
public sealed class DesktopWindow : Form
{
    private readonly Label status = TextLine("", 16, true);
    private readonly Label guidance = TextLine("");
    private readonly Label device = TextLine("");
    private readonly Label address = TextLine("");
    private readonly Button copy = ActionButton("Copy IP address");
    private readonly Button pair = ActionButton("Pair a phone");
    private readonly Button remove = ActionButton("Remove phone");
    private readonly Button pause = ActionButton("Pause connection");
    private readonly ComboBox networks = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, AccessibleName = "Trusted Wi-Fi" };
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 1000 };
    private readonly Func<DesktopState> snapshot;
    private WifiLink[] links = [];
    private string? localAddress;

    public DesktopWindow(Icon icon, Func<DesktopState> snapshot, Action pairPhone, Action removePhone,
        Action togglePause, Action<WifiLink?> select, Action firewall, Action settings)
    {
        this.snapshot = snapshot;
        Text = "KeyFlow";
        Icon = icon;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(520, 650);
        MinimumSize = new Size(320, 300);
        StartPosition = FormStartPosition.CenterScreen;
        var content = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(24) };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(content);
        content.Layout += (_, _) =>
        {
            foreach (Control child in content.Controls)
                if (child is Label) child.MaximumSize = new Size(Math.Max(80, content.ClientSize.Width - content.Padding.Horizontal), 0);
        };
        Controls.Add(scroll);
        void Add(Control control) { content.Controls.Add(control); control.Margin = new Padding(0, 0, 0, 14); }
        void Actions(params Button[] buttons)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            foreach (var button in buttons) { button.Dock = DockStyle.None; row.Controls.Add(button); }
            Add(row);
        }
        Add(TextLine("KeyFlow", 26, true));
        Add(TextLine("Your phone. Your keyboard. Your local network."));
        Add(status); Add(guidance); Add(device);
        Actions(pair, pause, remove);
        pair.Click += (_, _) => pairPhone();
        remove.Click += (_, _) => removePhone();
        pause.Click += (_, _) => togglePause();
        Add(TextLine("Trusted Wi-Fi", 12, true));
        Add(networks);
        Add(TextLine("Choose the Wi-Fi shared with your phone. Public networks require approval for one phone IP. VPN policies still apply."));
        var choose = ActionButton("Use selected Wi-Fi");
        choose.Click += (_, _) => { if (networks.SelectedIndex >= 0 && networks.SelectedIndex < links.Length) select(links[networks.SelectedIndex]); };
        var forget = ActionButton("Forget trusted Wi-Fi");
        forget.Click += (_, _) => select(null);
        Actions(choose, forget);
        Add(address); Add(copy);
        copy.Click += (_, _) => { if (localAddress is not null) Clipboard.SetText(localAddress); };
        var configure = ActionButton("Configure Wi-Fi firewall…");
        configure.Click += (_, _) => firewall(); Add(configure);
        Add(TextLine("Firewall setup asks Windows for permission and limits access to the selected network."));
        var advanced = ActionButton("More controls…");
        advanced.Click += (_, _) => settings(); Add(advanced);
        Add(TextLine("Typing is available only while Windows is unlocked. KeyFlow cannot enter a Windows sign-in PIN."));
        if (!SystemInformation.HighContrast)
        {
            BackColor = Color.FromArgb(244, 247, 253);
            ForeColor = Color.FromArgb(27, 37, 60);
            pair.BackColor = Color.FromArgb(56, 86, 190);
            pair.ForeColor = Color.White;
            pair.FlatStyle = FlatStyle.Flat;
            pair.FlatAppearance.BorderSize = 0;
        }
        refresh.Tick += (_, _) => UpdateState();
        Shown += (_, _) => { UpdateState(); refresh.Start(); };
        VisibleChanged += (_, _) => { if (Visible) { UpdateState(); refresh.Start(); } else refresh.Stop(); };
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        UpdateState();
    }

    private void UpdateState()
    {
        var current = snapshot();
        status.Text = current.HasRecord && !current.CanPair && current.Expires is null ? "Authorization needs attention"
            : current.Paused ? "Connection paused" : current.Connected ? "Phone connected" : current.Paired ? "Waiting to reconnect" : "Set up your keyboard";
        guidance.Text = current.Detail;
        device.Text = current.Paired
            ? current.Expires is null ? "Pairing remains blocked until you explicitly remove the saved phone."
                : $"Authorized phone · {current.DeviceId}\nExpires {current.Expires:MMM d, yyyy HH:mm} UTC. Reconnect keeps this original expiry."
            : "1. Choose Wi-Fi.  2. Open KeyFlow on your phone.  3. Pair with the code shown here.";
        pair.Visible = !current.Paired;
        pair.Enabled = current.CanPair && current.Address is not null && !current.Paused;
        remove.Visible = current.HasRecord;
        localAddress = current.Address;
        address.Text = localAddress is null ? "Wi-Fi IP unavailable — select an eligible connected Wi-Fi network." : "Computer Wi-Fi IP: " + localAddress;
        copy.Enabled = localAddress is not null;
        pause.Text = current.Paused ? "Resume connection" : "Pause / disconnect";
        pause.Enabled = current.HasSelection;
        var available = current.Networks;
        if (!links.SequenceEqual(available))
        {
            links = available;
            networks.Items.Clear();
            foreach (var link in links) networks.Items.Add($"{link.Label} · {link.InterfaceName}{(link.IsPublic ? " · Public" : "")}");
            networks.SelectedIndex = Array.FindIndex(links, link => link.Selection.Profile == current.Selection?.Profile && link.Selection.Adapter == current.Selection.Adapter);
            if (networks.SelectedIndex < 0 && links.Length > 0) networks.SelectedIndex = 0;
        }
    }

    private static Label TextLine(string text, float size = 10, bool bold = false) => new()
    {
        Text = text, AutoSize = true, Dock = DockStyle.Top,
        Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular)
    };
    private static Button ActionButton(string text) => new()
    {
        Text = text, AutoSize = true, Dock = DockStyle.Top, MinimumSize = new Size(0, 38), Padding = new Padding(8, 4, 8, 4)
    };
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        FitWorkingArea();
    }
    protected override void OnLoad(EventArgs e) { base.OnLoad(e); FitWorkingArea(); }
    private void FitWorkingArea()
    {
        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
    }
    protected override void Dispose(bool disposing) { if (disposing) refresh.Dispose(); base.Dispose(disposing); }
}

public sealed record DesktopState(bool Paused, bool Connected, bool Paired, bool HasRecord, bool CanPair,
    DateTimeOffset? Expires, string Detail, string? Address, bool HasSelection, WifiSelection? Selection, WifiLink[] Networks,
    string DeviceId = "Phone");
