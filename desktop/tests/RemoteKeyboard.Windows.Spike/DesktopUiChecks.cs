using System.Drawing;
using System.Net;
using RemoteKeyboard.Windows;
using RemoteKeyboard.Windows.Network;

internal static class DesktopUiChecks
{
    public static void Run()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                var selection = new WifiSelection(Guid.NewGuid(), Guid.NewGuid());
                var link = new WifiLink(selection, new string('W', 100), "Wi-Fi", 1, IPAddress.Parse("192.168.1.10"), 24, IPAddress.Parse("192.168.1.1"), false);
                foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f, 2.5f, 3f })
                {
                    foreach (bool paired in new[] { false, true })
                    {
                        using var form = new DesktopWindow(SystemIcons.Application,
                            () => new(false, paired, paired, paired, !paired, DateTimeOffset.UtcNow.AddDays(30),
                                "Trusted Wi-Fi ready", "192.168.1.10", true, selection, [link]),
                            () => { }, () => { }, () => { }, _ => { }, () => { }, () => { });
                        form.Scale(new SizeF(scale, scale));
                        form.MinimumSize = new Size(280, 200);
                        form.ClientSize = new Size(480, 400);
                        form.Show(); Application.DoEvents();
                        if (scale == 1f && !paired)
                        {
                            System.IO.Directory.CreateDirectory("artifacts/v002-m1-ui");
                            using var image = new Bitmap(form.Width, form.Height);
                            form.DrawToBitmap(image, form.ClientRectangle with { Size = form.Size });
                            image.Save("artifacts/v002-m1-ui/desktop-small.png");
                        }
                        var all = Descendants(form).ToArray();
                        if (all.OfType<Button>().Single(b => b.Text == "Pair a phone").Visible == paired)
                            throw new InvalidOperationException("Pair action did not match authorization.");
                        foreach (var label in all.OfType<Label>())
                            if (label.Width > 440 || label.Height < label.GetPreferredSize(new Size(label.Width, 0)).Height)
                                throw new InvalidOperationException($"Clipped desktop label at {scale * 100}%: {label.Text}, bounds {label.Bounds}, preferred {label.GetPreferredSize(new Size(label.Width, 0))}.");
                        if (!all.OfType<Panel>().Any(p => p.AutoScroll && p.VerticalScroll.Visible))
                            throw new InvalidOperationException("Small-window actions are not scrollable.");
                        form.Hide();
                    }
                }
                DesktopState state = new(false, true, true, true, false, DateTimeOffset.UtcNow.AddDays(30),
                    "Connected", "192.168.1.10", true, selection, [link]);
                using (var live = new DesktopWindow(SystemIcons.Application, () => state,
                    () => throw new InvalidOperationException("Paired action was invoked."),
                    () => state = state with { Paired = false, HasRecord = false, CanPair = true },
                    () => state = state with { Paused = true, Connected = false, Address = null },
                    _ => { }, () => { }, () => { }))
                {
                    live.Show(); Application.DoEvents();
                    Descendants(live).OfType<Button>().Single(b => b.Text == "Pause / disconnect").PerformClick();
                    live.Hide(); live.Show(); Application.DoEvents();
                    if (Descendants(live).OfType<Button>().Single(b => b.Text == "Copy IP address").Enabled)
                        throw new InvalidOperationException("Stale listener IP remained available after pause.");
                    Descendants(live).OfType<Button>().Single(b => b.Text == "Remove phone").PerformClick();
                    live.Hide(); live.Show(); Application.DoEvents();
                    if (!Descendants(live).OfType<Button>().Single(b => b.Text == "Pair a phone").Visible)
                        throw new InvalidOperationException("Explicit removal did not restore pairing.");
                    live.Close();
                    if (live.IsDisposed || live.Visible) throw new InvalidOperationException("Close did not return to tray.");
                }
                var dialogType = typeof(DesktopWindow).Assembly.GetType("RemoteKeyboard.Windows.PairDialog")!;
                foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f, 2.5f, 3f })
                {
                    using var dialog = (Form)Activator.CreateInstance(dialogType, "192.168.100.100", "123456", (Func<bool>)(() => true))!;
                    dialog.Scale(new SizeF(scale, scale));
                    dialog.MinimumSize = new Size(280, 200);
                    dialog.ClientSize = new Size(480, 320);
                    dialog.Show(); Application.DoEvents();
                    var code = Descendants(dialog).OfType<Label>().Single(l => l.Text == "123456");
                    if (code.Size.Width < code.PreferredSize.Width || code.Size.Height < code.PreferredSize.Height)
                        throw new InvalidOperationException("Pairing code clipped.");
                    dialog.Close();
                }
                Console.WriteLine("Passed paired/unpaired desktop layout at six synthetic scales and small-window scrolling.");
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw new InvalidOperationException("Desktop UI validation failed.", failure);
    }
    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
