[![License](https://img.shields.io/github/license/SkyCD/SkyCD.IO.FileSystem?style=flat-square&label=license&color=blue&logo=opensourceinitiative&logoColor=white)](https://github.com/SkyCD/SkyCD.IO.FileSystem/blob/main/LICENSE)
[![Release](https://img.shields.io/github/v/tag/SkyCD/SkyCD.IO.FileSystem?style=flat-square&sort=semver&logo=github&logoColor=white&label=release&color=brightgreen)](https://github.com/SkyCD/SkyCD.IO.FileSystem/tags)
[![Build](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.IO.FileSystem/ci.yml?style=flat-square&branch=main&logo=github&logoColor=white&label=build)](https://github.com/SkyCD/SkyCD.IO.FileSystem/actions/workflows/ci.yml?branch=main)
[![NuGet downloads](https://img.shields.io/nuget/dt/SkyCD.IO.FileSystem?style=flat-square&logo=nuget&logoColor=white&label=NuGet%20downloads)](https://www.nuget.org/packages/SkyCD.IO.FileSystem)
[![.NET](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FSkyCD%2FSkyCD.IO.FileSystem%2Fmain%2FDirectory.Build.props&query=%2F%2FTargetFramework%5B1%5D&label=.NET&color=512BD4&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/core/versions/)

# SkyCD.IO.FileSystem

This library handles the awkward parts of reading and writing files for any program that accepts a path it did not build itself. Names carried over from an older archive or a program written for another system arrive with backslashes, doubled separators, single-dot and double-dot segments, or characters Windows will not store: it puts the usable ones into one readable form and marks the ones that would land outside the folder you picked, so a stray double-dot segment cannot overwrite something elsewhere. A path that is too long or otherwise unusable on the current system can be skipped instead of stopping a whole import. Writing back is careful in the same way: new content is staged as a hidden copy in the same folder as the file it replaces and moved into place only at the end, so a refused, unauthorized or interrupted write leaves the file you already had, and a folder on another disk or a share is handled no differently. Files owned by the system can still be replaced after one approval on Windows, Linux or macOS.

## Why this library?

It costs one package reference, the [Gio bindings](https://github.com/gircore/gir.core) reached only from the Linux
GVfs replacement path, and nothing else: no host application, no plugin SDK, no UI toolkit, so a console program and a
desktop program use it on equal terms. One assembly covers Windows, Linux and macOS and picks the platform at run time
with OperatingSystem checks, so there is no per-OS package or build flag to choose. The GVfs helper is internal and
reachable only from the test assembly, so a caller works with path repair and safe writes and never touches it.

## Installation

### From NuGet.org

```sh
dotnet add package SkyCD.IO.FileSystem --version 1.6.0
```

### From source

You need the current .NET SDK, which is what CI installs. There are no submodules and no native build tool.

```powershell
git clone git@github.com:SkyCD/SkyCD.IO.FileSystem.git
cd SkyCD.IO.FileSystem
dotnet restore SkyCD.IO.FileSystem.slnx --locked-mode
dotnet pack src/SkyCD.IO.FileSystem -c Release -o artifacts
dotnet nuget add source ./artifacts --name skycd-local
```

To exercise the GVfs path at run time on Linux, the native GIO and GVfs libraries must be installed and GVfs must offer the admin scheme; otherwise the code falls back to pkexec.

## Usage

The entry points are the static Path, Directory, File, Stream, AuthorizedFile and FileAttributesParser classes. When using the similarly named System.IO types, use aliases such as `using FsPath = SkyCD.IO.FileSystem.Path;`.

### Normalize file extensions

```csharp
using FsPath = SkyCD.IO.FileSystem.Path;

string extension = FsPath.NormalizeExtension(" .PDF "); // "pdf"
string compound = FsPath.NormalizeExtension("tar.GZ"); // "tar.gz"
string invalid = FsPath.NormalizeExtension("folder/file.txt"); // ""
```

This method accepts an extension, removes leading dots and surrounding whitespace, preserves compound extensions, and rejects directory separators and NUL.

### Normalize and resolve entry names

```csharp
using FsPath = SkyCD.IO.FileSystem.Path;

const string root = "/data/extract";

// "library\net10.0/plugin.dll/ " becomes "library/net10.0/plugin.dll".
var (name, safe) = FsPath.NormalizeEntryName(@"library\net10.0/plugin.dll/ ");

// A name that could escape the folder is reported instead of accepted.
bool traversalIsSafe = FsPath.NormalizeEntryName("folder/../parent").Safe;   // false

string target = FsPath.ResolveUnderRoot(root, "folder/item.txt");
string? skipped = FsPath.ResolveUnderRootOrNull(root, "../backup/item.txt"); // null
```

To apply rules and handle an unsafe name explicitly:

```csharp
using SkyCD.IO.FileSystem.Enums;
using SkyCD.IO.FileSystem.Exceptions;

try
{
    string entry = FsPath.NormalizeSafeEntryName("./folder/item.txt",
        EntryPathRules.SkipCurrentDirectorySegments | EntryPathRules.RejectControlCharacters);
    string full = FsPath.ResolveUnderRoot(root, entry);
}
catch (UnsafeEntryNameException exception)
{
    Console.Error.WriteLine(exception.EntryName);
}
catch (PathOutsideRootException exception)
{
    Console.Error.WriteLine(exception.Root);
}
```

- NormalizeEntryName throws EmptyEntryNameException for empty or whitespace input.
- NormalizeSafeEntryName throws UnsafeEntryNameException, and ResolveUnderRoot throws PathOutsideRootException.
- The …OrNull overloads return null for an out-of-root destination, and also for a malformed, too-long or unsupported path when you pass skipInvalidPaths: true.
- Every comparison is ordinal or ordinal-ignore-case: root containment is case-insensitive on Windows and case-sensitive elsewhere.
- Nothing here creates or deletes the extraction directory; you pick the rules and you own the folder.

### Read ranges, copy and replace files

```csharp
using System.Reflection;
using FsStream = SkyCD.IO.FileSystem.Stream;

using var range = FsStream.OpenRange(source, offset: 100, length: 20);

long copied = FsStream.CopyBounded(source, destination, maxBytes: 81_920);

// Commit with the rights this process already has by passing no authorization command.
bool replaced = await AuthorizedFile.ReplaceFileWithAuthorizationAsync(staged, destination);

// Otherwise supply an app-owned relaunch command, plus the entry assembly for a
// framework-dependent launch. The relaunched process calls back with no command.
bool authorized = await AuthorizedFile.ReplaceFileWithAuthorizationAsync(staged, destination,
    authorizationCommand: "/app/skycd --apply-replacement",
    entryAssemblyPath: Assembly.GetEntryAssembly()?.Location);
```

- OpenRange limits reads to the requested range, clamps its length on seekable sources, preserves their position, and leaves the source open. Forward-only sources support offset zero from their current position. Use the source and ranges sequentially.
- CopyBounded leaves the streams open and never writes past the limit, so bytes up to the limit stay in the destination and the caller cleans up a failed copy; the async overload checks its CancellationToken before reading.
- ReplaceFileWithAuthorizationAsync returns false instead of throwing for a relative path, a missing staged file, a declined authorization or an unwritable destination, and it leaves the destination untouched and the staged file open and in place.
- On Linux, GVfs admin support is tried first, and a declined GVfs authorization returns false without a second prompt.

### Work with temporary files and directories

```csharp
using FsDirectory = SkyCD.IO.FileSystem.Directory;
using FsFile = SkyCD.IO.FileSystem.File;

using var workspace = FsDirectory.CreateTempDirectory("my-app-");
workspace.CreateSubdirectory("input");
using (var output = workspace.CreateFile("input/data.bin"))
{
    output.WriteByte(42);
}

using var temporary = await FsFile.CopyToTempFileAsync(source, workspace.GetFilePath("copy.bin"));
string path = temporary;
var firstByte = temporary.Stream.ReadByte();
```

Both factories create their resources immediately. A temporary directory owns its contents and may be created under an existing parent directory. Disposing it closes temporary file streams created through the library beneath its path before deleting its contents. A temporary file owns only the file at the supplied path and provides its open read/write stream. Dispose the file to close the stream and delete the file. A failed or canceled copy cleans up the file and leaves the source stream open. Files created through these APIs use the Windows temporary file attribute when supported.

### Read file attributes

```csharp
using SkyCD.IO.FileSystem.Enums;

if (FileAttributesParser.TryParse(storedValue, out var attributes))
{
    bool hidden = attributes.HasFlag(FileAttributes.Hidden);
}
```

FileAttributes is a 64-bit flags enum. Its low bits keep the Windows System.IO.FileAttributes values (including Pinned, Unpinned, recall and strictly sequential flags that .NET does not define), and its upper bits carry Linux and macOS traits: Executable, SymbolicLink, Immutable, AppendOnly, SetUserId, SetGroupId and StickyBit. Hidden is shared with Unix dotfiles and ReadOnly with read-only Unix permissions.

- FileAttributesParser.TryParse accepts integral values, enum values and decimal strings, preserves unknown bits as the raw mask, and rejects readable text such as "ReadOnly, Archive". Localizing flag names remains the caller's concern.
- FromSystemFileAttributes maps the cross-platform System.IO.FileAttributes value, FromUnixFileMode maps executable bits, missing write bits and set-user/set-group/sticky bits, and FromUnixMetadata combines those with dotfile hidden, symlink, immutable and append-only traits. TryRead inspects an existing path using the current platform's mapping (Windows system attributes; Unix mode bits, dotfile and symlink metadata).
- Immutable and append-only flags are supplied by the caller through FromUnixMetadata, because .NET exposes no portable immutable API.

## Testing & Quality

From .github/workflows/ci.yml, display name "Filesystem package", in job order:

```sh
dotnet restore SkyCD.IO.FileSystem.slnx --locked-mode
dotnet format --verify-no-changes --no-restore --verbosity minimal
dotnet test SkyCD.IO.FileSystem.slnx -c Release --no-restore
dotnet pack src/SkyCD.IO.FileSystem -c Release --no-restore -o artifacts
test "$GITHUB_REF_NAME" = "v$(dotnet msbuild src/SkyCD.IO.FileSystem -getProperty:PackageVersion)"
```

The last line runs only on a v\* tag on the Linux job, so the tag must match \<Version\> in the csproj. The package job runs on a Linux, Windows, and macOS ARM64 matrix, and the workflow installs the .NET SDK version it pins via actions/setup-dotnet; the repository has no global.json. On a tag the .nupkg is uploaded with if-no-files-found: error, and the publish job pushes it to https://api.nuget.org/v3/index.json using NuGet.org Trusted Publishing.

Tests are xUnit (xunit 2.9.3, Microsoft.NET.Test.Sdk 18.0.1) in tests/SkyCD.IO.FileSystem.Tests: 31 test methods and 61 cases across PathTests, StreamTests, AuthorizedFileTests, GvfsFileReplacementTests and FileAttributesParserTests. The two GVfs commit tests exit early off Linux, so that path is only really exercised on a Linux runner. Directory.Build.props is where the single TargetFramework, Nullable and RestorePackagesWithLockFile are set; it sets no TreatWarningsAsErrors. The one package reference is GirCore.Gio-2.0 at \[0.8.1\], and src/SkyCD.IO.FileSystem/packages.lock.json records the resolved version and content hash for it and for the transitive GirCore.GObject-2.0 and GirCore.GLib-2.0, which is what makes the --locked-mode restore above meaningful. The csproj packs LICENSE, THIRD-PARTY-NOTICES.txt and this README into the package through PackageReadmeFile and \<None ... Pack="true"\>, so this text ships to consumers.

## Contributing

- Report a bug at https://github.com/SkyCD/SkyCD.IO.FileSystem/issues/new with the package version, the OS and a minimal repro. For symptoms a user sees inside SkyCD itself, file them in the host repository SkyCD/SkyCD.
- Open an issue first if none covers your change, then branch from main as \<issue\>-\<short-slug\>, one issue per branch.
- Commit messages begin with the issue number, for example \[3065\] Add authorized file replacement.
- PRs target main, start with Fixes #\<issue-number\>: \<issue title\>, and list the commands from Testing & Quality that you ran.
- Before committing, run dotnet format --verify-no-changes from the repository root.
- Material belonging to someone else is in the section below, and the project keeps \<PackageLicenseExpression\>MIT AND BSD-2-Clause\</PackageLicenseExpression\> to match it.

## Third-party licenses

| Component | Role here | License | Upstream |
| --- | --- | --- | --- |
| [GirCore Gio bindings](https://github.com/gircore/gir.core) | the GVfs and file calls behind authorized replacement on Linux | MIT | gircore/gir.core |
| [SkyCD](https://github.com/SkyCD/SkyCD) | code incorporated into AuthorizedFile.cs, GvfsFileReplacement.cs and their tests | BSD-2-Clause | SkyCD/SkyCD |

The MIT string is that project's license.txt, which its package manifest also declares; it covers the transitive GObject and GLib binding packages as well. The BSD-2-Clause notice is quoted in full in THIRD-PARTY-NOTICES.txt, which the package ships next to LICENSE, and it applies to code taken from the host repository, which is why it is listed here rather than folded into the license above; keep both notices intact when you touch those files. The GVfs path binds the GIO library the operating system installs, which this package neither ships nor re-licenses, and nothing here bundles artwork or generated data.

## HTTP range streams

`HttpRangeStream.OpenAsync` opens a readable, seekable remote stream using a caller-owned `HttpClient`. It discovers the remote length from the first partial response, fetches and reuses bounded pages, and rejects full responses or inconsistent ranges. The maximum download budget applies to all cached pages. The stream leaves the client open.

```csharp
using var client = new HttpClient();
await using var remote = await HttpRangeStream.OpenAsync(client, uri, maximumDownloadBytes: 64 * 1024, cancellationToken);
remote.Seek(4096, SeekOrigin.Begin);
var bytes = new byte[128];
await remote.ReadExactlyAsync(bytes, cancellationToken);
```
