using System;
using System.IO;
using Xunit;
using FileAttributes = SkyCD.IO.FileSystem.Enums.FileAttributes;
using SystemIOFileAttributes = System.IO.FileAttributes;
using IoPath = System.IO.Path;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class FileAttributesParserTests
{
    [Theory]
    [InlineData(5242912, 5242912ul)]
    [InlineData(32, 32ul)]
    [InlineData(0, 0ul)]
    public void ParsesNumericValues(long value, ulong expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Theory]
    [InlineData((int)5242912, 5242912ul)]
    [InlineData((uint)16, 16ul)]
    [InlineData((ulong)0x400000UL, 0x400000ul)]
    public void ParsesIntegralClrTypes(object value, ulong expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Theory]
    [InlineData("5242912", 5242912ul)]
    [InlineData("  32 ", 32ul)]
    [InlineData("0", 0ul)]
    [InlineData("8589934592", 8589934592ul)]
    public void ParsesDecimalStrings(string value, ulong expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Fact]
    public void ParsesSystemIOFileAttributesEnum()
    {
        Assert.True(FileAttributesParser.TryParse(SystemIOFileAttributes.Archive | SystemIOFileAttributes.ReadOnly, out var attributes));
        Assert.Equal(0x21ul, (ulong)attributes);
    }

    [Fact]
    public void ParsesUIntEnumValue()
    {
        Assert.True(FileAttributesParser.TryParse(FileAttributes.RecallOnDataAccess | FileAttributes.Pinned, out var attributes));
        Assert.Equal(FileAttributes.RecallOnDataAccess | FileAttributes.Pinned, attributes);
    }

    [Fact]
    public void ParsesExtendedUnixFlags()
    {
        var value = FileAttributes.Executable | FileAttributes.SymbolicLink | FileAttributes.Immutable;
        Assert.True(FileAttributesParser.TryParse((ulong)value, out var attributes));
        Assert.Equal(value, attributes);
    }

    [Fact]
    public void PreservesUnknownBits()
    {
        Assert.True(FileAttributesParser.TryParse("2147483648", out var attributes));
        Assert.Equal(0x80000000ul, (ulong)attributes);
        Assert.True(FileAttributesParser.TryParse(0x00800020u, out attributes));
        Assert.Equal(0x00800020ul, (ulong)attributes);
        Assert.True(FileAttributesParser.TryParse(1UL << 63, out attributes));
        Assert.Equal(1UL << 63, (ulong)attributes);
    }

    [Theory]
    [InlineData("ReadOnly, Archive")]
    [InlineData("Archive, ReparsePoint")]
    [InlineData("Archive")]
    [InlineData("0x20")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-1")]
    [InlineData("12.5")]
    public void RejectsNonMaskText(string value)
    {
        Assert.False(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal(FileAttributes.None, attributes);
    }

    [Fact]
    public void RejectsNullAndUnsupportedTypes()
    {
        Assert.False(FileAttributesParser.TryParse(null, out var attributes));
        Assert.Equal(FileAttributes.None, attributes);
        Assert.False(FileAttributesParser.TryParse(1.5d, out _));
        Assert.False(FileAttributesParser.TryParse(new object(), out _));
    }

    [Fact]
    public void MapsSystemFileAttributesPreservingWindowsBits()
    {
        var attributes = FileAttributesParser.FromSystemFileAttributes(
            SystemIOFileAttributes.ReadOnly |
            SystemIOFileAttributes.Hidden |
            SystemIOFileAttributes.System |
            SystemIOFileAttributes.Archive |
            SystemIOFileAttributes.ReparsePoint);

        Assert.Equal(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System |
            FileAttributes.Archive | FileAttributes.ReparsePoint, attributes);
    }

    [Theory]
    [InlineData(UnixFileMode.None, FileAttributes.ReadOnly)]
    [InlineData(UnixFileMode.UserRead, FileAttributes.ReadOnly)]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.UserWrite, FileAttributes.None)]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, FileAttributes.Executable)]
    [InlineData(UnixFileMode.GroupRead | UnixFileMode.GroupExecute, FileAttributes.ReadOnly | FileAttributes.Executable)]
    [InlineData(UnixFileMode.OtherExecute | UnixFileMode.OtherWrite, FileAttributes.Executable)]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.SetUser | UnixFileMode.SetGroup | UnixFileMode.StickyBit,
        FileAttributes.SetUserId | FileAttributes.SetGroupId | FileAttributes.StickyBit)]
    public void MapsUnixFileMode(UnixFileMode mode, FileAttributes expected)
    {
        Assert.Equal(expected, FileAttributesParser.FromUnixFileMode(mode));
    }

    [Fact]
    public void MapsUnixMetadataTraits()
    {
        var attributes = FileAttributesParser.FromUnixMetadata(
            SystemIOFileAttributes.ReparsePoint,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.SetUser,
            isHiddenDotfile: true,
            isSymbolicLink: true,
            isImmutable: true,
            isAppendOnly: true);

        Assert.Equal(
            FileAttributes.Hidden | FileAttributes.SymbolicLink | FileAttributes.Executable |
            FileAttributes.Immutable | FileAttributes.AppendOnly | FileAttributes.SetUserId,
            attributes);
        Assert.False(attributes.HasFlag(FileAttributes.ReparsePoint));
    }

    [Fact]
    public void TryReadReturnsFalseForMissingOrInvalidPaths()
    {
        Assert.False(FileAttributesParser.TryRead(null, out var attributes));
        Assert.Equal(FileAttributes.None, attributes);
        Assert.False(FileAttributesParser.TryRead("  ", out _));
        Assert.False(FileAttributesParser.TryRead(
            IoPath.Combine(IoPath.GetTempPath(), $"skycd-missing-{Guid.NewGuid():N}"), out _));
    }

    [Fact]
    public void TryReadReadsARealDirectory()
    {
        var root = IoPath.Combine(IoPath.GetTempPath(), $"skycd-attrs-{Guid.NewGuid():N}");
        SystemDirectory.CreateDirectory(root);
        try
        {
            Assert.True(FileAttributesParser.TryRead(root, out var attributes));
            Assert.True(attributes.HasFlag(FileAttributes.Directory));
            if (!OperatingSystem.IsWindows())
            {
                Assert.False(attributes.HasFlag(FileAttributes.ReparsePoint));
            }
        }
        finally
        {
            SystemDirectory.Delete(root);
        }
    }

    [Fact]
    public void TryReadMapsUnixExecutableAndHiddenDotfile()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = IoPath.Combine(IoPath.GetTempPath(), $"skycd-attrs-{Guid.NewGuid():N}");
        SystemDirectory.CreateDirectory(root);
        try
        {
            var script = IoPath.Combine(root, ".run.sh");
            SystemFile.WriteAllText(script, "#!/bin/sh\n");
            SystemFile.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            Assert.True(FileAttributesParser.TryRead(script, out var attributes));
            Assert.True(attributes.HasFlag(FileAttributes.Hidden));
            Assert.True(attributes.HasFlag(FileAttributes.Executable));
            Assert.False(attributes.HasFlag(FileAttributes.ReadOnly));

            var symlink = IoPath.Combine(root, "link");
            SystemFile.CreateSymbolicLink(symlink, script);
            Assert.True(FileAttributesParser.TryRead(symlink, out var linkAttributes));
            Assert.True(linkAttributes.HasFlag(FileAttributes.SymbolicLink));
            Assert.False(linkAttributes.HasFlag(FileAttributes.ReparsePoint));
        }
        finally
        {
            SystemDirectory.Delete(root, recursive: true);
        }
    }
}
