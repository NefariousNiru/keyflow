using System.Security.Authentication;
using RemoteKeyboard.Core.Pairing;

internal static class SinglePeerChecks
{
    public static async Task RunAsync()
    {
        var clock = new Clock();
        var store = new Store();
        var window = new PairingWindow(clock);
        var trust = new DesktopTrust(store, window, clock);
        Check(trust.CanPair && trust.ArmPairing() is not null, "Fresh pairing unavailable.");
        var original = new TrustedPeer(new string('a', 64), clock.Now, clock.Now);
        store.Value = original;
        Check(!trust.CanPair && trust.ArmPairing() is null, "Existing authorization could be replaced.");
        using var stream = new MemoryStream();
        try
        {
            await trust.PairAsync(stream, null!);
            throw new InvalidOperationException("Direct pairing bypassed the single-peer rule.");
        }
        catch (AuthenticationException) { }
        Check(store.Value == original && !stream.CanRead, "Rejected pairing changed trust or kept stream open.");
        clock.Now = original.PairedAt.AddDays(30).AddTicks(-1);
        Check(!trust.CanPair, "Authorization expired early.");
        clock.Now = original.PairedAt.AddDays(30);
        Check(trust.CanPair, "Exact expiry did not allow explicit pairing.");
        store.Value = original with { HighWater = clock.Now.AddMinutes(1) };
        Check(!trust.CanPair, "Clock rollback allowed replacement.");
        trust.Revoke();
        Check(store.Value is null && trust.CanPair && !window.IsOpen, "Removal failed to reset pairing safely.");
        Console.WriteLine("Passed single-peer enforcement, direct bypass, exact expiry, rollback and removal checks.");
    }
    private static void Check(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }
    private sealed class Store : ITrustedPeerStore
    {
        public TrustedPeer? Value;
        public TrustedPeer? Load() => Value;
        public void Save(TrustedPeer peer) => Value = peer;
        public void Clear() => Value = null;
    }
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
