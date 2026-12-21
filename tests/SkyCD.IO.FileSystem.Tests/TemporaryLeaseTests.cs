using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;

using SystemDirectory = System.IO.Directory;
using SystemPath = System.IO.Path;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class TemporaryLeaseTests
{
    [Fact]
    public void CreatesUniquePrivateDirectoriesAndCleansUpContents()
    {
        using var root = Directory.CreateTempDirectory();
        var workspace = Directory.CreateTempDirectory("workspace-", root.Path);
        using var other = Directory.CreateTempDirectory("workspace-", root.Path);
        Assert.NotEqual(workspace.Path, other.Path);
        Assert.Equal(root.Path, SystemPath.GetDirectoryName(workspace.Path));
        var subdirectory = workspace.CreateSubdirectory("nested/child");
        var file = workspace.GetFilePath("nested/child/data.txt");
        Assert.Equal(SystemPath.Combine(subdirectory, "data.txt"), file);
        using (var stream = workspace.CreateFile("nested/child/data.txt"))
        {
            stream.WriteByte(42);
        }

        Assert.Equal(new byte[] { 42 }, SystemFile.ReadAllBytes(file));
        Assert.Throws<IOException>(() => workspace.CreateFile("nested/child/data.txt"));
        workspace.Dispose();
        workspace.Dispose();
        Assert.False(SystemDirectory.Exists(workspace.Path));
        Assert.True(SystemDirectory.Exists(other.Path));
        Assert.Throws<ObjectDisposedException>(() => workspace.GetFilePath("file.txt"));
    }

    [Fact]
    public void ConvertsTemporaryLeasesToTheirPaths()
    {
        using var directory = Directory.CreateTempDirectory();
        using var file = File.CreateTempFile("file.txt");
        string directoryPath = directory;
        string filePath = file;
        Assert.Equal(directory.Path, directoryPath);
        Assert.Equal(file.Path, filePath);
        Assert.Equal(directory.Path, (string)directory);
        Assert.Equal(file.Path, (string)file);
        Assert.Equal(directory.Path, directory.ToString());
        Assert.Equal(file.Path, file.ToString());
        Assert.True(SystemDirectory.Exists(directory));
        Assert.True(SystemFile.Exists(file));
    }

    [Fact]
    public void RejectsPathsOutsideTemporaryDirectory()
    {
        using var workspace = Directory.CreateTempDirectory();
        Assert.Throws<PathOutsideRootException>(() => workspace.GetFilePath("../escape"));
        Assert.Throws<PathOutsideRootException>(() => workspace.CreateFile("..\\escape"));
        Assert.Throws<ArgumentException>(() => workspace.GetFilePath(workspace.Path));
        Assert.Throws<ArgumentException>(() => workspace.CreateSubdirectory("."));
        Assert.Throws<ArgumentException>(() => workspace.CreateSubdirectory("./"));
    }

    [Theory]
    [InlineData("../file")]
    [InlineData("folder\\file")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(" ")]
    public void RejectsInvalidTemporaryFileNames(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => File.CreateTempFile(name));
    }

    [Fact]
    public void CreatesEmptyNamedFileImmediately()
    {
        var file = File.CreateTempFile("input.txt");
        var directory = SystemPath.GetDirectoryName(file.Path)!;
        Assert.True(SystemDirectory.Exists(directory));
        Assert.True(SystemFile.Exists(file.Path));
        Assert.Empty(SystemFile.ReadAllBytes(file.Path));
        using (var stream = SystemFile.OpenWrite(file.Path))
        {
            stream.WriteByte(42);
        }

        Assert.Equal(new byte[] { 42 }, SystemFile.ReadAllBytes(file.Path));
        file.Dispose();
        Assert.False(SystemDirectory.Exists(directory));
    }

    [Fact]
    public void FailedFileCreationRemovesPrivateDirectory()
    {
        using var root = Directory.CreateTempDirectory();
        Assert.ThrowsAny<IOException>(() => File.CreateTempFile(new string('x', 1024), parentDirectory: root.Path));
        Assert.Empty(SystemDirectory.EnumerateFileSystemEntries(root.Path));
    }

    [Fact]
    public async Task CopiesRemainingBytesAndLeavesSourceOpen()
    {
        using var source = new MemoryStream([1, 2, 3]);
        source.Position = 1;
        using var file = await File.CopyToTempFileAsync(source, "copy.bin");
        Assert.Equal(new byte[] { 2, 3 }, SystemFile.ReadAllBytes(file.Path));
        Assert.True(source.CanRead);
        Assert.Equal(3, source.Position);
    }

    [Fact]
    public async Task MarksCreatedFilesAsTemporaryOnWindows()
    {
        using var directory = Directory.CreateTempDirectory();
        using (var stream = directory.CreateFile("workspace.bin"))
        {
            stream.WriteByte(1);
        }

        using var named = File.CreateTempFile("named.bin");

        using var source = new MemoryStream([3]);
        using var copied = await File.CopyToTempFileAsync(source, "copy.bin");
        foreach (var path in new[] { directory.GetFilePath("workspace.bin"), named.Path, copied.Path })
        {
            Assert.Equal(OperatingSystem.IsWindows(),
                SystemFile.GetAttributes(path).HasFlag(System.IO.FileAttributes.Temporary));
        }
    }

    [Fact]
    public async Task CopyFailureOrCancellationLeavesNoTemporaryDirectory()
    {
        using var root = Directory.CreateTempDirectory();
        using var source = new MemoryStream([1, 2, 3]);
        source.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => File.CopyToTempFileAsync(source, "failed.bin", parentDirectory: root.Path));
        Assert.Empty(SystemDirectory.EnumerateFileSystemEntries(root.Path));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        using var readable = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => File.CopyToTempFileAsync(readable, "cancelled.bin",
            parentDirectory: root.Path, cancellationToken: canceled.Token));
        Assert.Empty(SystemDirectory.EnumerateFileSystemEntries(root.Path));
    }
}
