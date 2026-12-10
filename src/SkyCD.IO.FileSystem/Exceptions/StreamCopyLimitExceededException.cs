using System.IO;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>The source contains more bytes than the copy limit allows.</summary>
public sealed class StreamCopyLimitExceededException(long maxBytes)
    : IOException($"The source exceeds the {maxBytes}-byte copy limit.")
{
    public long MaxBytes { get; } = maxBytes;
}
