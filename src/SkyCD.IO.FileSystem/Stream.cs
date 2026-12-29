using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using SkyCD.IO.FileSystem.Internal;
using SystemStream = System.IO.Stream;

namespace SkyCD.IO.FileSystem;

/// <summary>Reads and copies data from streams without taking ownership of them.</summary>
public static class Stream
{
    private const int CopyBufferBytes = 81_920;

    /// <summary>Opens a read-only range of the source stream, leaving the source open.</summary>
    /// <remarks>
    /// Seekable sources preserve their position during range reads; forward-only sources accept
    /// offset zero and advance from their current position. Use the source and its ranges sequentially.
    /// </remarks>
    /// <exception cref="ForwardOnlyFileRangeException">A forward-only source was given a nonzero offset.</exception>
    public static SystemStream OpenRange(SystemStream source, long offset, long length)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        if (source.CanSeek)
            return new FileRangeStream(source, offset, Math.Min(length, Math.Max(0, source.Length - offset)));

        if (offset != 0)
            throw new ForwardOnlyFileRangeException();

        return new FileRangeStream(source, 0, length);
    }

    /// <summary>Copies up to <paramref name="maxBytes"/> and returns the byte count.</summary>
    /// <exception cref="StreamCopyLimitExceededException">The source exceeds the byte limit.</exception>
    public static long CopyBounded(SystemStream source, SystemStream destination, long maxBytes)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);

        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferBytes);
        try
        {
            long written = 0;
            int read;
            while ((read = source.Read(buffer, 0, CopyBufferBytes)) != 0)
            {
                if (read > maxBytes - written)
                    throw new StreamCopyLimitExceededException(maxBytes);

                destination.Write(buffer, 0, read);
                written += read;
            }

            return written;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Copies up to <paramref name="maxBytes"/> and returns the byte count.</summary>
    /// <exception cref="StreamCopyLimitExceededException">The source exceeds the byte limit.</exception>
    public static async Task<long> CopyBoundedAsync(SystemStream source, SystemStream destination, long maxBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        cancellationToken.ThrowIfCancellationRequested();

        var buffer = ArrayPool<byte>.Shared.Rent(CopyBufferBytes);
        try
        {
            long written = 0;
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(0, CopyBufferBytes), cancellationToken)
                       .ConfigureAwait(false)) != 0)
            {
                if (read > maxBytes - written)
                    throw new StreamCopyLimitExceededException(maxBytes);

                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                written += read;
            }

            return written;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
