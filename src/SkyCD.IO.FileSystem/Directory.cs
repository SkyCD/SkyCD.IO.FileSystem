using System;
using System.IO;
using System.Linq;

using SystemDirectory = System.IO.Directory;
using SystemPath = System.IO.Path;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem;

public static class Directory
{
    /// <summary>Creates a unique directory in the system temporary directory or a specified existing parent.</summary>
    public static TemporaryDirectory CreateTempDirectory(string prefix = "skycd-", string? parentDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        if (prefix.Contains('/') || prefix.Contains('\\') || prefix.IndexOfAny(SystemPath.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A directory name prefix is required.", nameof(prefix));
        }

        if (parentDirectory is null)
        {
            return new TemporaryDirectory(SystemDirectory.CreateTempSubdirectory(prefix).FullName);
        }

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
        return new TemporaryDirectory(directory.FullName);
    }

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
