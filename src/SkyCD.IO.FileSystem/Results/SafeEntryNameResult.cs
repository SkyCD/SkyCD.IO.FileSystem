namespace SkyCD.IO.FileSystem.Results;

/// <summary>The result of requiring a normalized entry name to be safe.</summary>
/// <param name="Success">Whether the input supplied a name that meets the selected rules.</param>
/// <param name="Normalized">The normalized name. Use it for extraction only when successful.</param>
public readonly record struct SafeEntryNameResult(bool Success, string Normalized);
