using System;
using SkyCD.IO.FileSystem.Enums;
using Xunit;
using SystemIOFileAttributes = System.IO.FileAttributes;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class FileAttributesParserTests
{
    [Theory]
    [InlineData(5242912, 5242912u)]
    [InlineData(32, 32u)]
    [InlineData(0, 0u)]
    public void ParsesNumericValues(long value, uint expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Theory]
    [InlineData((int)5242912, 5242912u)]
    [InlineData((uint)16, 16u)]
    [InlineData((ulong)0x400000, 0x400000u)]
    public void ParsesIntegralClrTypes(object value, uint expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Theory]
    [InlineData("5242912", 5242912u)]
    [InlineData("  32 ", 32u)]
    [InlineData("0", 0u)]
    public void ParsesDecimalStrings(string value, uint expected)
    {
        Assert.True(FileAttributesParser.TryParse(value, out var attributes));
        Assert.Equal((FileAttributes)expected, attributes);
    }

    [Fact]
    public void ParsesSystemIOFileAttributesEnum()
    {
        Assert.True(FileAttributesParser.TryParse(SystemIOFileAttributes.Archive | SystemIOFileAttributes.ReadOnly, out var attributes));
        Assert.Equal(0x21u, (uint)attributes);
    }

    [Fact]
    public void ParsesUIntEnumValue()
    {
        Assert.True(FileAttributesParser.TryParse(FileAttributes.RecallOnDataAccess | FileAttributes.Pinned, out var attributes));
        Assert.Equal(FileAttributes.RecallOnDataAccess | FileAttributes.Pinned, attributes);
    }

    [Fact]
    public void PreservesUnknownBits()
    {
        Assert.True(FileAttributesParser.TryParse("2147483648", out var attributes));
        Assert.Equal(0x80000000u, (uint)attributes);
        Assert.True(FileAttributesParser.TryParse(0x00800020u, out attributes));
        Assert.Equal(0x00800020u, (uint)attributes);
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
}
