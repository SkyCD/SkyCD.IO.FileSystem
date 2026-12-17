using System;

namespace SkyCD.IO.FileSystem.Enums;

/// <summary>
/// File attribute flags across Windows, Linux and macOS.
/// The low bits match Windows <see cref="System.IO.FileAttributes"/> values so stored Windows masks round-trip;
/// the upper bits carry Unix traits that Windows does not define.
/// </summary>
[Flags]
public enum FileAttributes : ulong
{
    None = 0,

    // Windows file attribute bits.
    ReadOnly = 0x00000001,
    Hidden = 0x00000002,
    System = 0x00000004,
    Directory = 0x00000010,
    Archive = 0x00000020,
    Device = 0x00000040,
    Normal = 0x00000080,
    Temporary = 0x00000100,
    SparseFile = 0x00000200,
    ReparsePoint = 0x00000400,
    Compressed = 0x00000800,
    Offline = 0x00001000,
    NotContentIndexed = 0x00002000,
    Encrypted = 0x00004000,
    IntegrityStream = 0x00008000,
    NoScrubData = 0x00020000,
    RecallOnOpen = 0x00040000,
    Pinned = 0x00080000,
    Unpinned = 0x00100000,
    StrictlySequential = 0x00200000,
    RecallOnDataAccess = 0x00400000,

    // Linux and macOS traits.
    Executable = 1UL << 32,
    SymbolicLink = 1UL << 33,
    Immutable = 1UL << 34,
    AppendOnly = 1UL << 35,
    SetUserId = 1UL << 36,
    SetGroupId = 1UL << 37,
    StickyBit = 1UL << 38
}
