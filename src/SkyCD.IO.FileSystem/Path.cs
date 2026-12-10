using System;
using System.Collections.Generic;
using System.IO;
using SkyCD.IO.FileSystem.Enums;
using SkyCD.IO.FileSystem.Results;

using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>
/// Normalizes archive entry names and checks resolved paths lexically.
/// </summary>
public static class Path
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    /// <summary>
    /// Normalizes a raw entry path to forward slashes. <c>Success</c> is false when the entry has no path.
    /// <c>Safe</c> is <c>false</c> when the path is absolute, drive-qualified, or contains traversal
    /// segments.
    /// </summary>
    public static EntryNameResult TryNormalizeEntryName(string? raw,
        EntryPathRules rules = EntryPathRules.None)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new(false, string.Empty, false);
        }

        var candidate = raw.Replace('\\', '/').Trim();
        if (candidate.Length == 0)
        {
            return new(false, string.Empty, false);
        }

        if (SystemPath.IsPathRooted(candidate) || candidate.StartsWith('/') || candidate.Contains(':'))
        {
            return new(true, candidate.Trim('/'), false);
        }

        var segments = candidate.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return new(false, string.Empty, false);
        }

        var safeSegments = new List<string>(segments.Length);
        foreach (var segment in segments)
        {
            if (segment == "." && rules.HasFlag(EntryPathRules.SkipCurrentDirectorySegments))
            {
                continue;
            }

            if (segment is "." or ".."
                || (rules.HasFlag(EntryPathRules.RejectControlCharacters) && HasControlCharacter(segment)))
            {
                return new(true, string.Join('/', segments), false);
            }

            safeSegments.Add(segment);
        }

        var normalized = string.Join('/', safeSegments);
        return new(true, normalized, normalized.Length > 0);
    }

    /// <summary>True only when the raw path normalizes and is safe.</summary>
    public static SafeEntryNameResult TryNormalizeSafeEntryName(string? raw,
        EntryPathRules rules = EntryPathRules.None)
    {
        var (success, normalized, safe) = TryNormalizeEntryName(raw, rules);
        return new(success && safe, normalized);
    }

    /// <summary>
    /// Resolves a normalized, safe entry path under <paramref name="root"/> and verifies containment.
    /// Set <paramref name="suppressErrors"/> to report failure instead of propagating invalid path errors.
    /// </summary>
    public static PathResolutionResult TryResolveUnderRoot(string root, string normalized,
        bool suppressErrors = false)
    {
        string fullPath;
        try
        {
            fullPath = SystemPath.GetFullPath(SystemPath.Combine(root, normalized));
        }
        catch (Exception exception) when (suppressErrors
                                          && exception is ArgumentException or NotSupportedException
                                              or PathTooLongException)
        {
            return new(false, string.Empty);
        }

        var rootWithSeparator = SystemPath.EndsInDirectorySeparator(root)
            ? root
            : root + SystemPath.DirectorySeparatorChar;

        var contained = fullPath.StartsWith(rootWithSeparator, PathComparison)
                        || string.Equals(fullPath, root, PathComparison);
        return new(contained, fullPath);
    }

    private static bool HasControlCharacter(string segment)
    {
        foreach (var character in segment)
        {
            if (char.IsControl(character))
            {
                return true;
            }
        }

        return false;
    }
}
