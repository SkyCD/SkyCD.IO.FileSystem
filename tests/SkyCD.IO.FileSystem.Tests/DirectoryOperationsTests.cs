using System;
using System.IO;
using Xunit;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class DirectoryOperationsTests
{
    [Fact]
    public void DeletesOnlyExistingEmptyDirectories()
    {
        var root = Directory.CreateTempSubdirectory("skycd-empty-directory-");
        try
        {
            var empty = root.CreateSubdirectory("empty");
            var nonempty = root.CreateSubdirectory("nonempty");
            File.WriteAllText(System.IO.Path.Combine(nonempty.FullName, "file.txt"), "contents");
            Assert.False(DirectoryOperations.TryDeleteEmpty(nonempty.FullName));
            Assert.False(DirectoryOperations.TryDeleteEmpty(System.IO.Path.Combine(root.FullName, "missing")));
            Assert.True(DirectoryOperations.TryDeleteEmpty(empty.FullName));
            Assert.False(empty.Exists);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
    [Fact]
    public void LeavesSymbolicLinksAndTheirTargetsIntact()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Directory.CreateTempSubdirectory("skycd-linked-directory-");
        try
        {
            var target = root.CreateSubdirectory("target");
            var link = System.IO.Path.Combine(root.FullName, "link");
            Directory.CreateSymbolicLink(link, target.FullName);
            Assert.False(DirectoryOperations.TryDeleteEmpty(link));
            Assert.True(Directory.Exists(link));
            Assert.True(Directory.Exists(target.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
