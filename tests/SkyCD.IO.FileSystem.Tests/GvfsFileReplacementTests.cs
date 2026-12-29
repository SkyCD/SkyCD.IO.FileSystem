using System;
using System.IO;
using SkyCD.IO.FileSystem.Platform.Linux;
using IoPath = System.IO.Path;
using Xunit;

using SystemDirectory = System.IO.Directory;
using SystemFile = System.IO.File;

namespace SkyCD.IO.FileSystem.Tests;

public sealed class GvfsFileReplacementTests
{
    [Fact]
    public void GetAdminUri_EscapesFileNameWithoutEscapingPathSeparators()
    {
        Assert.Equal("admin:///catalog%20folder/a%23b%3F%25.scd",
            GvfsFileReplacement.GetAdminUri("/catalog folder/a#b?%.scd"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commit_WithGio_ReplacesFileOnlyAfterStagedContentCanBeRead(bool stageCatalog)
    {
        if (!OperatingSystem.IsLinux()) return;

        Gio.Module.Initialize();
        var directory = SystemDirectory.CreateTempSubdirectory("skycd-gio-test-");
        try
        {
            var target = IoPath.Combine(directory.FullName, "selected catalog.scd");
            var stagedFile = IoPath.Combine(directory.FullName, "staged.tmp");
            SystemFile.WriteAllText(target, "previous catalog");
            var targetUri = new Uri(target).AbsoluteUri;

            if (stageCatalog)
            {
                SystemFile.WriteAllText(stagedFile, "new catalog");
                Assert.True(GvfsFileReplacement.Commit(stagedFile, targetUri));
            }
            else
            {
                using var exception = Assert.Throws<GLib.GException>(() =>
                    GvfsFileReplacement.Commit(stagedFile, targetUri));
            }

            Assert.Equal(stageCatalog ? "new catalog" : "previous catalog", SystemFile.ReadAllText(target));
            Assert.Empty(directory.GetFiles(".skycd-*.tmp"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Commit_WhenDestinationIsADirectory_RemovesTemporaryFile()
    {
        if (!OperatingSystem.IsLinux()) return;

        Gio.Module.Initialize();
        var directory = SystemDirectory.CreateTempSubdirectory("skycd-gio-test-");
        try
        {
            var target = directory.CreateSubdirectory("catalog.scd");
            var stagedFile = IoPath.Combine(directory.FullName, "staged.tmp");
            SystemFile.WriteAllText(stagedFile, "new catalog");

            using var exception = Assert.Throws<GLib.GException>(() =>
                GvfsFileReplacement.Commit(stagedFile, new Uri(target.FullName).AbsoluteUri));

            Assert.True(SystemDirectory.Exists(target.FullName));
            Assert.Empty(directory.GetFiles(".skycd-*.tmp"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
