using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using SystemPath = System.IO.Path;
using SystemFile = System.IO.File;
using SystemFileAttributes = System.IO.FileAttributes;

namespace SkyCD.IO.FileSystem;

public static class File
{
    /// <summary>Checks that a nonempty name is a single filename using the platform's invalid filename characters.</summary>
    public static bool IsValidFileName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName) && fileName is not ("." or "..") &&
        !fileName.Contains('/') && !fileName.Contains('\\') &&
        fileName.IndexOfAny(SystemPath.GetInvalidFileNameChars()) < 0;

    /// <summary>Creates an empty temporary file at the supplied path with an open read/write stream.</summary>
    public static TemporaryFile CreateTempFile(string path) => new(path);

    /// <summary>Copies the remaining source bytes to a temporary file, rewinds its stream and leaves the source open.</summary>
    public static async Task<TemporaryFile> CopyToTempFileAsync(System.IO.Stream source, string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var file = CreateTempFile(path);
        try
        {
            await source.CopyToAsync(file.Stream, cancellationToken).ConfigureAwait(false);
            await file.Stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            file.Stream.Position = 0;
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    internal static FileStream OpenTemporaryWrite(string path, FileAccess access = FileAccess.Write,
        FileShare share = FileShare.None, FileOptions options = FileOptions.None)
    {
        var stream = new FileStream(path, FileMode.CreateNew, access, share, bufferSize: 81920, options);
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var attributes = SystemFile.GetAttributes(stream.SafeFileHandle);
                SystemFile.SetAttributes(stream.SafeFileHandle,
                    (attributes & ~SystemFileAttributes.Normal) | SystemFileAttributes.Temporary);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // The temporary attribute is an optimization and may be unsupported by the filesystem.
            }
        }

        return stream;
    }
}
