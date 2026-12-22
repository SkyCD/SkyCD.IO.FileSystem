using System;
using System.Collections.Generic;
using System.IO;
using SkyCD.IO.FileSystem.Enums;
using SkyCD.IO.FileSystem.Exceptions;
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

    /// <summary>Compares local paths using Windows case folding and ordinal comparison elsewhere.</summary>
    public static StringComparer Comparer { get; } = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    /// <summary>Splits either slash direction, trimming segments and discarding empty segments.</summary>
    /// <remarks>Preserves dot segments and drive prefixes for callers that interpret catalog paths.</remarks>
    public static string[] SplitSegments(string path) =>
        path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Normalizes a file extension for case-insensitive lookup, removing leading dots and surrounding whitespace.
    /// Preserves compound extensions and returns an empty string for invalid path characters.
    /// </summary>
    public static string NormalizeExtension(string? extension)
    {
        var normalized = (extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
        return normalized.AsSpan().ContainsAny('/', '\\', '\0') ? string.Empty : normalized;
    }

    /// <summary>Resolves a local path to an absolute path without a trailing directory separator, except at a root.</summary>
    public static string NormalizeAbsolute(string path) =>
        SystemPath.TrimEndingDirectorySeparator(SystemPath.GetFullPath(path));

    /// <summary>Splits a platform-separated path list into distinct normalized absolute paths in input order.</summary>
    public static IReadOnlyList<string> SplitPathList(string? paths)
    {
        if (string.IsNullOrWhiteSpace(paths))
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(Comparer);
        foreach (var part in paths.Split(SystemPath.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = NormalizeAbsolute(part);
            if (seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    /// <summary>
    /// Normalizes a raw entry path to forward slashes.
    /// <c>Safe</c> is <c>false</c> when the path is absolute, drive-qualified, or contains traversal
    /// segments.
    /// </summary>
    /// <exception cref="EmptyEntryNameException">The input is empty or whitespace.</exception>
    public static EntryNameResult NormalizeEntryName(string? raw,
        EntryPathRules rules = EntryPathRules.None)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new EmptyEntryNameException();
        }

        var candidate = raw.Replace('\\', '/').Trim();
        if (SystemPath.IsPathRooted(candidate) || candidate.StartsWith('/') || candidate.Contains(':'))
        {
            return new(candidate.Trim('/'), false);
        }

        var segments = candidate.Split('/', StringSplitOptions.RemoveEmptyEntries);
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
                return new(string.Join('/', segments), false);
            }

            safeSegments.Add(segment);
        }

        var normalized = string.Join('/', safeSegments);
        return new(normalized, normalized.Length > 0);
    }

    /// <summary>Normalizes an entry name and requires it to meet the selected safety rules.</summary>
    /// <exception cref="EmptyEntryNameException">The input is empty or whitespace.</exception>
    /// <exception cref="UnsafeEntryNameException">The entry name is unsafe.</exception>
    public static string NormalizeSafeEntryName(string? raw, EntryPathRules rules = EntryPathRules.None)
    {
        var (normalized, safe) = NormalizeEntryName(raw, rules);
        return safe ? normalized : throw new UnsafeEntryNameException(raw!);
    }

    /// <summary>Resolves an entry path under <paramref name="root"/> and verifies lexical containment.</summary>
    /// <exception cref="PathOutsideRootException">The resolved path is outside the root.</exception>
    public static string ResolveUnderRoot(string root, string normalized)
    {
        var fullPath = SystemPath.GetFullPath(SystemPath.Combine(root, normalized));
        var rootWithSeparator = SystemPath.EndsInDirectorySeparator(root)
            ? root
            : root + SystemPath.DirectorySeparatorChar;

        if (!fullPath.StartsWith(rootWithSeparator, PathComparison)
            && !string.Equals(fullPath, root, PathComparison))
        {
            throw new PathOutsideRootException(root, fullPath);
        }

        return fullPath;
    }

    /// <summary>
    /// Resolves an entry path under the root, returning <see langword="null"/> for a destination outside it.
    /// Set <paramref name="skipInvalidPaths"/> to also return <see langword="null"/> for malformed paths.
    /// </summary>
    public static string? ResolveUnderRootOrNull(string root, string normalized, bool skipInvalidPaths = false)
    {
        try
        {
            return ResolveUnderRoot(root, normalized);
        }
        catch (PathOutsideRootException)
        {
            return null;
        }
        catch (Exception exception) when (skipInvalidPaths
                                          && exception is ArgumentException or NotSupportedException
                                              or PathTooLongException)
        {
            return null;
        }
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
