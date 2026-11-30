using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using RemoteKeyboard.Core.Updates;
using RemoteKeyboard.Windows.Updates;

internal static class WindowsUpdateChecks
{
    public static async Task RunAsync(string? publicCertificate, string? signedBinary = null, string? installerFixture = null)
    {
        string directory = Path.GetFullPath(Path.Combine("artifacts", "update-test-" + Guid.NewGuid().ToString("N")));
        var candidate = Candidate(new Version(0, 0, 3, 0), 3);
        var bytes = new byte[] { 1, 2, 3 };
        using var key = RSA.Create(3072);
        byte[] verificationKey = key.ExportSubjectPublicKeyInfo();
        Directory.CreateDirectory(directory);
        try
        {
            string stale = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".exe");
            string recent = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".exe");
            string unrelated = Path.Combine(directory, "keep.exe");
            File.WriteAllBytes(stale, bytes); File.WriteAllBytes(recent, bytes); File.WriteAllBytes(unrelated, bytes);
            File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddDays(-2));
            File.SetLastWriteTimeUtc(unrelated, DateTime.UtcNow.AddDays(-2));
            UpdateDownload.CleanCache(directory);
            if (File.Exists(stale) || !File.Exists(recent) || !File.Exists(unrelated))
                throw new InvalidOperationException("Cache cleanup did not preserve recent and unrelated files.");
            File.Delete(recent); File.Delete(unrelated);
            foreach (string mode in new[] { "tamper", "signature", "checksum", "invalid-exe" })
            {
                using var client = new UpdateDownload(Handler(candidate, bytes, key, mode), directory, verificationKey);
                await Reject(async () => { using var unused = await client.DownloadAsync(candidate, "", default); });
                RequireEmpty(directory);
            }
            var redirect = new Fake(_ => new(HttpStatusCode.Found) { Headers = { Location = new Uri("https://evil.example/setup.exe") } });
            using (var client = new UpdateDownload(redirect, directory, verificationKey))
            {
                await Reject(async () => { using var unused = await client.DownloadAsync(candidate, "", default); });
                if (redirect.Calls != 1) throw new InvalidOperationException("A foreign redirect was followed.");
            }
            var untouched = new Fake(_ => throw new InvalidOperationException("An ineligible update used the network."));
            using (var client = new UpdateDownload(untouched, directory, verificationKey))
                await Reject(async () => { using var unused = await client.DownloadAsync(Candidate(new Version(0, 0, 1, 0), 3), "", default); });
            using (var wrongKey = RSA.Create(3072))
            using (var client = new UpdateDownload(Handler(candidate, bytes, key, "valid"), directory, wrongKey.ExportSubjectPublicKeyInfo()))
                await Reject(async () => { using var unused = await client.DownloadAsync(candidate, "", default); });
            if (UpdateDownload.IsAllowedAssetAddress(new("https://github.com.evil.example/file")) ||
                UpdateDownload.IsAllowedAssetAddress(new("http://objects.githubusercontent.com/file")) ||
                UpdateDownload.IsAllowedAssetAddress(new("https://github.com/other/repo/releases/download/v1/setup.exe")))
                throw new InvalidOperationException("Unapproved asset host accepted.");
            if (publicCertificate is not null)
            {
                using var certificate = X509CertificateLoader.LoadCertificateFromFile(publicCertificate);
                string pin = Convert.ToHexStringLower(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo()));
                string system = signedBinary ?? throw new ArgumentException("Select an embedded signed test binary.");
                if (!WindowsPublisher.Verify(system, pin, out string result) || WindowsPublisher.Verify(system, new string('0', 64)))
                    throw new InvalidOperationException("Optional OS publisher verification failed: " + result);
                Console.WriteLine("Optional Authenticode accepted a genuinely trusted embedded signer and rejected another key.");
            }
            if (installerFixture is not null)
            {
                bytes = File.ReadAllBytes(installerFixture);
                candidate = Candidate(new Version(0, 0, 2, 0), bytes.Length);
                using var client = new UpdateDownload(Handler(candidate, bytes, key, "valid"), directory, verificationKey, new Version(0, 0, 1, 0));
                string path;
                using (var verified = await client.DownloadAsync(candidate, "", default))
                {
                    path = verified.Path;
                    if (!File.ReadAllText(path + ":Zone.Identifier").Contains("ZoneId=3", StringComparison.Ordinal))
                        throw new InvalidOperationException("Windows Internet-zone protection was not retained.");
                    try { using var write = File.Open(path, FileMode.Open, FileAccess.Write); throw new InvalidOperationException("Verified installer could be replaced."); }
                    catch (IOException) { }
                }
                if (File.Exists(path)) throw new InvalidOperationException("Unused verified installer was not cleaned up.");
                Console.WriteLine("Actual unsigned installer passed authenticated project metadata/hash/version checks and remained locked against replacement, with Mark of the Web retained.");
            }
            Console.WriteLine("Update signature substitution, tamper, checksum, redirect, downgrade and staging cleanup checks passed.");
        }
        finally { if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory); }
    }
    private static ReleaseUpdate Candidate(Version version, long size)
    {
        var root = new Uri($"https://github.com/NefariousNiru/keyflow/releases/download/v{version.ToString(3)}/");
        return new(version, new(root, $"KeyFlow-{version.ToString(3)}-windows-x64-setup.exe"), new(root, "SHA256SUMS.txt"), size);
    }
    private static Fake Handler(ReleaseUpdate update, byte[] bytes, RSA key, string mode)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, version = update.Version.ToString(3),
            artifacts = new[] { new { name = update.FileName, size = update.Size, sha256 = hash } } });
        byte[] signature = key.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        if (mode == "signature") signature[0] ^= 1;
        string sums = (mode == "checksum" ? new string('0', 64) : hash) + "  " + update.FileName + "\n";
        return new Fake(request => new(HttpStatusCode.OK) { Content = request.RequestUri!.AbsolutePath.EndsWith("release-manifest.json", StringComparison.Ordinal)
            ? new ByteArrayContent(manifest) : request.RequestUri.AbsolutePath.EndsWith(".sig", StringComparison.Ordinal)
                ? new ByteArrayContent(signature) : request.RequestUri.AbsolutePath.EndsWith(".txt", StringComparison.Ordinal)
                    ? new StringContent(sums) : new ByteArrayContent(mode == "tamper" ? new byte[] { 3, 2, 1 } : bytes) });
    }
    private static async Task Reject(Func<Task> action)
    {
        try { await action(); throw new InvalidOperationException("An unauthenticated or ineligible update was accepted."); }
        catch (InvalidDataException) { }
    }
    private static void RequireEmpty(string directory)
    { if (Directory.GetFiles(directory).Length != 0) throw new InvalidOperationException("Rejected update retained a staged file."); }
    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        { Calls++; cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(respond(request)); }
    }
}
