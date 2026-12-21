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

    /// <summary>Deletes a directory and its contents on a background thread.</summary>
    /// <remarks>Cancellation prevents the deletion from starting; a started deletion runs to completion.</remarks>
    public static Task DeleteRecursiveAsync(string path, CancellationToken cancellationToken = default) =>
        Task.Run(() => SystemDirectory.Delete(path, recursive: true), cancellationToken);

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
