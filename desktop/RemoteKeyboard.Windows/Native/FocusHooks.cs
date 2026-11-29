using System.Runtime.InteropServices;

namespace RemoteKeyboard.Windows.Native;

/// <summary>Message-loop hooks retain no mouse coordinates, text or event history.</summary>
internal sealed class FocusHooks : IDisposable
{
    private readonly WinEvent foreground;
    private readonly MouseEvent mouse;
    private readonly nint foregroundHook, mouseHook;
    public FocusHooks(Action changed)
    {
        foreground = (_, _, _, _, _, _, _) => changed();
        mouse = (code, message, data) =>
        {
            if (code >= 0 && message == 0x0202) changed();
            return CallNextHookEx(0, code, message, data);
        };
        foregroundHook = SetWinEventHook(3, 3, 0, foreground, 0, 0, 0);
        mouseHook = SetWindowsHookEx(14, mouse, 0, 0);
        if (foregroundHook == 0 || mouseHook == 0)
        {
            Dispose();
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }
    public void Dispose()
    {
        if (foregroundHook != 0) UnhookWinEvent(foregroundHook);
        if (mouseHook != 0) UnhookWindowsHookEx(mouseHook);
    }
    private delegate void WinEvent(nint hook, uint kind, nint window, int obj, int child, uint thread, uint time);
    private delegate nint MouseEvent(int code, nint message, nint data);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEvent callback, uint pid, uint thread, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookEx(int kind, MouseEvent callback, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
}
