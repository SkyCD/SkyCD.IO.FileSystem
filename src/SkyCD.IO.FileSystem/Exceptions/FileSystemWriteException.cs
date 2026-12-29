using System;
using System.IO;
using System.Security;
using SkyCD.IO.FileSystem.Platform.Windows;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>A write failure with the affected path and optional platform diagnostics.</summary>
public class FileSystemWriteException(string path, Exception? innerException = null)
    : IOException($"Cannot write to '{path}'.", innerException)
{
    public string Path { get; } = path;

    /// <summary>Whether access was denied while the Windows process was running below Medium integrity.</summary>
    public bool IsWindowsProcessBelowMediumIntegrity { get; } = HasLowIntegrity(innerException);

    private static bool HasLowIntegrity(Exception? innerException)
    {
        if (innerException?.GetBaseException() is not UnauthorizedAccessException || !OperatingSystem.IsWindows())
            return false;

        try
        {
            return WindowsProcessIntegrity.IsBelowMedium();
        }
        catch (SecurityException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
