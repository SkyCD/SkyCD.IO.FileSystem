using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class StreamTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CopiesExactlyAtTheLimit(bool asynchronous)
    {
        byte[] content = [1, 2, 3];
        using var source = new MemoryStream(content);
        using var destination = new MemoryStream();

        var copied = asynchronous
            ? await Stream.CopyBoundedAsync(source, destination, 3)
            : Stream.CopyBounded(source, destination, 3);

        Assert.Equal(3, copied);
        Assert.Equal(content, destination.ToArray());
        Assert.True(source.CanRead);
        Assert.True(destination.CanWrite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectsExcessWithoutWritingPastTheLimit(bool asynchronous)
    {
        using var source = new MemoryStream(new byte[81_921]);
        using var destination = new MemoryStream();

        var failure = await Assert.ThrowsAsync<StreamCopyLimitExceededException>(async () =>
        {
            if (asynchronous)
                await Stream.CopyBoundedAsync(source, destination, 81_920);
            else
                Stream.CopyBounded(source, destination, 81_920);
        });

        Assert.Equal(81_920, failure.MaxBytes);
        Assert.Equal(81_920, destination.Length);
    }

    [Fact]
    public async Task HonorsCancellationBeforeReading()
    {
        using var source = new MemoryStream([1]);
        using var destination = new MemoryStream();

        await Assert.ThrowsAnyAsync<System.OperationCanceledException>(() =>
            Stream.CopyBoundedAsync(source, destination, 1, new CancellationToken(canceled: true)));

        Assert.Equal(0, source.Position);
        Assert.Equal(0, destination.Length);
    }

    [Fact]
    public async Task RangeClampsReadsAndPreservesTheSharedPosition()
    {
        using var source = new MemoryStream([1, 2, 3, 4, 5], writable: false) { Position = 1 };

        using (var range = Assert.IsAssignableFrom<System.IO.Stream>(Stream.OpenRange(source, 2, 10)))
        {
            Assert.Equal(3, range.Length);
            Assert.Equal(3, range.ReadByte());

            var buffer = new byte[4];
            Assert.Equal(2, await range.ReadAsync(buffer));
            Assert.Equal(new byte[] { 4, 5 }, buffer[..2]);
            Assert.Equal(-1, range.ReadByte());

            range.Seek(-1, SeekOrigin.End);
            Assert.Equal(5, range.ReadByte());
        }

        Assert.Equal(1, source.Position);
        Assert.Equal(2, source.ReadByte());
        Assert.Throws<ArgumentOutOfRangeException>(() => Stream.OpenRange(source, -1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stream.OpenRange(source, 2, -1));
    }

    [Fact]
    public void ForwardOnlyRangeReadsFromTheSharedPosition()
    {
        using var source = new ForwardOnlyStream([1, 2, 3, 4]);

        Assert.Equal(1, source.ReadByte());
        using var range = Assert.IsAssignableFrom<System.IO.Stream>(Stream.OpenRange(source, 0, 2));
        Assert.False(range.CanSeek);
        Assert.Equal(2, range.ReadByte());
        Assert.Equal(3, range.ReadByte());
        Assert.Equal(-1, range.ReadByte());
        Assert.Equal(4, source.ReadByte());
        Assert.Throws<ForwardOnlyFileRangeException>(() => Stream.OpenRange(source, 1, 1));
    }

    [Fact]
    public void RangeBeyondSourceIsEmpty()
    {
        using var source = new MemoryStream([1, 2]);
        using var range = Stream.OpenRange(source, long.MaxValue, long.MaxValue);

        Assert.Equal(0, range.Length);
        Assert.Equal(-1, range.ReadByte());
        Assert.Equal(0, source.Position);
    }

    [Fact]
    public async Task RangeHonorsCancellationAndLeavesSourceOpen()
    {
        using var source = new MemoryStream([1, 2]);
        var range = Stream.OpenRange(source, 1, 1);
        Assert.False(range.CanWrite);
        await Assert.ThrowsAnyAsync<System.OperationCanceledException>(() =>
            range.ReadAsync(new byte[1], new CancellationToken(canceled: true)).AsTask());
        Assert.Equal(0, range.Position);
        Assert.Equal(0, source.Position);
        range.Dispose();
        Assert.True(source.CanRead);
        Assert.Throws<System.ObjectDisposedException>(() => range.ReadByte());
    }

    private sealed class ForwardOnlyStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;
    }
}
