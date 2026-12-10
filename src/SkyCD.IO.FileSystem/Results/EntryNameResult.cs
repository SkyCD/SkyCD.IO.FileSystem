namespace SkyCD.IO.FileSystem.Results;

/// <summary>The normalized display name and its extraction safety classification.</summary>
/// <param name="Success">Whether the input supplied an entry name.</param>
/// <param name="Normalized">The normalized name, including names unsafe for extraction.</param>
/// <param name="Safe">Whether the name meets the selected entry-name rules.</param>
public readonly record struct EntryNameResult(bool Success, string Normalized, bool Safe);
