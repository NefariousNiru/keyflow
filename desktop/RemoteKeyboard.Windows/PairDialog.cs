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
        ClientSize = new Size(340, 170);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(new Label { Text = code, Font = new Font(Font.FontFamily, 30),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
        Controls.Add(new Label { Text = $"Enter this code on your phone. Desktop IP {address}",
            Dock = DockStyle.Top, Height = 40, TextAlign = ContentAlignment.MiddleCenter });
        Controls.Add(remaining);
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
