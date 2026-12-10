using System;
using SkyCD.IO.FileSystem.Enums;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;
using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class PathTests
{
    [Theory]
    [InlineData(@" library\net10.0\plugin.dll/ ", "library/net10.0/plugin.dll")]
    [InlineData("data//nested/item.txt", "data/nested/item.txt")]
    public void NormalizesNamesAcrossPlatforms(string name, string expected)
    {
        Assert.Equal(expected, Path.NormalizeSafeEntryName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void ThrowsForMissingEntryName(string? name)
    {
        Assert.Throws<EmptyEntryNameException>(() => Path.NormalizeEntryName(name));
        Assert.Throws<EmptyEntryNameException>(() => Path.NormalizeSafeEntryName(name));
    }

    [Theory]
    [InlineData("/absolute")]
    [InlineData(@"C:\absolute")]
    [InlineData("C:drive-relative")]
    [InlineData("folder/../parent")]
    [InlineData("folder/./current")]
    [InlineData("..")]
    public void ClassifiesUnsafeNamesAndThrowsWhenSafetyIsRequired(string name)
    {
        Assert.False(Path.NormalizeEntryName(name).Safe);
        var exception = Assert.Throws<UnsafeEntryNameException>(() => Path.NormalizeSafeEntryName(name));
        Assert.Equal(name, exception.EntryName);
    }

    [Fact]
    public void AppliesOnlyTheSelectedRules()
    {
        const string entryName = "./folder/control\u0001.txt";
        var skipCurrent = EntryPathRules.SkipCurrentDirectorySegments;

        Assert.Equal("folder/control\u0001.txt", Path.NormalizeSafeEntryName(entryName, skipCurrent));
        var (displayName, safe) = Path.NormalizeEntryName(entryName,
            skipCurrent | EntryPathRules.RejectControlCharacters);
        Assert.Equal(entryName, displayName);
        Assert.False(safe);
        Assert.Throws<UnsafeEntryNameException>(() => Path.NormalizeSafeEntryName("./../item.txt", skipCurrent));
    }

    [Fact]
    public void ResolvesWithinTheRootAndRejectsAnAdjacentDirectory()
    {
        var root = SystemPath.Combine(SystemPath.GetTempPath(), "archive");
        Assert.Equal(SystemPath.Combine(root, "folder", "item.txt"), Path.ResolveUnderRoot(root, "folder/item.txt"));
        var exception = Assert.Throws<PathOutsideRootException>(() =>
            Path.ResolveUnderRoot(root, "../archive-backup/item.txt"));
        Assert.Equal(root, exception.Root);
    }

    [Fact]
    public void NullableResolutionReturnsNullForAnOutsideDestination()
    {
        var root = SystemPath.Combine(SystemPath.GetTempPath(), "archive");
        Assert.Equal(SystemPath.Combine(root, "item.txt"), Path.ResolveUnderRootOrNull(root, "item.txt"));
        Assert.Null(Path.ResolveUnderRootOrNull(root, "../archive-backup/item.txt"));
    }

    [Fact]
    public void NullableResolutionSkipsMalformedPathsOnlyWhenRequested()
    {
        var root = SystemPath.Combine(SystemPath.GetTempPath(), "archive");
        const string malformed = "bad\0path";

        Assert.Throws<ArgumentException>(() => Path.ResolveUnderRootOrNull(root, malformed));
        Assert.Null(Path.ResolveUnderRootOrNull(root, malformed, skipInvalidPaths: true));
    }
}
