using SkyCD.IO.FileSystem.Enums;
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
        var (success, normalized) = Path.TryNormalizeSafeEntryName(name);
        Assert.True(success);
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
        Assert.False(Path.TryNormalizeSafeEntryName(name).Success);
    }

    [Fact]
    public void AppliesOnlyTheSelectedRules()
    {
        const string entryName = "./folder/control\u0001.txt";
        var skipCurrent = EntryPathRules.SkipCurrentDirectorySegments;

        var (normalizedSuccessfully, normalized) = Path.TryNormalizeSafeEntryName(entryName, skipCurrent);
        Assert.True(normalizedSuccessfully);
        Assert.Equal("folder/control\u0001.txt", normalized);
        var (classified, displayName, safe) = Path.TryNormalizeEntryName(entryName,
            skipCurrent | EntryPathRules.RejectControlCharacters);
        Assert.True(classified);
        Assert.Equal(entryName, displayName);
        Assert.False(safe);
        Assert.False(Path.TryNormalizeSafeEntryName("./../item.txt", skipCurrent).Success);
    }

    [Fact]
    public void ResolvesWithinTheRootAndRejectsAnAdjacentDirectory()
    {
        var root = SystemPath.Combine(SystemPath.GetTempPath(), "archive");
        var (success, destination) = Path.TryResolveUnderRoot(root, "folder/item.txt");
        Assert.True(success);
        Assert.Equal(SystemPath.Combine(root, "folder", "item.txt"), destination);
        Assert.False(Path.TryResolveUnderRoot(root, "../archive-backup/item.txt").Success);
    }
}
