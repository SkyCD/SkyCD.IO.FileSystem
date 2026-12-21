using System;
using System.IO;
using System.Threading;

using SystemDirectory = System.IO.Directory;
using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a private temporary directory and removes its contents on disposal.</summary>
public sealed class TemporaryDirectory : IDisposable
{
    private int disposed;

    internal TemporaryDirectory(string path) => Path = path;

    public string Path { get; }

    public static implicit operator string(TemporaryDirectory directory) => directory.Path;

    public override string ToString() => Path;

    /// <summary>Resolves a relative path lexically within the temporary directory.</summary>
    public string GetFilePath(string relativePath)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        var normalized = relativePath.Replace('\\', '/');
        if (SystemPath.IsPathRooted(normalized))
        {
            throw new ArgumentException("A relative workspace path is required.", nameof(relativePath));
        }

        var path = FileSystem.Path.ResolveUnderRoot(Path, normalized);
        if (FileSystem.Path.Comparer.Equals(FileSystem.Path.NormalizeAbsolute(path), Path))
        {
            throw new ArgumentException("A relative workspace path is required.", nameof(relativePath));
        }

        return path;
    }

    /// <summary>Creates a new file within the temporary directory.</summary>
    public System.IO.Stream CreateFile(string relativePath) =>
        File.OpenTemporaryWrite(GetFilePath(relativePath));

    /// <summary>Creates a directory within the temporary directory and returns its absolute path.</summary>
    public string CreateSubdirectory(string relativePath) =>
        SystemDirectory.CreateDirectory(GetFilePath(relativePath)).FullName;

    /// <summary>Attempts to remove the directory and its contents. Cleanup I/O and permission failures are ignored.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        try
        {
            var directory = new DirectoryInfo(Path);
            if (OperatingSystem.IsWindows() && directory.Exists &&
                (directory.Attributes & System.IO.FileAttributes.ReparsePoint) == 0)
            {
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    AttributesToSkip = System.IO.FileAttributes.ReparsePoint
                };
                foreach (var file in directory.EnumerateFiles("*", options))
                {
                    if (file.IsReadOnly)
                    {
                        file.IsReadOnly = false;
                    }
                }
            }

            directory.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Cleanup is best effort when a file is still held by another process.
        }
    }
}
