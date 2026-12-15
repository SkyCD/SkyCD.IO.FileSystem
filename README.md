# SkyCD.IO.FileSystem

.NET 10 helpers for path handling, bounded stream copies, and authorized file replacement.

- `Path` normalizes archive and package entry names and resolves destinations lexically under a root. Callers select format rules and manage the extraction directory.
  Normalization reports whether the name is safe for extraction. Requiring a safe name or resolving an out-of-root destination throws a specific exception.
  Use `ResolveUnderRootOrNull` when an out-of-root destination should be skipped.
- `Stream` copies up to a caller-supplied byte limit and leaves both streams open. The caller owns cleanup if a copy fails.

Path result records live in `SkyCD.IO.FileSystem.Results`, rule enums in `SkyCD.IO.FileSystem.Enums`, and exceptions in `SkyCD.IO.FileSystem.Exceptions`.

In files that also use `System.IO.Path`, alias this package's class with `using FsPath = SkyCD.IO.FileSystem.Path;`.

Run the checks with `dotnet test SkyCD.IO.FileSystem.slnx -c Release`. A matching version tag on `main` publishes the package to SkyCD's GitHub Packages feed.


`AuthorizedFile.ReplaceFileWithAuthorizationAsync` atomically replaces a destination with staged bytes. For authorization, supply an app-owned relaunch command and the entry assembly path for framework-dependent launches. The app forwards the two paths to the same API with no command in its relaunch handler. On Linux, GVfs admin support is preferred when available, and declined GVfs authorization does not trigger a second prompt. Native GIO is used only for authorized Linux replacements.

See THIRD-PARTY-NOTICES.txt for the BSD 2-Clause notice covering the authorized replacement code transferred from SkyCD. Other filesystem helpers are MIT-licensed.
