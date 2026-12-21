using System;

using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem;

/// <summary>Owns a named temporary file in a private directory.</summary>
public sealed class TemporaryFile : IDisposable
{
    private readonly TemporaryDirectory directory;

    internal TemporaryFile(string fileName, string prefix, string? parentDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName is "." or ".." || fileName.Contains('/') || fileName.Contains('\\') ||
            fileName.IndexOfAny(SystemPath.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("A single file name is required.", nameof(fileName));
        }

        directory = Directory.CreateTempDirectory(prefix, parentDirectory);
        try
        {
            Path = SystemPath.Combine(directory.Path, fileName);
            using var stream = File.OpenTemporaryWrite(Path);
        }
        catch
        {
            directory.Dispose();
            throw;
        }
    }

    public string Path { get; }

    public static implicit operator string(TemporaryFile file) => file.Path;

    public override string ToString() => Path;

    public void Dispose() => directory.Dispose();
}
