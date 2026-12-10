namespace SkyCD.IO.FileSystem.Results;

/// <summary>The result of checking a resolved destination against a root.</summary>
/// <param name="Success">Whether the destination resolves lexically within the root.</param>
/// <param name="FullPath">The resolved destination, or an empty string on a suppressed path error.</param>
public readonly record struct PathResolutionResult(bool Success, string FullPath);
