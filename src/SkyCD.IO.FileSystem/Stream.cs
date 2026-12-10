using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using SystemStream = System.IO.Stream;

namespace SkyCD.IO.FileSystem;

/// <summary>Copies data between streams without taking ownership of them.</summary>
public static class Stream
{
    private const int CopyBufferBytes = 81_920;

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
