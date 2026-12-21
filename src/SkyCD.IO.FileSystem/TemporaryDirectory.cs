using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

using SystemDirectory = System.IO.Directory;
using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a private temporary directory and removes its contents on disposal.</summary>
public sealed class TemporaryDirectory : IDisposable
{
    // Creation, registration and disposal are serialized so a file cannot be opened during its owner's cleanup.
    internal static readonly object OwnershipGate = new();
    private static readonly List<WeakReference<TemporaryDirectory>> ActiveDirectories = [];

    private readonly TemporaryDirectory? owner;
    private readonly HashSet<TemporaryDirectory> children = [];
    private readonly HashSet<TemporaryFile> files = [];
    private int disposed;

    internal TemporaryDirectory(string prefix, string? parentDirectory)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        if (prefix.Contains('/') || prefix.Contains('\\') || prefix.IndexOfAny(SystemPath.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A directory name prefix is required.", nameof(prefix));
        }

        lock (OwnershipGate)
        {
            if (parentDirectory is null)
            {
                Path = SystemDirectory.CreateTempSubdirectory(prefix).FullName;
            }
            else
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(parentDirectory);
                var parent = new DirectoryInfo(parentDirectory);
                if (!parent.Exists)
                {
                    throw new DirectoryNotFoundException(parent.FullName);
                }

                var path = SystemPath.Combine(parent.FullName, prefix + Guid.NewGuid().ToString("N"));
                var directory = OperatingSystem.IsWindows()
                    ? SystemDirectory.CreateDirectory(path)
                    : SystemDirectory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                Path = directory.FullName;
            }

            owner = FindOwner(Path);
            owner?.children.Add(this);
            ActiveDirectories.Add(new WeakReference<TemporaryDirectory>(this));
        }
    }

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
    public System.IO.Stream CreateFile(string relativePath)
    {
        lock (OwnershipGate)
        {
            return new TemporaryFile(GetFilePath(relativePath), FileAccess.Write, FileShare.None, FileOptions.None).Stream;
        }
    }

    /// <summary>Creates a directory within the temporary directory and returns its absolute path.</summary>
    public string CreateSubdirectory(string relativePath)
    {
        lock (OwnershipGate)
        {
            return SystemDirectory.CreateDirectory(GetFilePath(relativePath)).FullName;
        }
    }

    internal static TemporaryDirectory? RegisterFile(TemporaryFile file)
    {
        var owner = FindOwner(file.Path);
        owner?.files.Add(file);
        return owner;
    }

    private static TemporaryDirectory? FindOwner(string path)
    {
        TemporaryDirectory? owner = null;
        for (var index = ActiveDirectories.Count - 1; index >= 0; index--)
        {
            if (!ActiveDirectories[index].TryGetTarget(out var directory))
            {
                ActiveDirectories.RemoveAt(index);
                continue;
            }

            if (directory.ContainsPath(path) && (owner is null || directory.Path.Length > owner.Path.Length))
            {
                owner = directory;
            }
        }

        return owner;
    }

    internal void ReleaseFile(TemporaryFile file) => files.Remove(file);

    private bool ContainsPath(string path) =>
        path.Length > Path.Length && path[Path.Length] == SystemPath.DirectorySeparatorChar &&
        FileSystem.Path.Comparer.Equals(path[..Path.Length], Path);

    /// <summary>Closes all owned temporary files and attempts to remove the directory and its contents.</summary>
    public void Dispose()
    {
        lock (OwnershipGate)
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }

            ActiveDirectories.RemoveAll(reference => !reference.TryGetTarget(out var directory) || ReferenceEquals(directory, this));
            owner?.children.Remove(this);
            foreach (var child in children.ToArray())
            {
                child.Dispose();
            }

            foreach (var file in files.ToArray())
            {
                try
                {
                    file.Dispose();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Continue closing the remaining files if a stream fails during disposal.
                }
            }

            try
            {
                Directory.DeleteRecursive(Path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Cleanup is best effort when a file is still held by another process.
            }
        }
    }
}
