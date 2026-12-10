using System.IO;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>The resolved destination is outside the supplied root.</summary>
public sealed class PathOutsideRootException(string root, string fullPath)
    : IOException($"The resolved path '{fullPath}' is outside the root '{root}'.")
{
    public string Root { get; } = root;
    public string FullPath { get; } = fullPath;
}
