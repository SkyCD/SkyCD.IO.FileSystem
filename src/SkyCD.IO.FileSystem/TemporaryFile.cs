using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a named temporary file path in a private directory.</summary>
public sealed class TemporaryFile : IDisposable
{
    private readonly TemporaryDirectory directory;

    private TemporaryFile(TemporaryDirectory directory, string fileName)
    {
        this.directory = directory;
        Path = SystemPath.Combine(directory.Path, fileName);
    }

    public string Path { get; }

    /// <summary>Reserves a path for the specified file name. The caller creates the file when needed.</summary>
    public static TemporaryFile Create(string fileName, string prefix = "skycd-", string? parentDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName is "." or ".." || fileName.Contains('/') || fileName.Contains('\\') ||
            fileName.IndexOfAny(SystemPath.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A single file name is required.", nameof(fileName));
        }

        return new TemporaryFile(TemporaryDirectory.Create(prefix, parentDirectory), fileName);
    }

    /// <summary>Copies the remaining source bytes to a temporary file and leaves the source open.</summary>
    public static async Task<TemporaryFile> CopyFromAsync(System.IO.Stream source, string fileName,
        string prefix = "skycd-", string? parentDirectory = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var file = Create(fileName, prefix, parentDirectory);
        try
        {
            await using var target = new FileStream(file.Path, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    public void Dispose() => directory.Dispose();
}
