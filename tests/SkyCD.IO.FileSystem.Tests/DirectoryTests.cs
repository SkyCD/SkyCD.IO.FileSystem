using System;
using System.IO;
using Xunit;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class DirectoryTests
{
    [Fact]
    public void DeletesOnlyExistingEmptyDirectories()
    {
        var root = SystemDirectory.CreateTempSubdirectory("skycd-empty-directory-");
        try
        {
            var empty = root.CreateSubdirectory("empty");
            var nonempty = root.CreateSubdirectory("nonempty");
            SystemFile.WriteAllText(System.IO.Path.Combine(nonempty.FullName, "file.txt"), "contents");
            Assert.False(Directory.TryDeleteEmpty(nonempty.FullName));
            Assert.False(Directory.TryDeleteEmpty(System.IO.Path.Combine(root.FullName, "missing")));
            Assert.True(Directory.TryDeleteEmpty(empty.FullName));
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

        var root = SystemDirectory.CreateTempSubdirectory("skycd-linked-directory-");
        try
        {
            var target = root.CreateSubdirectory("target");
            var link = System.IO.Path.Combine(root.FullName, "link");
            SystemDirectory.CreateSymbolicLink(link, target.FullName);
            Assert.False(Directory.TryDeleteEmpty(link));
            Assert.True(SystemDirectory.Exists(link));
            Assert.True(SystemDirectory.Exists(target.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
