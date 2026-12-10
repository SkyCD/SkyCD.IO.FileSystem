using System;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>The entry name failed the selected safety rules.</summary>
public sealed class UnsafeEntryNameException(string entryName)
    : ArgumentException($"The entry name '{entryName}' is unsafe.")
{
    public string EntryName { get; } = entryName;
}
