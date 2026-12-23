using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class HttpRangeStreamTests
{
    private static readonly Uri Source = new("https://example.test/installer.exe");

    [Fact]
    public async Task SeekableReadsReusePagesAndLeaveTheClientOpen()
    {
        var data = Enumerable.Range(0, 10000).Select(index => (byte)(index % 251)).ToArray();
        using var handler = new RangeHandler(data);
        using var client = new HttpClient(handler);
        await using (var stream = await HttpRangeStream.OpenAsync(client, Source, data.Length))
        {
            Assert.Equal(data.Length, stream.Length);
            Assert.True(stream.CanSeek);
            Assert.False(stream.CanWrite);
            stream.Position = 4090;
            var buffer = new byte[20];
            await stream.ReadExactlyAsync(buffer);
            Assert.Equal(data[4090..4110], buffer);
            Assert.Equal(4110, stream.Position);
            stream.Seek(-18, SeekOrigin.Current);
            Assert.Equal(8, stream.Read(buffer, 0, 8));
            Assert.Equal(data[4092..4100], buffer[..8]);
            Assert.Equal(8192, stream.DownloadedBytes);
            Assert.Equal([(0L, 4095L), (4096L, 8191L)], handler.Requests);
            stream.Seek(2, SeekOrigin.End);
            Assert.Equal(0, stream.Read(buffer, 0, buffer.Length));
        }

        await using var reopened = await HttpRangeStream.OpenAsync(client, Source, data.Length);
        Assert.True(reopened.CanRead);
    }

    [Fact]
    public async Task RejectsFullResponsesBeforeReadingTheBody()
    {
        using var handler = new RangeHandler(new byte[8192], ignoreRange: true);
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() => HttpRangeStream.OpenAsync(client, Source, 4096));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task EnforcesTheTransferBudgetAcrossReads()
    {
        using var handler = new RangeHandler(new byte[8192]);
        using var client = new HttpClient(handler);
        await using var stream = await HttpRangeStream.OpenAsync(client, Source, 4096);
        stream.Position = 4096;
        await Assert.ThrowsAsync<HttpRangeTransferLimitExceededException>(async () => await stream.ReadExactlyAsync(new byte[1]));
        Assert.Equal(4096, stream.DownloadedBytes);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SupportsFilesSmallerThanTheFirstPageAndEmptyFiles()
    {
        foreach (var data in new[] { Array.Empty<byte>(), new byte[] { 1, 2, 3 } })
        {
            using var handler = new RangeHandler(data);
            using var client = new HttpClient(handler);
            await using var stream = await HttpRangeStream.OpenAsync(client, Source, 4096);
            using var result = new MemoryStream();
            await stream.CopyToAsync(result);
            Assert.Equal(data, result.ToArray());
            Assert.Equal(data.Length, stream.Length);
            Assert.Equal(data.Length, stream.DownloadedBytes);
        }
    }

    [Fact]
    public async Task RejectsAChangedRepresentation()
    {
        using var handler = new RangeHandler(new byte[8192], varyTag: true);
        using var client = new HttpClient(handler);
        await using var stream = await HttpRangeStream.OpenAsync(client, Source, 8192);
        stream.Position = 4096;
        await Assert.ThrowsAsync<InvalidDataException>(async () => await stream.ReadExactlyAsync(new byte[1]));
        Assert.Equal(4096, stream.DownloadedBytes);
    }

    private sealed class RangeHandler(byte[] data, bool ignoreRange = false, bool varyTag = false) : HttpMessageHandler
    {
        public List<(long Start, long End)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var range = Assert.Single(request.Headers.Range!.Ranges);
            var start = range.From!.Value;
            var end = range.To!.Value;
            Requests.Add((start, end));
            if (ignoreRange)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
            }
            if (start >= data.Length)
            {
                var empty = new ByteArrayContent([]);
                empty.Headers.ContentRange = new ContentRangeHeaderValue(data.Length);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable) { Content = empty });
            }

            end = Math.Min(end, data.Length - 1);
            var content = new ByteArrayContent(data[(int)start..((int)end + 1)]);
            content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, data.Length);
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content };
            response.Headers.ETag = new EntityTagHeaderValue(varyTag && Requests.Count > 1 ? "\"changed\"" : "\"stable\"");
            return Task.FromResult(response);
        }
    }
}
