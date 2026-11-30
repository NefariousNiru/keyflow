using System.Security.Cryptography;
using System.Text.Json;

namespace RemoteKeyboard.Core.Updates;

/// <summary>Authenticates exact manifest bytes using the project's pinned RSA-PSS/SHA-256 key.</summary>
public static class SignedReleaseManifest
{
    public static byte[] Verify(ReadOnlyMemory<byte> manifest, ReadOnlySpan<byte> signature,
        ReadOnlySpan<byte> publicKey, ReleaseUpdate candidate)
    {
        if (manifest.Length is 0 or > 65536) throw new InvalidDataException("Update manifest is too large or missing.");
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(publicKey, out int consumed);
            if (consumed != publicKey.Length || rsa.KeySize is < 3072 or > 8192 || signature.Length != rsa.KeySize / 8 ||
                !rsa.VerifyData(manifest.Span, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
                throw new InvalidDataException("Project update signature is invalid.");
            using var document = JsonDocument.Parse(manifest, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            RequireUnique(root);
            if (root.GetProperty("schema").GetInt32() != 1 || root.GetProperty("version").GetString() != candidate.Version.ToString(3))
                throw new InvalidDataException("Signed update version does not match the candidate.");
            var assets = root.GetProperty("artifacts");
            if (assets.GetArrayLength() is 0 or > 32) throw new InvalidDataException("Invalid signed artifact count.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[]? result = null;
            foreach (var asset in assets.EnumerateArray())
            {
                RequireUnique(asset);
                string name = asset.GetProperty("name").GetString() ?? "";
                if (name.Length is 0 or > 160 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '.' and not '-' and not '_') || !names.Add(name))
                    throw new InvalidDataException("Invalid or duplicate signed artifact name.");
                string hash = asset.GetProperty("sha256").GetString() ?? "";
                if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)) throw new InvalidDataException("Invalid signed digest.");
                long size = asset.GetProperty("size").GetInt64();
                if (size is <= 0 or > ReleaseUpdate.MaximumInstallerBytes) throw new InvalidDataException("Invalid signed artifact size.");
                if (name == candidate.FileName)
                {
                    if (size != candidate.Size) throw new InvalidDataException("Signed installer size does not match.");
                    result = Convert.FromHexString(hash);
                }
            }
            return result ?? throw new InvalidDataException("The signed installer digest is missing.");
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            throw new InvalidDataException("Project update authentication failed.");
        }
    }

    private static void RequireUnique(JsonElement element)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate signed metadata field.");
    }
}
