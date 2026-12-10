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
}
