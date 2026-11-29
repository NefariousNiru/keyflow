using System.IO;

/// <summary>Bounded test-only capture of bytes presented to the TCP stream by SslStream.</summary>
internal sealed class CiphertextCapture(Stream inner) : Stream
{
    private readonly MemoryStream captured = new();
    private bool closed;
    public byte[] Snapshot() => captured.ToArray();
    public override bool CanRead => inner.CanRead;
    public override bool CanWrite => inner.CanWrite;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => inner.Flush();
    public override Task FlushAsync(CancellationToken token) => inner.FlushAsync(token);
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) => inner.ReadAsync(buffer, token);
    public override void Write(byte[] buffer, int offset, int count)
    {
        Capture(buffer.AsSpan(offset, count));
        inner.Write(buffer, offset, count);
    }
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken token = default)
    {
        Capture(buffer.Span);
        return inner.WriteAsync(buffer, token);
    }
    private void Capture(ReadOnlySpan<byte> bytes)
    {
        if (captured.Length + bytes.Length > 65536) throw new InvalidOperationException("Ciphertext fixture exceeded its bound.");
        captured.Write(bytes);
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    protected override void Dispose(bool disposing)
    {
        if (disposing && !closed)
        {
            closed = true;
            captured.GetBuffer().AsSpan().Clear();
            captured.Dispose();
            inner.Dispose();
        }
        base.Dispose(disposing);
    }
}
