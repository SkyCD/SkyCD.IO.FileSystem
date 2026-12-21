using System;

using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a named temporary file path in a private directory.</summary>
public sealed class TemporaryFile : IDisposable
{
    private readonly TemporaryDirectory directory;

    internal TemporaryFile(TemporaryDirectory directory, string fileName)
    {
        this.directory = directory;
        Path = SystemPath.Combine(directory.Path, fileName);
    }

    public string Path { get; }

    public void Dispose() => directory.Dispose();
}
