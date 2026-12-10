namespace SkyCD.IO.FileSystem.Results;

/// <summary>The normalized display name and its extraction safety classification.</summary>
/// <param name="Normalized">The normalized name, including names unsafe for extraction.</param>
/// <param name="Safe">Whether the name meets the selected entry-name rules.</param>
public readonly record struct EntryNameResult(string Normalized, bool Safe);
