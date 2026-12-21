using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem;

public static class Directory
{
    /// <summary>Creates a unique directory in the system temporary directory or a specified existing parent.</summary>
    public static TemporaryDirectory CreateTempDirectory(string prefix = "skycd-", string? parentDirectory = null) =>
        new(prefix, parentDirectory);

    /// <summary>Deletes a directory and its contents, clearing read-only file attributes on Windows.</summary>
    public static void DeleteRecursive(string path)
    {
        var directory = new DirectoryInfo(path);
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

    /// <summary>Deletes a directory and its contents on a background thread.</summary>
    /// <remarks>Cancellation prevents the deletion from starting; a started deletion runs to completion.</remarks>
    public static Task DeleteRecursiveAsync(string path, CancellationToken cancellationToken = default) =>
        Task.Run(() => DeleteRecursive(path), cancellationToken);

    /// <summary>Deletes an existing empty directory without following a symbolic link or reparse point.</summary>
    /// <returns>True when the directory was deleted. False for a missing, nonempty or linked directory, or an I/O failure.</returns>
    public static bool TryDeleteEmpty(string path)
    {
        try
        {
            if (!SystemDirectory.Exists(path) || (SystemFile.GetAttributes(path) & System.IO.FileAttributes.ReparsePoint) != 0 ||
                SystemDirectory.EnumerateFileSystemEntries(path).Any())
            {
                return false;
            }

            SystemDirectory.Delete(path, recursive: false);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
