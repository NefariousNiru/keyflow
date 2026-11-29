using System.Threading.Channels;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using RemoteKeyboard.Core;
using RemoteKeyboard.Core.Protocol;
using RemoteKeyboard.Core.Sessions;

namespace RemoteKeyboard.Windows.Native;

/// <summary>One bounded MTA worker owns UIA and native input. No values or window titles are requested.</summary>
public sealed class WindowsInput : IFocusSessionInput, IDisposable
{
    private readonly Channel<Action> work = Channel.CreateBounded<Action>(new BoundedChannelOptions(32)
    {
        SingleReader = true, FullMode = BoundedChannelFullMode.Wait
    });
    private readonly Channel<bool> focus = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });
    private readonly Thread worker;
    private readonly object gate = new();
    private readonly HashSet<CanonicalKey> owned = [];
    private readonly Dictionary<CanonicalKey, DesktopNative.Input> releases = [];
    private readonly HashSet<string> excluded;
    private readonly nint restrictedWindow;
    private AutomationElement? target;
    private nint window;
    private long revision, boundRevision, generation;
    private volatile bool paused, locked, disposed;
    private bool manual;
    private long manualUntil;
    private long lastRefresh;
    private int refreshPending;
    private readonly AutomationFocusChangedEventHandler focusHandler;
    private readonly System.Threading.Timer expiry;

    /// <summary>A nonzero restrictedWindow confines synthetic integration fixtures to their own window.</summary>
    public WindowsInput(IEnumerable<string>? excludedApplications = null, nint restrictedWindow = 0)
    {
        this.restrictedWindow = restrictedWindow;
        excluded = new(excludedApplications ?? [], StringComparer.OrdinalIgnoreCase);
        focusHandler = (_, _) => Refresh();
        expiry = new(_ => Refresh(), null, Timeout.Infinite, Timeout.Infinite);
        worker = new Thread(Run) { IsBackground = true, Name = "KeyFlow UIA" };
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        SystemEvents.SessionSwitch += SessionChanged;
    }

    public ChannelReader<bool> FocusEvents => focus.Reader;
    public bool Paused => paused;
    /// <summary>Allows the dedicated test fixture to restore its target before fresh focus inspection.</summary>
    public event Action? SessionStarted;
    public void BeginSession()
    {
        SessionStarted?.Invoke();
        Refresh();
    }

    private void Run()
    {
        try
        {
            Automation.AddAutomationFocusChangedEventHandler(focusHandler);
            Inspect(false);
            while (work.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
                while (work.Reader.TryRead(out var action)) action();
        }
        catch (Exception error) when (error is COMException or ElementNotAvailableException or InvalidOperationException)
        {
            Invalidate();
        }
        finally
        {
            Automation.RemoveAutomationFocusChangedEventHandler(focusHandler);
            ReleaseKeys([]);
        }
    }

    /// <summary>Invalidates input immediately and coalesces asynchronous metadata inspection.</summary>
    public void Refresh()
    {
        Invalidate();
        if (disposed || Interlocked.Exchange(ref refreshPending, 1) != 0) return;
        if (!work.Writer.TryWrite(() =>
        {
            Interlocked.Exchange(ref refreshPending, 0);
            // Coalesce duplicate focus notifications and clicks without retaining coordinates.
            if (Environment.TickCount64 - lastRefresh < 60) Thread.Sleep(60);
            lastRefresh = Environment.TickCount64;
            Inspect(false);
        })) Interlocked.Exchange(ref refreshPending, 0);
    }

    public void SetPaused(bool value) { paused = value; Refresh(); }

    /// <summary>Arms the currently foreground target for at most one minute, including password controls.</summary>
    public void ArmManual()
    {
        Invalidate();
        work.Writer.TryWrite(() => Inspect(true));
    }

    public void ExcludeCurrent()
    {
        var foreground = DesktopNative.GetForegroundWindow();
        DesktopNative.GetWindowThreadProcessId(foreground, out var pid);
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)pid);
            lock (gate) excluded.Add(process.ProcessName);
        }
        catch (ArgumentException) { return; }
        Refresh();
    }

    public string[] ExcludedApplications { get { lock (gate) return excluded.ToArray(); } }
    public void RemoveExclusion(string application)
    {
        lock (gate) excluded.Remove(application);
        Refresh();
    }

    private void Inspect(bool arm)
    {
        if (disposed || paused || locked || !DesktopNative.Interactive()) return;
        try
        {
            var foreground = DesktopNative.GetForegroundWindow();
            var element = AutomationElement.FocusedElement;
            if (foreground == 0 || (restrictedWindow != 0 && foreground != restrictedWindow) ||
                element is null || !element.Current.IsEnabled) return;
            DesktopNative.GetWindowThreadProcessId(foreground, out var pid);
            using var process = System.Diagnostics.Process.GetProcessById((int)pid);
            lock (gate) if (excluded.Contains(process.ProcessName)) return;
            var editable = element.Current.ControlType == ControlType.Edit ||
                element.Current.ControlType == ControlType.Document;
            bool readOnly = true;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern))
                readOnly = ((ValuePattern)pattern).Current.IsReadOnly;
            else if (element.TryGetCurrentPattern(TextPattern.Pattern, out var text))
                readOnly = !Equals(((TextPattern)text).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), false);
            var metadata = new FocusMetadata(editable, element.Current.IsEnabled, readOnly, element.Current.IsPassword);
            if (!arm && !metadata.AllowsAutomaticActivation) return;
            lock (gate)
            {
                if (disposed || paused || locked || DesktopNative.GetForegroundWindow() != foreground) return;
                target = element;
                window = foreground;
                manual = arm;
                manualUntil = Environment.TickCount64 + 60_000;
                if (arm) expiry.Change(60_000, Timeout.Infinite);
            }
            focus.Writer.TryWrite(true);
        }
        catch (Exception error) when (error is COMException or ElementNotAvailableException or InvalidOperationException or ArgumentException)
        {
            Invalidate();
        }
    }

    private void Invalidate()
    {
        lock (gate)
        {
            revision++;
            target = null;
            manual = false;
            ReleaseKeys([]);
        }
        focus.Writer.TryWrite(false);
    }

    public void BindFocus(long next, bool active)
    {
        lock (gate)
        {
            generation = next;
            boundRevision = active && target != null ? revision : -1;
        }
    }

    private bool Valid(long requested)
    {
        if (disposed || paused || locked || requested != generation || boundRevision != revision ||
            target is null || DesktopNative.GetForegroundWindow() != window || !DesktopNative.Interactive() ||
            (manual && Environment.TickCount64 >= manualUntil)) return false;
        var expected = target;
        var current = AutomationElement.FocusedElement;
        if (expected is null || current is null || !Automation.Compare(expected, current) || !current.Current.IsEnabled) return false;
        if (manual) return true;
        if (current.Current.IsPassword) return false;
        if (current.TryGetCurrentPattern(ValuePattern.Pattern, out var value))
            return !((ValuePattern)value).Current.IsReadOnly;
        return current.TryGetCurrentPattern(TextPattern.Pattern, out var text) &&
            Equals(((TextPattern)text).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), false);
    }

    private bool Execute(long requested, Func<bool> action)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = Environment.TickCount64 + 250;
        if (!work.Writer.TryWrite(() =>
        {
            bool result = false;
            try
            {
                bool valid = Environment.TickCount64 < deadline && Valid(requested);
                lock (gate)
                    result = valid && Environment.TickCount64 < deadline && boundRevision == revision &&
                        requested == generation && !paused && !locked && action();
            }
            catch (Exception error) when (error is COMException or ElementNotAvailableException or InvalidOperationException or ArgumentException) { Invalidate(); }
            completion.TrySetResult(result);
        })) { Invalidate(); return false; }
        if (completion.Task.Wait(300)) return completion.Task.Result;
        Invalidate();
        return false;
    }

    public bool TryKey(long requested, CanonicalKey key, bool down) => Execute(requested, () =>
    {
        var vk = KeyMapping.VirtualKey(key);
        if (!down && !owned.Contains(key)) return true;
        if (!down)
        {
            if (!DesktopNative.Emit([releases[key]])) return false;
            owned.Remove(key);
            releases.Remove(key);
            return true;
        }
        if (down && !owned.Contains(key) && (DesktopNative.GetAsyncKeyState(vk) & 0x8000) != 0) return false;
        var thread = DesktopNative.GetWindowThreadProcessId(window, out _);
        uint scan = DesktopNative.MapVirtualKeyEx(vk, 4, DesktopNative.GetKeyboardLayout(thread));
        if (scan == 0) return false;
        var input = new DesktopNative.Input { Type = 1, Scan = (ushort)(scan & 255),
            Flags = 8u | ((scan & 0xFF00) == 0xE000 ? 1u : 0u) | (down ? 0u : 2u) };
        if (!DesktopNative.Emit([input])) { Invalidate(); return false; }
        owned.Add(key);
        input.Flags |= 2;
        releases[key] = input;
        return true;
    });

    public bool TryText(long requested, string text) => Execute(requested, () =>
    {
        if (text.Length > 1024 || owned.Count != 0) return false;
        foreach (char code in text)
        {
            if (DesktopNative.GetForegroundWindow() != window || !DesktopNative.Interactive()) return false;
            if (!DesktopNative.Emit([
                new() { Type = 1, Scan = code, Flags = 4 },
                new() { Type = 1, Scan = code, Flags = 6 }])) { Invalidate(); return false; }
        }
        return true;
    });

    public void ReleaseKeys(IReadOnlyList<CanonicalKey> keys)
    {
        lock (gate)
        {
            // Native ownership is stricter than the protocol list after a failed or partial operation.
            if (DesktopNative.Interactive())
            {
                foreach (var key in releases.Keys.ToArray())
                {
                    if (!DesktopNative.Emit([releases[key]])) continue;
                    owned.Remove(key);
                    releases.Remove(key);
                }
            }
        }
    }

    private void SessionChanged(object sender, SessionSwitchEventArgs args)
    {
        if (args.Reason == SessionSwitchReason.SessionUnlock) locked = false;
        else if (args.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff or
            SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) locked = true;
        Refresh();
    }

    public void Dispose()
    {
        disposed = true;
        expiry.Dispose();
        SystemEvents.SessionSwitch -= SessionChanged;
        Invalidate();
        work.Writer.TryComplete();
        worker.Join(500);
        focus.Writer.TryComplete();
    }
}
