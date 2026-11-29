using System.IO;
using System.Security.Cryptography;
using System.Text;
using RemoteKeyboard.Windows;
using RemoteKeyboard.Core.Pairing;

internal static class StoragePrivacyChecks
{
    public static void Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "keyflow-storage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new WindowsTrustStore(directory);
            using var identity = store.LoadOrCreateIdentity();
            var now = DateTimeOffset.UtcNow;
            var peer = new TrustedPeer(new string('a', 64), now, now);
            store.Save(peer);
            if (store.Load() != peer) throw new InvalidOperationException("DPAPI round trip failed.");
            var names = Directory.GetFiles(directory).Select(Path.GetFileName).Order().ToArray();
            if (!names.SequenceEqual(["identity.bin", "peer.bin"]))
                throw new InvalidOperationException("Unexpected app storage.");
            var bytes = File.ReadAllBytes(Path.Combine(directory, "peer.bin"));
            if (Encoding.UTF8.GetString(bytes).Contains(peer.Pin, StringComparison.Ordinal))
                throw new InvalidOperationException("Peer pin persisted as plaintext.");
            bytes[^1] ^= 1;
            File.WriteAllBytes(Path.Combine(directory, "peer.bin"), bytes);
            try { store.Load(); throw new InvalidOperationException("Tampered DPAPI record accepted."); }
            catch (CryptographicException) { }
            store.Clear();
            if (store.Load() != null) throw new InvalidOperationException("Revocation retained peer.");
            Console.WriteLine("Protected storage allowlist, ciphertext, tamper rejection and revocation passed.");
        }
        finally
        {
            foreach (var name in new[] { "identity.bin", "peer.bin" })
            {
                var path = Path.Combine(directory, name);
                if (File.Exists(path)) File.Delete(path);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }
}
