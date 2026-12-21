using System;
using System.IO;
using System.Threading;

using SystemFile = System.IO.File;
using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a temporary file and its open read/write stream.</summary>
public sealed class TemporaryFile : IDisposable
{
    private readonly TemporaryDirectory? owner;
    private int disposed;

    internal TemporaryFile(string path, FileAccess access = FileAccess.ReadWrite,
        FileShare share = FileShare.ReadWrite | FileShare.Delete, FileOptions options = FileOptions.Asynchronous)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = SystemPath.GetFullPath(path);
        lock (TemporaryDirectory.OwnershipGate)
        {
            Stream = File.OpenTemporaryWrite(Path, access, share, options);
            owner = TemporaryDirectory.RegisterFile(this);
        }
    }

    public string Path { get; }

    public FileStream Stream { get; }

    public static implicit operator string(TemporaryFile file) => file.Path;

    public override string ToString() => Path;

    /// <summary>Closes the stream and attempts to delete the owned file.</summary>
    public void Dispose()
    {
        lock (TemporaryDirectory.OwnershipGate)
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }

            try
            {
                Stream.Dispose();
            }
            finally
            {
                owner?.ReleaseFile(this);
                try
                {
                    SystemFile.Delete(Path);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Cleanup is best effort when a file is still held by another process.
                }
            }
        }
    }
}
