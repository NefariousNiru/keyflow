using RemoteKeyboard.Windows;
using System.IO;
using RemoteKeyboard.Windows.Native;
using RemoteKeyboard.Windows.Network;
using RemoteKeyboard.Core.Pairing;

internal static class NativeLanEndpoint
{
    public static void Run(string directory, string phone)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(directory), "^keyflow-test-[0-9a-f]{16}$"))
            throw new ArgumentException("Dedicated test directory required.");
        var completion = new TaskCompletionSource();
        var ui = new Thread(() =>
        {
            try { RunWindow(directory, phone).GetAwaiter().GetResult(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        completion.Task.GetAwaiter().GetResult();
    }

    private static Task RunWindow(string directory, string phone)
    {
        var store = new WindowsTrustStore(directory);
        using var identity = store.LoadOrCreateIdentity();
        var pairing = new PairingWindow(TimeProvider.System);
        var trust = new DesktopTrust(store, pairing, TimeProvider.System);
        var link = WindowsWifi.ListEligible().Single(item => item.IsPublic);
        var selection = link.SelectPublicPeer(phone) ?? throw new InvalidOperationException("Phone must be on-link.");
        using var form = new Form { Text = "KeyFlow physical Wi-Fi synthetic input", TopMost = true };
        using var field = new TextBox { Dock = DockStyle.Top };
        form.Controls.Add(field);
        using var native = new WindowsInput(restrictedWindow: form.Handle);
        native.SessionStarted += () => form.BeginInvoke(() => { form.Activate(); field.Focus(); native.Refresh(); });
        var host = new LanHost(trust, pairing, identity, native, focusEvents: native.FocusEvents);
        using var stopped = new CancellationTokenSource(TimeSpan.FromSeconds(180));
        field.TextChanged += (_, _) =>
        {
            if (field.Text == "m2-synthetic") { Console.WriteLine("AUTHENTICATED_NATIVE"); field.Clear(); }
        };
        var running = host.RunAsync(selection, stopped.Token);
        form.Shown += async (_, _) =>
        {
            while (host.Listening is null && !stopped.IsCancellationRequested) await Task.Delay(100);
            if (host.Listening is null) { form.Close(); return; }
            Console.WriteLine($"ADDRESS {host.Listening.Address}");
            Console.WriteLine($"OTP {host.ArmPairing()}");
            form.Activate();
            field.Focus();
            native.Refresh();
            await Task.Run(() =>
            {
                while (Console.ReadLine() is { Length: > 0 } command)
                    if (command == "focus")
                        form.BeginInvoke(() => { form.Activate(); field.Focus(); native.Refresh(); });
            });
            form.Close();
        };
        Application.Run(form);
        stopped.Cancel();
        return running;
    }
}
