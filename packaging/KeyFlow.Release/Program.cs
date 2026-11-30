using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RemoteKeyboard.Core.Updates;

if (args is ["verify", var releaseVersion, var releaseDirectory, var verificationFile])
{
    var value = Version.Parse(releaseVersion);
    var verifiedVersion = new Version(value.Major, value.Minor, value.Build, 0);
    string file = Path.Combine(releaseDirectory, $"KeyFlow-{verifiedVersion.ToString(3)}-windows-x64-setup.exe");
    var root = new Uri($"https://github.com/NefariousNiru/keyflow/releases/download/v{verifiedVersion.ToString(3)}/");
    var candidate = new ReleaseUpdate(verifiedVersion, new(root, Path.GetFileName(file)), new(root, "SHA256SUMS.txt"), new FileInfo(file).Length);
    using var rsa = RSA.Create();
    rsa.ImportFromPem(File.ReadAllText(verificationFile));
    byte[] expected = SignedReleaseManifest.Verify(File.ReadAllBytes(Path.Combine(releaseDirectory, "release-manifest.json")),
        File.ReadAllBytes(Path.Combine(releaseDirectory, "release-manifest.sig")), rsa.ExportSubjectPublicKeyInfo(), candidate);
    using var input = File.OpenRead(file);
    if (!CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(input)) ||
        !CryptographicOperations.FixedTimeEquals(expected, candidate.ReadExpectedHash(File.ReadAllText(Path.Combine(releaseDirectory, "SHA256SUMS.txt")))))
        throw new CryptographicException("Authenticated release digests do not match.");
    Console.WriteLine("Project update signature, version and installer SHA-256 verified.");
    return;
}
if (args is ["generate-key", var protectedFile, var publicFile])
{
    if (File.Exists(protectedFile) || File.Exists(publicFile)) throw new IOException("Do not overwrite an update identity; use an explicit rotation plan.");
    using var rsa = RSA.Create(3072);
    byte[] privateKey = rsa.ExportPkcs8PrivateKey();
    try
    {
        File.WriteAllBytes(protectedFile, ProtectedData.Protect(privateKey, null, DataProtectionScope.CurrentUser));
        File.WriteAllText(publicFile, rsa.ExportSubjectPublicKeyInfoPem() + "\n", new UTF8Encoding(false));
    }
    finally { CryptographicOperations.ZeroMemory(privateKey); }
    Console.WriteLine("Created a DPAPI-protected project update identity and its public verification key.");
    return;
}
if (args is ["sign", var version, var directory, var publicKeyFile])
{
    if (!Regex.IsMatch(version, @"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$")) throw new ArgumentException("Invalid release version.");
    var allowed = new HashSet<string>(StringComparer.Ordinal) {
        $"KeyFlow-{version}-windows-x64-setup.exe", $"KeyFlow-{version}-android.apk", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt" };
    var artifacts = new List<object>();
    foreach (string name in allowed.Order(StringComparer.Ordinal))
    {
        var path = Path.Combine(directory, name);
        if (!File.Exists(path)) continue;
        using var input = File.OpenRead(path);
        artifacts.Add(new { name, size = input.Length, sha256 = Convert.ToHexStringLower(SHA256.HashData(input)) });
    }
    if (!File.Exists(Path.Combine(directory, $"KeyFlow-{version}-windows-x64-setup.exe")) || !File.Exists(Path.Combine(directory, "LICENSE.txt")))
        throw new InvalidDataException("Installer and chosen license are required for authenticated release metadata.");
    byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, version, artifacts });
    byte[] privateKey = Convert.FromBase64String(Environment.GetEnvironmentVariable("KEYFLOW_UPDATE_SIGNING_KEY_BASE64")
        ?? throw new InvalidOperationException("Protected update signing secret is missing."));
    try
    {
        using var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(privateKey, out int consumed);
        using var expected = RSA.Create();
        expected.ImportFromPem(File.ReadAllText(publicKeyFile));
        if (consumed != privateKey.Length || rsa.KeySize != 3072 ||
            !CryptographicOperations.FixedTimeEquals(rsa.ExportSubjectPublicKeyInfo(), expected.ExportSubjectPublicKeyInfo()))
            throw new CryptographicException("Release signing key does not match the pinned project identity.");
        byte[] signature = rsa.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        File.WriteAllBytes(Path.Combine(directory, "release-manifest.json"), manifest);
        File.WriteAllBytes(Path.Combine(directory, "release-manifest.sig"), signature);
        Console.WriteLine("Signed exact release manifest bytes using RSA-3072 PSS/SHA-256.");
    }
    finally { CryptographicOperations.ZeroMemory(privateKey); }
    return;
}
throw new ArgumentException("Use generate-key <DPAPI file> <public PEM> or sign <version> <release directory> <public PEM>.");
