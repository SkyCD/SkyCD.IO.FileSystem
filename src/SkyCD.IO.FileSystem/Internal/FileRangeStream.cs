using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SkyCD.IO.FileSystem.Internal;

internal sealed class FileRangeStream(System.IO.Stream source, long offset, long length) : System.IO.Stream
{
    private long position;
    private bool disposed;

    public override bool CanRead => !disposed && source.CanRead;
    public override bool CanSeek => !disposed && source.CanSeek;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return length;
        }
    }

    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return position;
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        buffer = buffer[..GetReadLength(buffer.Length)];
        if (buffer.IsEmpty)
            return 0;

        var originalPosition = MoveToRange();
        try
        {
            var count = source.Read(buffer);
            position += count;
            return count;
        }
        finally
        {
            RestorePosition(originalPosition);
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        buffer = buffer[..GetReadLength(buffer.Length)];
        if (buffer.IsEmpty)
            return 0;

        var originalPosition = MoveToRange();
        try
        {
            var count = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            position += count;
            return count;
        }
        finally
        {
            RestorePosition(originalPosition);
        }
    }

    private int GetReadLength(int requested)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return (int)Math.Min(requested, Math.Max(0, length - position));
    }

    private long? MoveToRange()
    {
        if (!source.CanSeek)
            return null;

        var originalPosition = source.Position;
        source.Position = offset + position;
        return originalPosition;
    }

    private void RestorePosition(long? originalPosition)
    {
        if (originalPosition is { } value)
            source.Position = value;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanSeek)
            throw new NotSupportedException();

        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(position + offset),
            SeekOrigin.End => checked(length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        if (target < 0)
            throw new IOException("Cannot seek before the start of the file range.");

        position = target;
        return target;
    }

    public override void Flush() => ObjectDisposedException.ThrowIf(disposed, this);
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        disposed = true;
        base.Dispose(disposing);
    }
}
