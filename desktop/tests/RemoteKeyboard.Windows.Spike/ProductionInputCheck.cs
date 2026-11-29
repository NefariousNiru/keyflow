using RemoteKeyboard.Windows.Native;
using RemoteKeyboard.Core.Protocol;

internal static class ProductionInputCheck
{
    public static void Run()
    {
        foreach (var key in Enum.GetValues<CanonicalKey>())
            if (KeyMapping.VirtualKey(key) == 0) throw new InvalidOperationException("Unmapped canonical key.");
        var completion = new TaskCompletionSource();
        var ui = new Thread(() => RunForm(completion));
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        completion.Task.GetAwaiter().GetResult();
        Console.WriteLine("Production UIA and SendInput passed Unicode, key mapping, password suppression, pause and stale-target rejection.");
    }

    private static void RunForm(TaskCompletionSource completion)
    {
        using var form = new Form { Text = "KeyFlow M4 synthetic input", Width = 500, TopMost = true };
        using var text = new TextBox { Dock = DockStyle.Top };
        using var password = new TextBox { Dock = DockStyle.Bottom, UseSystemPasswordChar = true };
        form.Controls.AddRange([text, password]);
        using var native = new WindowsInput(restrictedWindow: form.Handle);
        form.Shown += async (_, _) =>
        {
            try
            {
                form.Activate();
                text.Focus();
                native.Refresh();
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                while (!await native.FocusEvents.ReadAsync(deadline.Token)) { }
                await Task.Delay(500);
                bool active = true;
                while (native.FocusEvents.TryRead(out var next)) active = next;
                if (!active) throw new InvalidOperationException("Synthetic focus was invalidated.");
                native.BindFocus(2, true);
                bool sent = await Task.Run(() => native.TryText(2, "M4\u00E9\U0001F642"));
                await Task.Delay(100);
                if (!sent || text.Text != "M4\u00E9\U0001F642") throw new InvalidOperationException($"Native Unicode injection failed (accepted={sent}, length={text.TextLength}).");
                if (!await Task.Run(() => native.TryKey(2, CanonicalKey.Backspace, true) &&
                    native.TryKey(2, CanonicalKey.Backspace, false)))
                    throw new InvalidOperationException("Native scan-code injection failed.");
                var samples = new List<double>();
                for (int index = 0; index < 100; index++)
                {
                    var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    EventHandler received = (_, _) => arrived.TrySetResult();
                    text.TextChanged += received;
                    try
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        if (!await Task.Run(() => native.TryText(2, "x")))
                            throw new InvalidOperationException("Latency fixture lost its authorized target.");
                        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(2));
                        samples.Add(watch.Elapsed.TotalMilliseconds);
                    }
                    finally { text.TextChanged -= received; }
                }
                samples.Sort();
                Console.WriteLine($"Native adapter to observed input: n=100 p50={samples[49]:F2}ms p95={samples[94]:F2}ms.");
                if (!await Task.Run(() => native.TryKey(2, CanonicalKey.Control, true)))
                    throw new InvalidOperationException("Synthetic modifier press failed.");
                native.SetPaused(true);
                if ((GetAsyncKeyState(0xA2) & 0x8000) != 0)
                    throw new InvalidOperationException("Pause left a session modifier held.");
                if (await Task.Run(() => native.TryText(2, "blocked"))) throw new InvalidOperationException("Paused input accepted.");
                native.SetPaused(false);
                password.Focus();
                native.Refresh();
                await Task.Delay(200);
                if (await Task.Run(() => native.TryText(2, "blocked"))) throw new InvalidOperationException("Password/stale input accepted.");
                native.BindFocus(3, true);
                if (await Task.Run(() => native.TryText(3, "blocked"))) throw new InvalidOperationException("Automatic password activation accepted.");
                completion.SetResult();
            }
            catch (Exception error) { completion.SetException(error); }
            finally { form.Close(); }
        };
        Application.Run(form);
        if (!completion.Task.IsCompleted) completion.SetException(new InvalidOperationException("Test window closed early."));
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
