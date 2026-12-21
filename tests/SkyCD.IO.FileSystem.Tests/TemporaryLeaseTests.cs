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
    public void DisposingTemporaryDirectoryClosesAllItsFiles()
    {
        using var root = Directory.CreateTempDirectory();
        using var workspace = Directory.CreateTempDirectory("workspace-", root.Path);
        using var nested = Directory.CreateTempDirectory("nested-", workspace.Path);
        using var sibling = Directory.CreateTempDirectory("sibling-", root.Path);
        using var directFile = File.CreateTempFile(workspace.GetFilePath("direct.bin"));
        using var nestedFile = File.CreateTempFile(nested.GetFilePath("nested.bin"));
        using var rawStream = workspace.CreateFile("raw.bin");
        using var siblingFile = File.CreateTempFile(sibling.GetFilePath("sibling.bin"));
        directFile.Stream.WriteByte(1);
        nestedFile.Stream.WriteByte(2);
        rawStream.WriteByte(3);

        workspace.Dispose();

        Assert.False(directFile.Stream.CanWrite);
        Assert.False(nestedFile.Stream.CanWrite);
        Assert.False(rawStream.CanWrite);
        Assert.False(SystemDirectory.Exists(workspace.Path));
        Assert.Throws<ObjectDisposedException>(() => nested.GetFilePath("another.bin"));
        Assert.True(siblingFile.Stream.CanWrite);
        Assert.True(SystemDirectory.Exists(sibling.Path));
    }

    [Fact]
    public void ConvertsTemporaryLeasesToTheirPaths()
    {
        using var directory = Directory.CreateTempDirectory();
        using var file = File.CreateTempFile(directory.GetFilePath("file.txt"));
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
    [InlineData(null)]
    [InlineData("")]
    [InlineData("../file")]
    [InlineData("folder\\file")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(" ")]
    [InlineData("invalid\0name")]
    public void RejectsInvalidSingleFileNames(string? name)
    {
        Assert.False(File.IsValidFileName(name));
    }

    [Theory]
    [InlineData("file.txt")]
    [InlineData("hello world.txt")]
    [InlineData(".hidden")]
    public void AcceptsValidSingleFileNames(string name)
    {
        Assert.True(File.IsValidFileName(name));
    }

    [Fact]
    public void CreatesEmptyFileWithOpenStreamAndOnlyDeletesThatFile()
    {
        using var root = Directory.CreateTempDirectory();
        var path = root.GetFilePath("input.txt");
        var sibling = root.GetFilePath("sibling.txt");
        SystemFile.WriteAllText(sibling, "keep");
        var file = File.CreateTempFile(path);
        Assert.Equal(path, file.Path);
        Assert.True(SystemFile.Exists(path));
        Assert.Equal(0, file.Stream.Length);
        file.Stream.WriteByte(42);
        file.Stream.Position = 0;
        Assert.Equal(42, file.Stream.ReadByte());
        file.Dispose();
        file.Dispose();
        Assert.False(SystemFile.Exists(path));
        Assert.False(file.Stream.CanRead);
        Assert.True(SystemDirectory.Exists(root.Path));
        Assert.Equal("keep", SystemFile.ReadAllText(sibling));
    }

    [Fact]
    public void RefusesToOverwriteExistingFilesOrCreateParentDirectories()
    {
        using var root = Directory.CreateTempDirectory();
        var existing = root.GetFilePath("existing.txt");
        SystemFile.WriteAllText(existing, "keep");
        Assert.ThrowsAny<IOException>(() => File.CreateTempFile(existing));
        Assert.Equal("keep", SystemFile.ReadAllText(existing));
        var missing = root.GetFilePath("missing/input.txt");
        Assert.ThrowsAny<IOException>(() => File.CreateTempFile(missing));
        Assert.False(SystemDirectory.Exists(SystemPath.GetDirectoryName(missing)!));
    }

    [Fact]
    public async Task CopiesRemainingBytesAndLeavesSourceOpen()
    {
        using var root = Directory.CreateTempDirectory();
        using var source = new MemoryStream([1, 2, 3]);
        source.Position = 1;
        using var file = await File.CopyToTempFileAsync(source, root.GetFilePath("copy.bin"));
        Assert.Equal(0, file.Stream.Position);
        Assert.Equal(2, file.Stream.ReadByte());
        Assert.Equal(3, file.Stream.ReadByte());
        Assert.Equal(-1, file.Stream.ReadByte());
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

        using var named = File.CreateTempFile(directory.GetFilePath("named.bin"));
        using var source = new MemoryStream([3]);
        using var copied = await File.CopyToTempFileAsync(source, directory.GetFilePath("copy.bin"));
        var temporary = System.IO.FileAttributes.Temporary;
        Assert.Equal(OperatingSystem.IsWindows(), SystemFile.GetAttributes(directory.GetFilePath("workspace.bin")).HasFlag(temporary));
        Assert.Equal(OperatingSystem.IsWindows(), SystemFile.GetAttributes(named.Stream.SafeFileHandle).HasFlag(temporary));
        Assert.Equal(OperatingSystem.IsWindows(), SystemFile.GetAttributes(copied.Stream.SafeFileHandle).HasFlag(temporary));
    }

    [Fact]
    public async Task CopyFailureOrCancellationLeavesNoTemporaryFile()
    {
        using var root = Directory.CreateTempDirectory();
        using var source = new MemoryStream([1, 2, 3]);
        source.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => File.CopyToTempFileAsync(source, root.GetFilePath("failed.bin")));
        Assert.Empty(SystemDirectory.EnumerateFileSystemEntries(root.Path));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        using var readable = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => File.CopyToTempFileAsync(readable,
            root.GetFilePath("cancelled.bin"), cancellationToken: canceled.Token));
        Assert.Empty(SystemDirectory.EnumerateFileSystemEntries(root.Path));
    }
}
