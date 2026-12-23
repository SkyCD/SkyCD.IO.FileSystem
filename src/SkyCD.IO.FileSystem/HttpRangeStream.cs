using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using SystemStream = System.IO.Stream;

namespace SkyCD.IO.FileSystem;

/// <summary>A read-only seekable HTTP stream that fetches and caches bounded byte ranges on demand.</summary>
/// <remarks>The caller owns the HttpClient. The stream supports sequential reads and seeks, not concurrent use.</remarks>
public sealed class HttpRangeStream : SystemStream
{
    private const int DefaultPageSize = 4096;
    private readonly HttpClient client;
    private readonly Uri address;
    private readonly long maximumDownloadBytes;
    private readonly int pageSize;
    private readonly Dictionary<long, byte[]> pages = new();
    private EntityTagHeaderValue? entityTag;
    private long length;
    private long position;
    private long downloadedBytes;
    private bool disposed;

    private HttpRangeStream(HttpClient client, Uri address, long maximumDownloadBytes)
    {
        this.client = client;
        this.address = address;
        this.maximumDownloadBytes = maximumDownloadBytes;
        pageSize = (int)Math.Min(DefaultPageSize, maximumDownloadBytes);
    }

    /// <summary>Opens a remote source using a range request to discover its length.</summary>
    /// <exception cref="InvalidDataException">The server does not return a valid partial response.</exception>
    public static async Task<HttpRangeStream> OpenAsync(HttpClient client, Uri address, long maximumDownloadBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDownloadBytes);
        var stream = new HttpRangeStream(client, address, maximumDownloadBytes);
        stream.pages.Add(0, await stream.ReadPageAsync(0, cancellationToken).ConfigureAwait(false));
        return stream;
    }

    public override bool CanRead => !disposed;
    public override bool CanSeek => !disposed;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return length;
        }
    }

    /// <summary>The total response bytes charged to the transfer budget, including incomplete reads.</summary>
    public long DownloadedBytes => downloadedBytes;

    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return position;
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var requested = (int)Math.Min(buffer.Length, Math.Max(0, length - position));
        var written = 0;
        while (written < requested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pageOffset = position / pageSize * pageSize;
            if (!pages.TryGetValue(pageOffset, out var page))
            {
                page = await ReadPageAsync(pageOffset, cancellationToken).ConfigureAwait(false);
                pages.Add(pageOffset, page);
            }

            var start = (int)(position - pageOffset);
            var count = Math.Min(requested - written, page.Length - start);
            page.AsMemory(start, count).CopyTo(buffer[written..]);
            position += count;
            written += count;
        }

        return written;
    }

    private async Task<byte[]> ReadPageAsync(long offset, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var requested = length == 0 ? pageSize : (int)Math.Min(pageSize, length - offset);
        if (requested > maximumDownloadBytes - downloadedBytes)
        {
            throw new HttpRangeTransferLimitExceededException(maximumDownloadBytes);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Range = new RangeHeaderValue(offset, offset + requested - 1);
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("identity"));
        if (entityTag is not null)
        {
            request.Headers.IfRange = new RangeConditionHeaderValue(entityTag);
        }

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        var range = response.Content.Headers.ContentRange;
        if (offset == 0 && length == 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable &&
            range is { Length: 0, From: null, To: null } && range.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        if (response.StatusCode != HttpStatusCode.PartialContent || !string.Equals(range?.Unit, "bytes", StringComparison.OrdinalIgnoreCase) ||
            range is null || range.From != offset || range.Length is not { } total || total <= offset ||
            (length != 0 && length != total))
        {
            throw new InvalidDataException("The server did not return the requested HTTP range.");
        }

        var count = (int)Math.Min(requested, total - offset);
        if (range.To != offset + count - 1 ||
            (response.Content.Headers.ContentLength is { } contentLength && contentLength != count) ||
            (entityTag is not null && response.Headers.ETag is { } tag && !entityTag.Equals(tag)))
        {
            throw new InvalidDataException("The server returned an inconsistent HTTP range.");
        }

        foreach (var encoding in response.Content.Headers.ContentEncoding)
        {
            if (!encoding.Equals("identity", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The HTTP range is not identity-encoded.");
            }
        }

        var page = new byte[count];
        downloadedBytes += count;
        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await stream.ReadExactlyAsync(page, cancellationToken).ConfigureAwait(false);
        length = total;
        if (entityTag is null && response.Headers.ETag is { IsWeak: false } responseTag)
        {
            entityTag = responseTag;
        }

        return page;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(position + offset),
            SeekOrigin.End => checked(length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        if (target < 0)
        {
            throw new IOException("Cannot seek before the start of the HTTP stream.");
        }

        return position = target;
    }

    public override void Flush() => ObjectDisposedException.ThrowIf(disposed, this);
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            pages.Clear();
        }
        disposed = true;
        base.Dispose(disposing);
    }
}
