using System;
using System.IO;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;
using IoPath = System.IO.Path;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class AuthorizedFileTests
{
    [Fact]
    public void ReplaceFileReportsDestinationAndOriginalFailure()
    {
        using var root = Directory.CreateTempDirectory("skycd-replacement-");
        var staged = IoPath.Combine(root.Path, "missing");
        var target = IoPath.Combine(root.Path, "destination");
        SystemFile.WriteAllText(target, "original");

        var error = Assert.Throws<FileSystemWriteException>(() => AuthorizedFile.ReplaceFile(staged, target));

        Assert.Equal(target, error.Path);
        Assert.IsType<FileNotFoundException>(error.InnerException);
        Assert.Equal("original", SystemFile.ReadAllText(target));
        Assert.Single(SystemDirectory.GetFiles(root.Path));
    }

    [Fact]
    public async Task ReplacesDestinationWithoutTakingOwnershipOfTheStagedFile()
    {
        var root = SystemDirectory.CreateTempSubdirectory("skycd-replacement-");
        try
        {
            var staged = IoPath.Combine(root.FullName, "staged.tmp");
            var target = IoPath.Combine(root.FullName, "destination");
            await SystemFile.WriteAllTextAsync(staged, "new");
            await SystemFile.WriteAllTextAsync(target, "old");

            Assert.True(await AuthorizedFile.ReplaceFileWithAuthorizationAsync(staged, target));
            Assert.Equal("new", await SystemFile.ReadAllTextAsync(target));
            Assert.Equal("new", await SystemFile.ReadAllTextAsync(staged));
            Assert.Equal(2, root.GetFiles().Length);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task MissingSourceLeavesDestinationInPlace()
    {
        var root = SystemDirectory.CreateTempSubdirectory("skycd-replacement-");
        try
        {
            var target = IoPath.Combine(root.FullName, "destination");
            await SystemFile.WriteAllTextAsync(target, "old");

            Assert.False(await AuthorizedFile.ReplaceFileWithAuthorizationAsync(
                IoPath.Combine(root.FullName, Guid.NewGuid().ToString("N")), target));
            Assert.Equal("old", await SystemFile.ReadAllTextAsync(target));
            Assert.Single(root.GetFiles());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RelativePathsAreRejectedBeforeAuthorization()
    {
        Assert.False(await AuthorizedFile.ReplaceFileWithAuthorizationAsync("relative", "destination", "--test"));
    }
}
