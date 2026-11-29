namespace RemoteKeyboard.Windows;

/// <summary>OTP stays in the explicitly opened pairing window until its fixed deadline.</summary>
internal sealed class PairDialog : Form
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 250 };
    private readonly Label remaining = new() { Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleCenter };
    private readonly long deadline = Environment.TickCount64 + 120_000;
    public PairDialog(string address, string code, Func<bool> available)
    {
        Text = "Pair KeyFlow";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(400, 280);
        MinimumSize = new Size(300, 240);
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var content = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        content.Controls.Add(new Label { Text = "Enter this code in KeyFlow on your phone.", AutoSize = true });
        content.Controls.Add(new Label { Text = code, Font = new Font("Segoe UI", 30, FontStyle.Bold), AutoSize = true });
        content.Controls.Add(new Label { Text = $"Computer Wi-Fi IP: {address}", AutoSize = true });
        remaining.Dock = DockStyle.None;
        remaining.AutoSize = true;
        content.Controls.Add(remaining);
        scroll.Controls.Add(content);
        Controls.Add(scroll);
        timer.Tick += (_, _) =>
        {
            long seconds = Math.Max(0, (deadline - Environment.TickCount64) / 1000);
            remaining.Text = $"Expires in {seconds} seconds";
            if (seconds == 0 || !available()) Close();
        };
        timer.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
