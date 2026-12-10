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
        Assert.True(Path.TryNormalizeSafeEntryName(name, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("/absolute")]
    [InlineData(@"C:\absolute")]
    [InlineData("C:drive-relative")]
    [InlineData("folder/../parent")]
    [InlineData("folder/./current")]
    [InlineData("..")]
    public void RejectsEmptyOrUnsafeNamesByDefault(string? name)
    {
        Assert.False(Path.TryNormalizeSafeEntryName(name, out _));
    }

    [Fact]
    public void AppliesOnlyTheSelectedRules()
    {
        const string entryName = "./folder/control\u0001.txt";
        var skipCurrent = EntryPathRules.SkipCurrentDirectorySegments;

        Assert.True(Path.TryNormalizeSafeEntryName(entryName, out var normalized, skipCurrent));
        Assert.Equal("folder/control\u0001.txt", normalized);
        Assert.True(Path.TryNormalizeEntryName(entryName, out var displayName, out var safe,
            skipCurrent | EntryPathRules.RejectControlCharacters));
        Assert.Equal(entryName, displayName);
        Assert.False(safe);
        Assert.False(Path.TryNormalizeSafeEntryName("./../item.txt", out _, skipCurrent));
    }

    [Fact]
    public void ResolvesWithinTheRootAndRejectsAnAdjacentDirectory()
    {
        var root = SystemPath.Combine(SystemPath.GetTempPath(), "archive");
        Assert.True(Path.TryResolveUnderRoot(root, "folder/item.txt", out var destination));
        Assert.Equal(SystemPath.Combine(root, "folder", "item.txt"), destination);
        Assert.False(Path.TryResolveUnderRoot(root, "../archive-backup/item.txt", out _));
    }
}
