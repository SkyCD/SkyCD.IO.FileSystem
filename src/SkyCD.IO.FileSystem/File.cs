using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

public static class File
{
    /// <summary>Reserves a path for the specified file name. The caller creates the file when needed.</summary>
    public static TemporaryFile CreateTempFile(string fileName, string prefix = "skycd-", string? parentDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName is "." or ".." || fileName.Contains('/') || fileName.Contains('\\') ||
            fileName.IndexOfAny(SystemPath.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A single file name is required.", nameof(fileName));
        }

        return new TemporaryFile(Directory.CreateTempDirectory(prefix, parentDirectory), fileName);
    }

    /// <summary>Copies the remaining source bytes to a temporary file and leaves the source open.</summary>
    public static async Task<TemporaryFile> CopyToTempFileAsync(System.IO.Stream source, string fileName,
        string prefix = "skycd-", string? parentDirectory = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var file = CreateTempFile(fileName, prefix, parentDirectory);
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
}
