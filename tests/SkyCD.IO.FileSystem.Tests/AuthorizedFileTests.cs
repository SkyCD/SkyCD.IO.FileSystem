using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;
using IoPath = System.IO.Path;

using SystemDirectory = System.IO.Directory;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class AuthorizedFileTests
{
    [Fact]
    public async Task ReplacesDestinationWithoutTakingOwnershipOfTheStagedFile()
    {
        var root = SystemDirectory.CreateTempSubdirectory("skycd-replacement-");
        try
        {
            var staged = IoPath.Combine(root.FullName, "staged.tmp");
            var target = IoPath.Combine(root.FullName, "destination");
            await File.WriteAllTextAsync(staged, "new");
            await File.WriteAllTextAsync(target, "old");

            Assert.True(await AuthorizedFile.ReplaceFileWithAuthorizationAsync(staged, target));
            Assert.Equal("new", await File.ReadAllTextAsync(target));
            Assert.Equal("new", await File.ReadAllTextAsync(staged));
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
            await File.WriteAllTextAsync(target, "old");

            Assert.False(await AuthorizedFile.ReplaceFileWithAuthorizationAsync(
                IoPath.Combine(root.FullName, Guid.NewGuid().ToString("N")), target));
            Assert.Equal("old", await File.ReadAllTextAsync(target));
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
