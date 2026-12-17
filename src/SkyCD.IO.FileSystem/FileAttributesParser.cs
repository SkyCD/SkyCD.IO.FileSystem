using System;
using System.Globalization;
using System.Linq;
using SkyCD.IO.FileSystem.Enums;

namespace SkyCD.IO.FileSystem;

/// <summary>
/// Reads Windows file-attribute bitmasks from stored values.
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
                attributes = (FileAttributes)unchecked((uint)wide);
                return true;
            case long big:
                attributes = (FileAttributes)unchecked((uint)big);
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
                attributes = (FileAttributes)unchecked((uint)Convert.ToInt64(attributesValue, CultureInfo.InvariantCulture));
                return true;
            case string text:
                var trimmed = text.Trim();
                if (trimmed.Length > 0 &&
                    trimmed.All(char.IsAsciiDigit) &&
                    ulong.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
                {
                    attributes = (FileAttributes)unchecked((uint)digits);
                    return true;
                }

                attributes = FileAttributes.None;
                return false;
            default:
                attributes = FileAttributes.None;
                return false;
        }
    }
}
