using System.IO;
using System.Net.Http;
using System.Reflection;

namespace RemoteKeyboard.Windows.Updates;

/// <summary>No automatic background checks or execution; every download/install is a user action.</summary>
internal sealed class UpdateDialog : Form
{
    private readonly CancellationTokenSource stopped = new();
    private readonly UpdateDownload download = new();
    private readonly Label status = new() { Text = "Check official GitHub Releases for an update.", AutoSize = true, Dock = DockStyle.Top, MaximumSize = new Size(430, 0) };
    private readonly Button check = new() { Text = "Check for updates", AutoSize = true, Dock = DockStyle.Top };
    private bool busy;

    public UpdateDialog(Icon icon, Action? preferencesChanged = null)
    {
        Text = "KeyFlow updates"; Icon = icon;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(480, 260);
        StartPosition = FormStartPosition.CenterScreen;
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(20) };
        var version = typeof(UpdateDialog).Assembly.GetName().Version!;
        content.Controls.Add(new Label { Text = "KeyFlow " + version.ToString(3), AutoSize = true, Font = new Font("Segoe UI", 16, FontStyle.Bold) });
        content.Controls.Add(new Label { Text = "Apache License 2.0", AutoSize = true });
        content.Controls.Add(status);
        content.Controls.Add(new Label { Text = "This action contacts GitHub. No device identities or typing data are sent.", AutoSize = true, MaximumSize = new Size(430, 0) });
        var automatic = new CheckBox { Text = "Automatic authenticated updates (opt-in)", Checked = UpdateSettings.Automatic, AutoSize = true };
        content.Controls.Add(automatic);
        content.Controls.Add(new Label { Text = "Checks daily. Installs when paused or disconnected; Windows may require SmartScreen approval.", AutoSize = true, MaximumSize = new Size(430, 0) });
        automatic.CheckedChanged += (_, _) =>
        {
            try { UpdateSettings.Automatic = automatic.Checked; preferencesChanged?.Invoke(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { status.Text = "The update preference could not be saved; the previous setting is retained."; automatic.Checked = UpdateSettings.Automatic; }
        };
        content.Controls.Add(check); Controls.Add(content);
        check.Click += async (_, _) =>
        {
            if (busy) return;
            if (!await UpdateCoordination.Gate.WaitAsync(0)) { status.Text = "An update operation is already running."; return; }
            busy = true; check.Enabled = false;
            var cancellation = stopped.Token;
            try
            {
                status.Text = "Checking official releases…";
                var update = await download.CheckAsync(version, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (update is null) { status.Text = "No newer stable release is available."; return; }
                var publisher = typeof(UpdateDialog).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .SingleOrDefault(value => value.Key == "KeyFlowPublisherSpkiSha256")?.Value ?? "";
                if (MessageBox.Show(this, $"Download and verify KeyFlow {update.Version.ToString(3)}?", "KeyFlow update", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                status.Text = "Downloading and verifying the pinned project signature and SHA-256…";
                using var installer = await download.DownloadAsync(update, publisher, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (MessageBox.Show(this, "The installer passed project-signature and integrity verification. Windows binaries are unsigned and may trigger SmartScreen. Open setup? Your settings and original pairing expiry are retained.",
                    "Verified KeyFlow update", MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    using var process = installer.Start();
                    status.Text = "Setup is open. Follow its prompts to upgrade.";
                }
            }
            catch (OperationCanceledException) { if (!IsDisposed) status.Text = "Update check canceled or timed out."; }
            catch (Exception error) when (error is IOException or HttpRequestException or System.Security.Cryptography.CryptographicException or System.ComponentModel.Win32Exception)
            {
                if (!IsDisposed) status.Text = "Update unavailable or verification failed. No unverified installer was started.";
            }
            finally { UpdateCoordination.Gate.Release(); busy = false; if (!IsDisposed) check.Enabled = true; }
        };
        FormClosing += (_, _) => stopped.Cancel();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { stopped.Cancel(); download.Dispose(); stopped.Dispose(); }
        base.Dispose(disposing);
    }
}
