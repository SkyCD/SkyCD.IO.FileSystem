using System;
using System.IO;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class FileSystemWriteExceptionTests
{
    [Fact]
    public void PreservesPathAndOriginalError()
    {
        var cause = new UnauthorizedAccessException();
        var error = new FileSystemWriteException("catalog", cause);

        Assert.Equal("catalog", error.Path);
        Assert.Same(cause, error.GetBaseException());
        if (!OperatingSystem.IsWindows())
            Assert.False(error.IsWindowsProcessBelowMediumIntegrity);
    }

    [Fact]
    public void OtherWriteFailuresHaveNoIntegrityHint()
    {
        var error = new FileSystemWriteException("catalog", new IOException());

        Assert.False(error.IsWindowsProcessBelowMediumIntegrity);
    }
}
