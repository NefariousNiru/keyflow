using RemoteKeyboard.Core.Protocol;

namespace RemoteKeyboard.Windows.Native;

/// <summary>Windows virtual-key mapping, converted to target-layout scan codes at injection.</summary>
public static class KeyMapping
{
    public static ushort VirtualKey(CanonicalKey key)
    {
        if (key >= CanonicalKey.A && key <= CanonicalKey.Z) return (ushort)(0x41 + key - CanonicalKey.A);
        if (key >= CanonicalKey.Digit0 && key <= CanonicalKey.Digit9) return (ushort)(0x30 + key - CanonicalKey.Digit0);
        if (key >= CanonicalKey.F1 && key <= CanonicalKey.F12) return (ushort)(0x70 + key - CanonicalKey.F1);
        return key switch
        {
            CanonicalKey.Escape => 0x1B, CanonicalKey.Tab => 9, CanonicalKey.Enter => 13,
            CanonicalKey.Backspace => 8, CanonicalKey.Delete => 0x2E,
            CanonicalKey.Control => 0xA2, CanonicalKey.Alt => 0xA4, CanonicalKey.Shift => 0xA0, CanonicalKey.Win => 0x5B,
            CanonicalKey.Home => 0x24, CanonicalKey.End => 0x23, CanonicalKey.PageUp => 0x21,
            CanonicalKey.PageDown => 0x22, CanonicalKey.Left => 0x25, CanonicalKey.Right => 0x27,
            CanonicalKey.Up => 0x26, CanonicalKey.Down => 0x28, CanonicalKey.Space => 0x20,
            CanonicalKey.Minus => 0xBD, CanonicalKey.Equal => 0xBB, CanonicalKey.LeftBracket => 0xDB,
            CanonicalKey.RightBracket => 0xDD, CanonicalKey.Backslash => 0xDC, CanonicalKey.Semicolon => 0xBA,
            CanonicalKey.Apostrophe => 0xDE, CanonicalKey.Grave => 0xC0, CanonicalKey.Comma => 0xBC,
            CanonicalKey.Period => 0xBE, CanonicalKey.Slash => 0xBF,
            _ => throw new ArgumentOutOfRangeException(nameof(key))
        };
    }
}
