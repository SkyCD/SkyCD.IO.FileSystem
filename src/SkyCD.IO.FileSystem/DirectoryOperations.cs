using System.IO;
using System.Linq;

namespace SkyCD.IO.FileSystem;

public static class DirectoryOperations
{
    /// <summary>Deletes an existing empty directory without following a symbolic link or reparse point.</summary>
    /// <returns>True when the directory was deleted. False for a missing, nonempty or linked directory, or an I/O failure.</returns>
    public static bool TryDeleteEmpty(string path)
    {
        try
        {
            if (!Directory.Exists(path) || (File.GetAttributes(path) & System.IO.FileAttributes.ReparsePoint) != 0 ||
                Directory.EnumerateFileSystemEntries(path).Any())
            {
                return false;
            }

            Directory.Delete(path, recursive: false);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
