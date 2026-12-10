using System;

namespace SkyCD.IO.FileSystem.Enums;

/// <summary>Per-format deviations from the default package entry path rules.</summary>
[Flags]
public enum EntryPathRules
{
    /// <summary>Treats "." and ".." segments as unsafe and otherwise keeps every segment.</summary>
    None = 0,

    /// <summary>Drops "." segments and only reports ".." traversal as unsafe.</summary>
    SkipCurrentDirectorySegments = 1,

    /// <summary>Treats segments containing control characters as unsafe in addition to "." and "..".</summary>
    RejectControlCharacters = 2
}
