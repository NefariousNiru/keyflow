using System.Buffers.Binary;
using RemoteKeyboard.Core.Pairing;
using RemoteKeyboard.Core.Protocol;
using RemoteKeyboard.Core.Sessions;

internal static class HardeningChecks
{
    public static async Task RunAsync()
    {
        var random = new Random(0x4B46);
        for (int iteration = 0; iteration < 5000; iteration++)
        {
            byte[] frame = new byte[random.Next(4, 512)];
            random.NextBytes(frame);
            BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)(frame.Length - 4));
            try { await FrameCodec.ReadAsync(new MemoryStream(frame)); }
            catch (InvalidDataException) { }
        }
        for (int iteration = 0; iteration < 1000; iteration++)
        {
            var id = Guid.NewGuid();
            var text = new string((char)random.Next(32, 127), random.Next(1, 1025));
            using var buffer = new MemoryStream();
            var sent = new TextCommit(id, 1, 1, text);
            await FrameCodec.WriteAsync(buffer, sent);
            buffer.Position = 0;
            if (await FrameCodec.ReadAsync(buffer) != sent) throw new InvalidOperationException("Seeded round-trip failed.");
            var now = DateTimeOffset.UtcNow;
            var receiver = new DesktopInputSession(new SessionAuthorization(id, now, now, TimeProvider.System), new Sink());
            using (receiver)
            {
                receiver.SetFocus(1, true);
                receiver.Receive(new KeyChange(id, 1, 1, CanonicalKey.Control, true));
                receiver.SetFocus(2, false);
                if (receiver.Receive(new TextCommit(id, 2, 1, "synthetic")) != InputResult.StaleFocus)
                    throw new InvalidOperationException("Focus churn admitted stale input.");
                if (receiver.Receive(new Heartbeat(id, 2)) != InputResult.Disconnect)
                    throw new InvalidOperationException("Replay after churn survived.");
            }
        }
        foreach (string? pin in new string?[] { null, "", new('z', 64), new('0', 63) })
        {
            try
            {
                new TrustedPeer(pin!, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow).DecodePin();
                throw new InvalidOperationException("Invalid persisted pin accepted.");
            }
            catch (InvalidDataException) { }
        }
        Console.WriteLine("Passed 5000 seeded malformed frames, 1000 round-trip/focus churn cases and corrupt trust-record checks.");
    }

    private sealed class Sink : ISessionInput
    {
        private bool held;
        public bool TryKey(long generation, CanonicalKey key, bool down) { held = down; return true; }
        public bool TryText(long generation, string text) => !held;
        public void ReleaseKeys(IReadOnlyList<CanonicalKey> keys) { held = false; }
    }
}
