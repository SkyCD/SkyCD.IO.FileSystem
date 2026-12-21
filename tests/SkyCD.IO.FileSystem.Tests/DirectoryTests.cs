using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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
    public async Task RecursivelyDeletesDirectoriesAndTheirContents()
    {
        using var root = Directory.CreateTempDirectory();
        var nested = root.CreateSubdirectory("outer/inner");
        SystemFile.WriteAllText(System.IO.Path.Combine(nested, "file.txt"), "contents");

        await Directory.DeleteRecursiveAsync(root.GetFilePath("outer"));

        Assert.False(SystemDirectory.Exists(root.GetFilePath("outer")));
        Assert.True(SystemDirectory.Exists(root.Path));
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => Directory.DeleteRecursiveAsync(root.GetFilePath("outer")));
    }

    [Fact]
    public void RecursivelyDeletesReadOnlyFiles()
    {
        using var root = Directory.CreateTempDirectory();
        var folder = root.CreateSubdirectory("folder");
        var file = new FileInfo(System.IO.Path.Combine(folder, "readonly.txt"));
        SystemFile.WriteAllText(file.FullName, "contents");
        file.IsReadOnly = true;

        Directory.DeleteRecursive(folder);

        Assert.False(SystemDirectory.Exists(folder));
    }

    [Fact]
    public async Task RecursiveDeletionHonorsCancellationBeforeStarting()
    {
        using var root = Directory.CreateTempDirectory();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Directory.DeleteRecursiveAsync(root.Path, canceled.Token));
        Assert.True(SystemDirectory.Exists(root.Path));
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
