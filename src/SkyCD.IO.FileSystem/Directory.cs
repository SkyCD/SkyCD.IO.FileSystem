using System.IO;
using System.Linq;

using SystemDirectory = System.IO.Directory;

namespace SkyCD.IO.FileSystem;

public static class Directory
{
    /// <summary>Deletes an existing empty directory without following a symbolic link or reparse point.</summary>
    /// <returns>True when the directory was deleted. False for a missing, nonempty or linked directory, or an I/O failure.</returns>
    public static bool TryDeleteEmpty(string path)
    {
        try
        {
            if (!SystemDirectory.Exists(path) || (File.GetAttributes(path) & System.IO.FileAttributes.ReparsePoint) != 0 ||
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
