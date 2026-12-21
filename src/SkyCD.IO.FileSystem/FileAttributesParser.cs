using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using FileAttributes = SkyCD.IO.FileSystem.Enums.FileAttributes;
using SystemFileAttributes = System.IO.FileAttributes;
using SystemPath = System.IO.Path;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem;

/// <summary>
/// Reads and maps file attributes across stored values and platform filesystem traits.
/// </summary>
public static class FileAttributesParser
{
    /// <summary>
    /// Parses an attribute bitmask from any integral CLR value, an enum value, or a decimal string.
    /// Readable text such as "ReadOnly, Archive" is not a mask and returns false.
    /// </summary>
    public static bool TryParse(object? value, out FileAttributes attributes)
    {
        switch (value)
        {
            case null:
                attributes = FileAttributes.None;
                return false;
            case uint parsed:
                attributes = (FileAttributes)parsed;
                return true;
            case int integer:
                attributes = (FileAttributes)unchecked((uint)integer);
                return true;
            case ulong wide:
                attributes = (FileAttributes)wide;
                return true;
            case long big:
                attributes = (FileAttributes)unchecked((ulong)big);
                return true;
            case ushort shortMask:
                attributes = (FileAttributes)shortMask;
                return true;
            case short shortValue:
                attributes = (FileAttributes)unchecked((uint)shortValue);
                return true;
            case byte byteMask:
                attributes = (FileAttributes)byteMask;
                return true;
            case sbyte signedByte:
                attributes = (FileAttributes)unchecked((uint)signedByte);
                return true;
            case Enum attributesValue:
                attributes = (FileAttributes)unchecked((ulong)Convert.ToInt64(attributesValue, CultureInfo.InvariantCulture));
                return true;
            case string text:
                var trimmed = text.Trim();
                if (trimmed.Length > 0 &&
                    trimmed.All(char.IsAsciiDigit) &&
                    ulong.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
                {
                    attributes = (FileAttributes)digits;
                    return true;
                }

                attributes = FileAttributes.None;
                return false;
            default:
                attributes = FileAttributes.None;
                return false;
        }
    }

    /// <summary>Maps the .NET file attributes reported on any platform.</summary>
    public static FileAttributes FromSystemFileAttributes(SystemFileAttributes systemAttributes) =>
        (FileAttributes)(ulong)(uint)systemAttributes;

    /// <summary>Maps Unix permission bits to executable and special-permission flags.</summary>
    public static FileAttributes FromUnixFileMode(UnixFileMode mode)
    {
        var attributes = FileAttributes.None;
        if ((mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0)
        {
            attributes |= FileAttributes.Executable;
        }

        if ((mode & (UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) == 0)
        {
            attributes |= FileAttributes.ReadOnly;
        }

        if (mode.HasFlag(UnixFileMode.SetUser)) attributes |= FileAttributes.SetUserId;
        if (mode.HasFlag(UnixFileMode.SetGroup)) attributes |= FileAttributes.SetGroupId;
        if (mode.HasFlag(UnixFileMode.StickyBit)) attributes |= FileAttributes.StickyBit;
        return attributes;
    }

    /// <summary>
    /// Maps Unix attributes gathered from platform metadata.
    /// <paramref name="isHiddenDotfile"/><c>, </c><paramref name="isSymbolicLink"/>,
    /// <paramref name="isImmutable"/> and <paramref name="isAppendOnly"/> cover traits that are not
    /// always exposed through <see cref="System.IO.FileAttributes"/> or <see cref="UnixFileMode"/>.
    /// </summary>
    public static FileAttributes FromUnixMetadata(
        SystemFileAttributes systemAttributes,
        UnixFileMode? unixMode = null,
        bool isHiddenDotfile = false,
        bool isSymbolicLink = false,
        bool isImmutable = false,
        bool isAppendOnly = false)
    {
        var attributes = FromSystemFileAttributes(systemAttributes) & ~FileAttributes.ReparsePoint;
        if (isHiddenDotfile) attributes |= FileAttributes.Hidden;
        if (isSymbolicLink) attributes |= FileAttributes.SymbolicLink;
        if (isImmutable) attributes |= FileAttributes.Immutable;
        if (isAppendOnly) attributes |= FileAttributes.AppendOnly;
        if (unixMode is { } mode) attributes |= FromUnixFileMode(mode);
        return attributes;
    }

    /// <summary>
    /// Reads the attributes of an existing path using the current platform's filesystem mapping.
    /// Returns false for empty, missing, inaccessible or unsupported paths.
    /// </summary>
    public static bool TryRead(string? path, out FileAttributes attributes)
    {
        attributes = FileAttributes.None;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var systemAttributes = SystemFile.GetAttributes(path);
            if (OperatingSystem.IsWindows())
            {
                attributes = FromSystemFileAttributes(systemAttributes);
                return true;
            }

            var trimmedPath = SystemPath.TrimEndingDirectorySeparator(path);
            var isHiddenDotfile = (systemAttributes & SystemFileAttributes.Hidden) != 0 ||
                SystemPath.GetFileName(trimmedPath).StartsWith(".", StringComparison.Ordinal);
            var isSymbolicLink = (systemAttributes & SystemFileAttributes.ReparsePoint) != 0;
            UnixFileMode? unixMode = null;
            try
            {
                unixMode = SystemFile.GetUnixFileMode(path);
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException or IOException or UnauthorizedAccessException)
            {
                // Permissions are an optional detail on filesystems that do not expose Unix modes.
            }

            attributes = FromUnixMetadata(systemAttributes, unixMode, isHiddenDotfile, isSymbolicLink);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                   or NotSupportedException or SecurityException)
        {
            return false;
        }
    }
}
