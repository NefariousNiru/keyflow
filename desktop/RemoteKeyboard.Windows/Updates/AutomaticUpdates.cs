using System.IO;
using System.Reflection;
using System.Text.Json;

namespace RemoteKeyboard.Windows.Updates;

internal static class UpdateSettings
{
    private static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Keyflow", "updates.json");
    public static bool Automatic
    {
        get
        {
            try
            {
                if (!File.Exists(FileName) || new FileInfo(FileName).Length > 1024) return false;
                return JsonSerializer.Deserialize<Preference>(File.ReadAllText(FileName))?.Automatic == true;
            }
            catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return false; }
        }
        set
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            string temporary = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temporary, JsonSerializer.Serialize(new Preference(value))); File.Move(temporary, FileName, true); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    private sealed record Preference(bool Automatic);
}

internal static class UpdateCoordination { public static readonly SemaphoreSlim Gate = new(1, 1); }

/// <summary>Opt-in daily authenticated updates, installed only when the keyboard connection is inactive.</summary>
internal sealed class AutomaticUpdates : IDisposable
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 60_000 };
    private readonly Func<bool> canInstall;
    private readonly Func<bool> isPaused;
    private readonly Action<string> notify;
    private CancellationTokenSource? operation;
    private bool disposed;

    public AutomaticUpdates(Func<bool> canInstall, Func<bool> isPaused, Action<string> notify)
    {
        this.canInstall = canInstall; this.isPaused = isPaused; this.notify = notify;
        timer.Tick += async (_, _) => await TickAsync();
        Refresh();
    }
    public void Refresh()
    {
        timer.Stop();
        if (!UpdateSettings.Automatic) { operation?.Cancel(); return; }
        if (!disposed && operation is null) { timer.Interval = 60_000; timer.Start(); }
    }
    private async Task TickAsync()
    {
        timer.Stop();
        if (disposed || !UpdateSettings.Automatic) return;
        bool entered = await UpdateCoordination.Gate.WaitAsync(0);
        if (!entered) { timer.Interval = 3_600_000; timer.Start(); return; }
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        operation = stop;
        try
        {
            using var client = new UpdateDownload();
            var assembly = typeof(AutomaticUpdates).Assembly;
            var update = await client.CheckAsync(assembly.GetName().Version!, stop.Token);
            if (update is null) return;
            if (!canInstall())
            {
                await client.AuthenticateAsync(update, stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                if (!disposed) notify("An authenticated KeyFlow update is available. Pause or disconnect the keyboard to install it from About / Check for updates.");
                return;
            }
            string optionalPublisher = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .SingleOrDefault(value => value.Key == "KeyFlowPublisherSpkiSha256")?.Value ?? "";
            using var installer = await client.DownloadAsync(update, optionalPublisher, stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            if (!UpdateSettings.Automatic || !canInstall()) return;
            using var process = installer.Start(automatic: true, pauseOnRestart: isPaused());
        }
        catch (OperationCanceledException) { /* Cancellation discards the update; no retry or input is replayed. */ }
        catch (Exception error) when (error is IOException or System.Net.Http.HttpRequestException or
            System.Security.Cryptography.CryptographicException or System.ComponentModel.Win32Exception)
        {
            if (!disposed) notify("Automatic update unavailable, blocked by Windows, or failed authentication. Check updates manually when ready.");
        }
        finally
        {
            operation = null;
            UpdateCoordination.Gate.Release();
            if (!disposed && UpdateSettings.Automatic) { timer.Interval = 86_400_000; timer.Start(); }
        }
    }
    public void Dispose() { disposed = true; timer.Dispose(); operation?.Cancel(); }
}
