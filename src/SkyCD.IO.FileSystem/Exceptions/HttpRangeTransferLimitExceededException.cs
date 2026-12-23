using System.IO;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>Reading another HTTP range would exceed the transfer budget.</summary>
public sealed class HttpRangeTransferLimitExceededException(long maximumBytes)
    : IOException($"The HTTP range stream exceeds the {maximumBytes}-byte transfer limit.")
{
    public long MaximumBytes { get; } = maximumBytes;
}
