using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace RemoteKeyboard.Windows.Updates;

/// <summary>OS Authenticode policy plus a pinned publisher public key, independent of display names.</summary>
public static class WindowsPublisher
{
    public static bool Verify(string path, string publisherSpkiSha256) => Verify(path, publisherSpkiSha256, out _);

    public static bool Verify(string path, string publisherSpkiSha256, out string result)
    {
        result = "Publisher configuration or file attributes are invalid.";
        if (publisherSpkiSha256.Length != 64 || !publisherSpkiSha256.All(char.IsAsciiHexDigit)) return false;
        path = System.IO.Path.GetFullPath(path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
        var file = new FileInfo { Size = (uint)Marshal.SizeOf<FileInfo>(), Path = Marshal.StringToHGlobalUni(path) };
        nint pointer = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfo>());
        Marshal.StructureToPtr(file, pointer, false);
        var data = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), UiChoice = 2, Revocation = 1,
            UnionChoice = 1, File = pointer, StateAction = 1, Flags = 0x2000 };
        var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        try
        {
            int policy = WinVerifyTrust(new nint(-1), ref action, ref data);
            result = $"Windows trust policy: 0x{policy:X8}";
            if (policy != 0) return false;
            nint provider = WTHelperProvDataFromStateData(data.State);
            nint signerPointer = provider == 0 ? 0 : WTHelperGetProvSignerFromChain(provider, 0, false, 0);
            result = "Verified provider signer is unavailable.";
            if (signerPointer == 0) return false;
            var signer = Marshal.PtrToStructure<ProviderSigner>(signerPointer);
            if (signer.Count == 0 || signer.Chain == 0) return false;
            var first = Marshal.PtrToStructure<ProviderCertificate>(signer.Chain);
            if (first.Certificate == 0) return false;
            var context = Marshal.PtrToStructure<CertificateContext>(first.Certificate);
            if (context.Bytes == 0 || context.Length is 0 or > 131072) return false;
            var encoded = new byte[context.Length];
            Marshal.Copy(context.Bytes, encoded, 0, encoded.Length);
            using var certificate = X509CertificateLoader.LoadCertificate(encoded);
            var actual = SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo());
            bool matches = CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(publisherSpkiSha256));
            result = matches ? "Verified trusted publisher." : "Publisher public key does not match.";
            return matches;
        }
        catch (CryptographicException) { return false; }
        finally
        {
            if (data.State != 0) { data.StateAction = 2; _ = WinVerifyTrust(new nint(-1), ref action, ref data); }
            Marshal.FreeHGlobal(pointer);
            Marshal.FreeHGlobal(file.Path);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfo { public uint Size; public nint Path, Handle, KnownSubject; }
    // Read only the documented prefixes. The provider owns these structures until STATEACTION_CLOSE.
    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderSigner { public uint Size, TimeLow, TimeHigh, Count; public nint Chain; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCertificate { public uint Size; public nint Certificate; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CertificateContext { public uint Encoding; public nint Bytes; public uint Length; }
    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public nint Policy, Sip;
        public uint UiChoice, Revocation, UnionChoice;
        public nint File;
        public uint StateAction;
        public nint State, Url;
        public uint Flags, UiContext;
        public nint SignatureSettings;
    }
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(nint window, ref Guid action, ref TrustData data);
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern nint WTHelperProvDataFromStateData(nint state);
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern nint WTHelperGetProvSignerFromChain(nint provider, uint index,
        [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint counterIndex);
}
