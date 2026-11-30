using System.Text.Json;
using System.Text.RegularExpressions;

namespace RemoteKeyboard.Core.Updates;

/// <summary>Only stable releases and exact installer assets from the official repository are eligible.</summary>
public sealed record ReleaseUpdate(Version Version, Uri Installer, Uri Checksums, long Size)
{
    public const long MaximumInstallerBytes = 256L * 1024 * 1024;
    public const string Repository = "NefariousNiru/keyflow";
    public string FileName => $"KeyFlow-{Version.ToString(3)}-windows-x64-setup.exe";
    public Uri Manifest => new(Checksums, "release-manifest.json");
    public Uri Signature => new(Checksums, "release-manifest.sig");

    public void RequireNewerThan(Version current)
    {
        string prefix = $"https://github.com/{Repository}/releases/download/v{Version.ToString(3)}/";
        if (Version <= new Version(current.Major, current.Minor, Math.Max(0, current.Build), Math.Max(0, current.Revision)) ||
            Version.Revision != 0 || Size is <= 0 or > MaximumInstallerBytes ||
            Installer.OriginalString != prefix + FileName || Checksums.OriginalString != prefix + "SHA256SUMS.txt")
            throw new InvalidDataException("Update version or source is not eligible.");
    }

    public static ReleaseUpdate? Parse(ReadOnlyMemory<byte> json, Version current)
    {
        if (json.Length > 256 * 1024) throw new InvalidDataException("Release metadata is too large.");
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
                throw new InvalidDataException("Only published stable releases are supported.");
            var tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!Regex.IsMatch(tag, @"^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$", RegexOptions.CultureInvariant))
                throw new InvalidDataException("Invalid stable release version.");
            var parsed = Version.Parse(tag[1..]);
            var version = new Version(parsed.Major, parsed.Minor, parsed.Build, 0);
            if (version <= new Version(current.Major, current.Minor, Math.Max(0, current.Build), Math.Max(0, current.Revision))) return null;
            var installerName = $"KeyFlow-{version.ToString(3)}-windows-x64-setup.exe";
            var assets = root.GetProperty("assets");
            if (assets.GetArrayLength() > 32) throw new InvalidDataException("Too many release assets.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Uri? installer = null, sums = null;
            bool manifest = false, signature = false;
            long size = 0;
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (!names.Add(name)) throw new InvalidDataException("Duplicate release asset.");
                if (name != installerName && name is not "SHA256SUMS.txt" and not "release-manifest.json" and not "release-manifest.sig") continue;
                var url = new Uri(asset.GetProperty("browser_download_url").GetString() ?? "", UriKind.Absolute);
                if (url.Scheme != "https" || url.Host != "github.com" || url.Port != 443 || url.UserInfo.Length != 0 ||
                    url.Query.Length != 0 || url.Fragment.Length != 0 ||
                    url.AbsolutePath != $"/{Repository}/releases/download/{tag}/{name}")
                    throw new InvalidDataException("Release asset is outside the official repository.");
                if (name == installerName) { installer = url; size = asset.GetProperty("size").GetInt64(); }
                else if (name == "SHA256SUMS.txt") sums = url;
                else if (name == "release-manifest.json") manifest = true;
                else signature = true;
            }
            if (installer is null || sums is null || !manifest || !signature || size is <= 0 or > MaximumInstallerBytes)
                throw new InvalidDataException("A bounded installer, project signature, manifest and checksums are required.");
            return new(version, installer, sums, size);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or FormatException or OverflowException or InvalidOperationException or ArgumentException)
        {
            throw new InvalidDataException("Invalid release metadata.");
        }
    }

    public byte[] ReadExpectedHash(string checksums)
    {
        if (checksums.Length > 16 * 1024) throw new InvalidDataException("Checksum metadata is too large.");
        var entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in checksums.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Regex.Match(line.TrimEnd('\r'), @"^([a-fA-F0-9]{64})  ([A-Za-z0-9._-]+)$", RegexOptions.CultureInvariant);
            if (!match.Success || !entries.TryAdd(match.Groups[2].Value, Convert.FromHexString(match.Groups[1].Value)) || entries.Count > 32)
                throw new InvalidDataException("Invalid or duplicate checksum entry.");
        }
        return entries.TryGetValue(FileName, out var hash) ? hash : throw new InvalidDataException("Installer checksum is missing.");
    }
}
