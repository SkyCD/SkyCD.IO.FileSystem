using System;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>The input did not contain an entry name.</summary>
public sealed class EmptyEntryNameException()
    : ArgumentException("An entry name is required.")
{
}
