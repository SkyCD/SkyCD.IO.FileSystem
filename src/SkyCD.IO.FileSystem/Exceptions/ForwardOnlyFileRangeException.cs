using System;

namespace SkyCD.IO.FileSystem.Exceptions;

/// <summary>A range on a forward-only file stream requested a nonzero offset.</summary>
public sealed class ForwardOnlyFileRangeException : NotSupportedException
{
    /// <summary>Creates the exception for a range that requires seeking.</summary>
    public ForwardOnlyFileRangeException()
        : base("A forward-only file stream supports ranges starting at its current position.")
    {
    }
}
