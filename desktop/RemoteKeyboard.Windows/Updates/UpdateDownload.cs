using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using RemoteKeyboard.Core.Updates;

namespace RemoteKeyboard.Windows.Updates;

/// <summary>User-initiated, bounded official-release downloads. No device or input data enters requests.</summary>
public sealed class UpdateDownload : IDisposable
{
    private readonly HttpClient http;
    private readonly string stagingDirectory;
    private readonly byte[] verificationKey;
    private readonly Version currentVersion;
    public UpdateDownload(HttpMessageHandler? handler = null, string? stagingDirectory = null, byte[]? verificationKey = null, Version? currentVersion = null)
    {
        http = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromMinutes(5) };
        this.stagingDirectory = stagingDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Keyflow", "Updates");
        this.verificationKey = verificationKey?.ToArray() ?? LoadVerificationKey();
        this.currentVersion = currentVersion ?? typeof(UpdateDownload).Assembly.GetName().Version!;
        CleanCache(this.stagingDirectory);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KeyFlow/" + typeof(UpdateDownload).Assembly.GetName().Version);
    }

    /// <summary>Remove only old app-named setup files; active installers and unrelated files are retained.</summary>
    public static void CleanCache(string directory)
    {
        try
        {
            if (!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return;
            foreach (var path in Directory.EnumerateFiles(directory, "*.exe").Take(64))
            {
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _) ||
                    (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                    File.GetLastWriteTimeUtc(path) > DateTime.UtcNow.AddDays(-1)) continue;
                try { File.Delete(path); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* An active setup can retain its file until the next check. */ }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* Cache maintenance must not prevent authenticated updates. */ }
    }

    public async Task<ReleaseUpdate?> CheckAsync(Version current, CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        cancellation = deadline.Token;
        using var response = await http.GetAsync($"https://api.github.com/repos/{ReleaseUpdate.Repository}/releases/latest",
            HttpCompletionOption.ResponseHeadersRead, cancellation);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return ReleaseUpdate.Parse(await ReadBoundedAsync(response, 256 * 1024, cancellation), current);
    }

    public async Task<VerifiedInstaller> DownloadAsync(ReleaseUpdate update, string publisherPin,
        CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        cancellation = deadline.Token;
        update.RequireNewerThan(currentVersion);
        byte[] hash = await AuthenticateAsync(update, cancellation);
        var directory = stagingDirectory;
        Directory.CreateDirectory(directory);
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Update directory cannot be a link.");
        var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            using (var response = await GetAssetAsync(update.Installer, cancellation))
            {
                if (response.Content.Headers.ContentLength is { } length && length != update.Size)
                    throw new InvalidDataException("Installer length does not match release metadata.");
                await using var source = await response.Content.ReadAsStreamAsync(cancellation);
                await using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
                var buffer = new byte[65536];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellation)) != 0)
                {
                    total += read;
                    if (total > update.Size || total > ReleaseUpdate.MaximumInstallerBytes)
                        throw new InvalidDataException("Installer exceeds its declared length.");
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellation);
                }
                if (total != update.Size) throw new InvalidDataException("Installer length verification failed.");
            }
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + update.Installer.AbsoluteUri + "\r\n", Encoding.ASCII);
            var verified = await Task.Run(() => VerifiedInstaller.Open(path, publisherPin, hash, update.Version), cancellation);
            if (cancellation.IsCancellationRequested) { verified.Dispose(); cancellation.ThrowIfCancellationRequested(); }
            return verified;
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }

    public async Task<byte[]> AuthenticateAsync(ReleaseUpdate update, CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        cancellation = deadline.Token;
        update.RequireNewerThan(currentVersion);
        using var manifestResponse = await GetAssetAsync(update.Manifest, cancellation);
        byte[] manifest = await ReadBoundedAsync(manifestResponse, 65536, cancellation);
        using var signatureResponse = await GetAssetAsync(update.Signature, cancellation);
        byte[] signature = await ReadBoundedAsync(signatureResponse, 1024, cancellation);
        byte[] signedHash = SignedReleaseManifest.Verify(manifest, signature, verificationKey, update);
        using var sumResponse = await GetAssetAsync(update.Checksums, cancellation);
        byte[] sumsHash = update.ReadExpectedHash(Encoding.ASCII.GetString(await ReadBoundedAsync(sumResponse, 16 * 1024, cancellation)));
        if (!CryptographicOperations.FixedTimeEquals(signedHash, sumsHash))
            throw new InvalidDataException("Checksum file does not match authenticated release metadata.");
        return signedHash;
    }

    private static byte[] LoadVerificationKey()
    {
        using var source = typeof(UpdateDownload).Assembly.GetManifestResourceStream("KeyFlow.UpdatePublicKey.pem")
            ?? throw new InvalidDataException("The pinned project update key is missing.");
        using var reader = new StreamReader(source);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(reader.ReadToEnd());
        return rsa.ExportSubjectPublicKeyInfo();
    }

    private async Task<HttpResponseMessage> GetAssetAsync(Uri address, CancellationToken cancellation)
    {
        for (int redirects = 0; redirects <= 3; redirects++)
        {
            if (!IsAllowedAssetAddress(address)) throw new InvalidDataException("Unapproved release download host.");
            var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellation);
            if ((int)response.StatusCode is >= 300 and < 400)
            {
                var next = response.Headers.Location;
                response.Dispose();
                if (next is null) throw new InvalidDataException("Missing release redirect.");
                address = next.IsAbsoluteUri ? next : new Uri(address, next);
                continue;
            }
            try { response.EnsureSuccessStatusCode(); return response; }
            catch { response.Dispose(); throw; }
        }
        throw new InvalidDataException("Too many release redirects.");
    }

    public static bool IsAllowedAssetAddress(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == "https" && uri.Port == 443 &&
        uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 &&
        (uri.Host == "github.com" && uri.Query.Length == 0 && uri.AbsolutePath.StartsWith($"/{ReleaseUpdate.Repository}/releases/download/", StringComparison.Ordinal) ||
         uri.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com");

    private static async Task<byte[]> ReadBoundedAsync(HttpResponseMessage response, int limit, CancellationToken cancellation)
    {
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Release response is too large.");
        await using var source = await response.Content.ReadAsStreamAsync(cancellation);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellation)) != 0)
        {
            if (output.Length + read > limit) throw new InvalidDataException("Release response is too large.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
    public void Dispose() => http.Dispose();
}

/// <summary>Keep the file locked against replacement from trust verification through process launch.</summary>
public sealed class VerifiedInstaller : IDisposable
{
    private readonly FileStream held;
    private bool launched;
    public string Path { get; }
    private VerifiedInstaller(string path, FileStream held) { Path = path; this.held = held; }
    internal static VerifiedInstaller Open(string path, string publisherPin, byte[] expectedHash, Version version)
    {
        var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(held), expectedHash))
                throw new InvalidDataException("Installer integrity verification failed.");
            if (publisherPin.Length > 0 && !WindowsPublisher.Verify(path, publisherPin)) throw new InvalidDataException("Optional Authenticode publisher verification failed.");
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart) != version ||
                info.ProductName?.TrimEnd() != "KeyFlow" || info.FileDescription?.TrimEnd() != "KeyFlow per-user Windows x64 setup")
                throw new InvalidDataException("Signed installer version or product does not match the release.");
            return new(path, held);
        }
        catch { held.Dispose(); throw; }
    }
    public System.Diagnostics.Process Start(bool automatic = false, bool pauseOnRestart = false)
    {
        var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path) {
            UseShellExecute = true, Arguments = automatic ? "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RESTARTKEYFLOW=1" + (pauseOnRestart ? " /STARTPAUSED=1" : "") : "" })
            ?? throw new IOException("Could not start the verified installer.");
        launched = true;
        return process;
    }
    public void Dispose()
    {
        held.Dispose();
        if (!launched && File.Exists(Path)) File.Delete(Path);
    }
}
