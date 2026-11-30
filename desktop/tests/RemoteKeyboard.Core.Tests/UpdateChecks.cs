using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using RemoteKeyboard.Core.Updates;

internal static class UpdateChecks
{
    public static void Run()
    {
        const string name = "KeyFlow-0.0.2-windows-x64-setup.exe";
        string json = """
            {"draft":false,"prerelease":false,"tag_name":"v0.0.2","assets":[
            {"name":"KeyFlow-0.0.2-windows-x64-setup.exe","size":100,"browser_download_url":"https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/KeyFlow-0.0.2-windows-x64-setup.exe"},
            {"name":"SHA256SUMS.txt","size":100,"browser_download_url":"https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/SHA256SUMS.txt"},
            {"name":"release-manifest.json","browser_download_url":"https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/release-manifest.json"},
            {"name":"release-manifest.sig","browser_download_url":"https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/release-manifest.sig"}]}
            """;
        var update = ReleaseUpdate.Parse(Encoding.UTF8.GetBytes(json), new Version(0, 0, 1))!;
        if (update.Version != new Version(0, 0, 2, 0) || update.FileName != name) throw new InvalidOperationException("Release selection failed.");
        if (ReleaseUpdate.Parse(Encoding.UTF8.GetBytes(json), new Version(0, 0, 2, 0)) is not null ||
            ReleaseUpdate.Parse(Encoding.UTF8.GetBytes(json), new Version(0, 1, 0)) is not null)
            throw new InvalidOperationException("Same-version or downgrade update was admitted.");
        foreach (var invalid in new[] {
            json.Replace("\"draft\":false", "\"draft\":true"), json.Replace("\"prerelease\":false", "\"prerelease\":true"),
            json.Replace("v0.0.2", "v00.0.2"), json.Replace("https://github.com", "http://github.com"),
            json.Replace("NefariousNiru/keyflow", "other/keyflow"), json.Replace("https://github.com", "https://github.com@evil.example"),
            json.Replace("\"size\":100", "\"size\":9999999999"), "{}", "[]", "not-json" })
        {
            Reject(() => ReleaseUpdate.Parse(Encoding.UTF8.GetBytes(invalid), new Version(0, 0, 1)));
        }
        string entry = new('a', 64);
        if (update.ReadExpectedHash(entry + "  " + name + "\n").Length != 32) throw new InvalidOperationException("Hash parse failed.");
        foreach (var invalid in new[] { "", entry + "  ../" + name, entry + "  other.exe", entry + "  " + name + "\n" + entry + "  " + name })
            Reject(() => update.ReadExpectedHash(invalid));
        using var key = RSA.Create(3072);
        using var other = RSA.Create(3072);
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, version = "0.0.2", artifacts = new[] { new { name, size = 100, sha256 = entry } } });
        byte[] signature = key.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        byte[] publicKey = key.ExportSubjectPublicKeyInfo();
        if (!SignedReleaseManifest.Verify(manifest, signature, publicKey, update).SequenceEqual(Convert.FromHexString(entry)))
            throw new InvalidOperationException("Authenticated manifest digest failed.");
        byte[] tampered = (byte[])manifest.Clone(); tampered[^1] ^= 1;
        Reject(() => SignedReleaseManifest.Verify(tampered, signature, publicKey, update));
        Reject(() => SignedReleaseManifest.Verify(manifest, signature, other.ExportSubjectPublicKeyInfo(), update));
        Reject(() => SignedReleaseManifest.Verify(manifest, key.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), publicKey, update));
        foreach (byte[] invalid in new[] {
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest).Replace("0.0.2", "0.0.1")),
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest).Replace("\"schema\":1", "\"schema\":1,\"schema\":1")),
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest).Replace("\"size\":100", "\"size\":101")) })
            Reject(() => SignedReleaseManifest.Verify(invalid, key.SignData(invalid, HashAlgorithmName.SHA256, RSASignaturePadding.Pss), publicKey, update));
        Console.WriteLine("Passed official-release selection, downgrade/foreign URL rejection and strict checksum checks.");
        Console.WriteLine("RSA-PSS update signatures rejected tampering, substituted keys, wrong padding, duplicate fields, wrong sizes and replayed release versions.");
    }
    private static void Reject(Action action)
    {
        try { action(); throw new InvalidOperationException("Invalid update metadata accepted."); }
        catch (InvalidDataException) { }
    }
}
