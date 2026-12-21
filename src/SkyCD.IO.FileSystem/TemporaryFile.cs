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

    public static implicit operator string(TemporaryFile file) => file.Path;

    public override string ToString() => Path;

    /// <summary>Creates the reserved file and opens it for writing.</summary>
    public System.IO.Stream CreateFile() => File.OpenTemporaryWrite(directory.GetFilePath(SystemPath.GetFileName(Path)));

    public void Dispose() => directory.Dispose();
}
