using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using SkyCD.IO.FileSystem.Exceptions;
using SkyCD.IO.FileSystem.Platform.Linux;
using IoPath = System.IO.Path;
using System.Threading.Tasks;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem;

public static class AuthorizedFile
{
    private const string MacAuthorizationScript = """
        on run commandArguments
            set commandLine to ""
            repeat with argument in commandArguments
                set commandLine to commandLine & " " & quoted form of (contents of argument)
            end repeat
            do shell script commandLine with administrator privileges
        end run
        """;

    /// <summary>
    /// Replaces a file with staged bytes. Both paths must be fully qualified.
    /// </summary>
    /// <param name="stagedFile">The existing staged input, owned by the caller.</param>
    /// <param name="destination">The file to replace.</param>
    /// <param name="authorizationCommand">
    /// The caller's command for relaunching with OS authorization. Pass null in the relaunch handler
    /// to perform the replacement with the current process's rights.
    /// </param>
    /// <param name="entryAssemblyPath">The caller's entry assembly when invoked through dotnet.</param>
    /// <returns>True when the destination was replaced.</returns>
    public static async Task<bool> ReplaceFileWithAuthorizationAsync(string stagedFile, string destination,
        string? authorizationCommand = null, string? entryAssemblyPath = null)
    {
        if (!IoPath.IsPathFullyQualified(stagedFile) || !IoPath.IsPathFullyQualified(destination))
            return false;

        if (authorizationCommand is null)
            return Commit(stagedFile, destination);

        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationCommand);
        if (OperatingSystem.IsLinux() &&
            await Task.Run(() => GvfsFileReplacement.TryCommit(stagedFile, destination)).ConfigureAwait(false) is { } gvfsResult)
        {
            return gvfsResult;
        }

        return await RunElevatedAsync(authorizationCommand, stagedFile, destination, entryAssemblyPath)
            .ConfigureAwait(false);
    }

    private static async Task<bool> RunElevatedAsync(string command, string stagedFile, string destination,
        string? entryAssemblyPath)
    {
        if (Environment.ProcessPath is not { } executable) return false;

        var startInfo = new ProcessStartInfo
        {
            WorkingDirectory = AppContext.BaseDirectory
        };
        if (OperatingSystem.IsWindows())
        {
            startInfo.FileName = executable;
            startInfo.UseShellExecute = true;
            startInfo.Verb = "runas";
        }
        else if (OperatingSystem.IsMacOS())
        {
            startInfo.FileName = "/usr/bin/osascript";
            startInfo.ArgumentList.Add("-e");
            startInfo.ArgumentList.Add(MacAuthorizationScript);
            startInfo.ArgumentList.Add("--");
            startInfo.ArgumentList.Add(executable);
        }
        else if (OperatingSystem.IsLinux())
        {
            startInfo.FileName = "/usr/bin/pkexec";
            startInfo.ArgumentList.Add("--disable-internal-agent");
            startInfo.ArgumentList.Add(executable);
        }

        else
        {
            return false;
        }

        if (IoPath.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(entryAssemblyPath) || !IoPath.IsPathFullyQualified(entryAssemblyPath))
                return false;
            startInfo.ArgumentList.Add(entryAssemblyPath);
        }

        startInfo.ArgumentList.Add(command);
        startInfo.ArgumentList.Add(stagedFile);
        startInfo.ArgumentList.Add(destination);

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null) return false;
            await process.WaitForExitAsync().ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Replaces a destination with staged bytes using the current process's rights.</summary>
    /// <exception cref="ArgumentException">Either path is relative or the destination has no parent directory.</exception>
    /// <exception cref="FileSystemWriteException">The replacement failed due to an I/O or access error.</exception>
    public static void ReplaceFile(string stagedFile, string destination)
    {
        if (!IoPath.IsPathFullyQualified(stagedFile))
            throw new ArgumentException("The staged file path must be fully qualified.", nameof(stagedFile));

        if (!IoPath.IsPathFullyQualified(destination) || IoPath.GetDirectoryName(destination) is not { } directory)
            throw new ArgumentException("The destination must be fully qualified and have a parent directory.", nameof(destination));

        try
        {
            Commit(stagedFile, destination, directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FileSystemWriteException(destination, ex);
        }
    }

    private static bool Commit(string stagedFile, string destination)
    {
        if (IoPath.GetDirectoryName(destination) is not { } directory)
            return false;

        try
        {
            Commit(stagedFile, destination, directory);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void Commit(string stagedFile, string destination, string directory)
    {

        var temporary = IoPath.Combine(directory, $".skycd-{Guid.NewGuid():N}.tmp");
        var createdTemporary = false;
        try
        {
            using var source = SystemFile.OpenRead(stagedFile);
            SystemDirectory.CreateDirectory(directory);
            using (var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                createdTemporary = true;
                source.CopyTo(target);
                target.Flush(flushToDisk: true);
            }

            SystemFile.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (createdTemporary) DeleteTemporaryFile(temporary);
        }
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            SystemFile.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cleanup is best effort. Preserve the outcome of the save.
        }
    }
}
