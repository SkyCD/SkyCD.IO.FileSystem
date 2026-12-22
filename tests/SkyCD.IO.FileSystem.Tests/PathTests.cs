using System;
using SkyCD.IO.FileSystem.Enums;
using SkyCD.IO.FileSystem.Exceptions;
using Xunit;
using SystemPath = System.IO.Path;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class PathTests
{
    [Theory]
    [InlineData(" .PDF ", "pdf")]
    [InlineData("..TAR.GZ", "tar.gz")]
    [InlineData("TXT", "txt")]
    [InlineData(null, "")]
    [InlineData("...", "")]
    [InlineData("   ", "")]
    [InlineData("path/to/file", "")]
    [InlineData("path\\file", "")]
    [InlineData("bad\0ext", "")]
    public void NormalizesFileExtensions(string? input, string expected) =>
        Assert.Equal(expected, SkyCD.IO.FileSystem.Path.NormalizeExtension(input));

    [Theory]
    [InlineData(" / alpha // beta \\ gamma / ", new[] { "alpha", "beta", "gamma" })]
    [InlineData("C:\\folder/.././file", new[] { "C:", "folder", "..", ".", "file" })]
    [InlineData(" / \\ / ", new string[0])]
    public void SplitsCatalogPathSegments(string path, string[] expected)
    {
        Assert.Equal(expected, Path.SplitSegments(path));
    }

    [Fact]
    public void NormalizesAbsolutePathsAndPreservesRoot()
    {
        var root = SystemPath.GetPathRoot(SystemPath.GetFullPath("."))!;
        Assert.Equal(root, Path.NormalizeAbsolute(root));
        Assert.Equal(SystemPath.Combine(root, "folder"), Path.NormalizeAbsolute(SystemPath.Combine(root, "folder", ".")));
    }

    [Fact]
    public void SplitsPathListsInOrderWithPlatformCaseComparison()
    {
        var root = SystemPath.GetPathRoot(SystemPath.GetFullPath("."))!;
        var first = SystemPath.Combine(root, "folder");
        var second = SystemPath.Combine(root, "other");
        var upper = SystemPath.Combine(root, "FOLDER");
        var input = string.Join(SystemPath.PathSeparator, "", first, second, first + SystemPath.DirectorySeparatorChar, upper);
        Assert.Equal(OperatingSystem.IsWindows() ? [first, second] : new[] { first, second, upper }, Path.SplitPathList(input));
        Assert.Empty(Path.SplitPathList(null));
        Assert.Empty(Path.SplitPathList(string.Empty));
        Assert.Empty(Path.SplitPathList("  "));
        Assert.Equal(OperatingSystem.IsWindows(), Path.Comparer.Equals(first, upper));
    }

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
