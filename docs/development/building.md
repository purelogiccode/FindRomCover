# Building & Running

This page describes how to build FindRomCover from source and produce release archives.

## Prerequisites

| Requirement | Notes |
|-------------|-------|
| Windows, Linux, or macOS | The application targets `net11.0` and uses Avalonia for the UI |
| [.NET 11.0 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) | Version pinned by `global.json` with `rollForward: latestMajor` |
| Visual Studio 2022+ or Rider | Optional; the CLI is sufficient |
| Web engine (runtime only) | On Windows, the Microsoft Edge WebView2 Runtime; on Linux, WebKitGTK from your distribution; macOS uses the built-in WKWebView. Missing engines only disable the embedded web tabs |

## Clone and build

```bash
git clone https://github.com/purelogiccode/FindRomCover.git
cd FindRomCover
dotnet build CSharp_FindRomCover.sln
```

A warning-free build is expected: the projects enable Meziantou, Roslynator, and Microsoft.CodeAnalysis analyzers.

## Run from source

```bash
dotnet run --project FindRomCover
```

The application starts with the folders from your last session. You can pass startup folders as arguments:

```bash
dotnet run --project FindRomCover -- "D:\Covers" "D:\ROMs"
```

## Run tests

```bash
dotnet test CSharp_FindRomCover.sln
```

See [Testing](testing.md) for details and the full test layout.

## Publish

Published builds are framework-dependent. The output is written under `FindRomCover/bin/Release/net11.0/<rid>/publish`:

```bash
dotnet publish FindRomCover/FindRomCover.csproj -c Release -r win-x64 --self-contained false
dotnet publish FindRomCover/FindRomCover.csproj -c Release -r linux-x64 --self-contained false
dotnet publish FindRomCover/FindRomCover.csproj -c Release -r osx-arm64 --self-contained false
```

Add `-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true` to produce a single executable with the native libraries (Skia, HarfBuzz, Magick.NET, SQLite) embedded inside it. The .NET runtime itself is never bundled — releases stay framework-dependent. The archive also carries `mame.dat`, `audio/click.mp3`, and `FindRomCover.xml` next to the executable.

Zip the contents as `release_<version>_<rid>.zip` (for example `release_3.6.2_win-x64.zip`) to match the naming used on the Releases page.

### Release packages

`release.yml` builds the official packages for every target. To reproduce them locally:

1. Publish each RID with `-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --self-contained false`.
2. Stage the output with `scripts/release/Stage-Bundle.ps1`, which copies `LICENSE.txt`, `README.md`, and `WhatsNew.md` next to the executable and removes any `*.pdb` files.
3. Produce the platform packages:
   - **Windows** - `scripts/release` does not wrap the zip; use `Compress-Archive` as above, and compile `installer/windows/FindRomCover.iss` with Inno Setup 6 (`ISCC.exe /DMyVersion=... /DMyRid=... /DMyArch=... /DMySource=... /DMyOutput=... /DMyIcon=...`).
   - **Linux** - run `scripts/release/New-LinuxPackages.sh`; it creates the `.tar.gz`, the `.deb` and `.rpm` through [nfpm](https://nfpm.goreleaser.com) (config in `installer/linux/nfpm.yaml`), and the `.AppImage` through [appimagetool](https://github.com/AppImage/appimagetool). The script also generates the AppStream metadata from `installer/linux/com.purelogiccode.FindRomCover.appdata.xml.in` and installs it to `/usr/share/metainfo/com.purelogiccode.FindRomCover.appdata.xml` in every package.
   - **macOS** - run `scripts/release/New-MacDmg.sh`; it builds `FindRomCover.app` (including a generated `.icns` icon) and wraps it in a `.dmg` with `hdiutil`.

The Linux packaging must run on the target architecture (the release workflow uses `ubuntu-latest` for x64 and `ubuntu-24.04-arm` for ARM64) so `appimagetool` embeds the matching runtime.

Do not embed the .NET runtime, and do not delete existing archives in `FindRomCover/bin/Release`; historical bundles are kept there.

> **Note:** Published builds are framework-dependent. Users need the [.NET 11.0 Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) — the Windows Desktop Runtime is **not** required, because the UI is Avalonia rather than WPF.

## Project settings worth knowing

| Setting | Value |
|---------|-------|
| Target framework | `net11.0` |
| Language version | C# 15 |
| Nullable | Enabled |
| UI framework | Avalonia `12.2.1` |
| Assembly/file version | `3.6.2` (kept in `FindRomCover.csproj`) |
| `mame.dat` | Copied to the output directory on every build |
| `settings.dat` | Never copied to the output directory |

> **Note:** `FindRomCover.Tests.csproj` declares the same version; keep both project files in sync when preparing a release. `release.yml` fails the release when a project version differs from the tag. See [CI/CD](ci-cd.md).

## Documentation build

The docs site uses MkDocs Material:

```bash
pip install -r docs/requirements.txt
mkdocs serve
```

Open `http://127.0.0.1:8000`. To produce the static site:

```bash
mkdocs build --strict
```

The output lands in `site/` (not committed). See [CI/CD](ci-cd.md) for how it is published.

## Wiki generation

The GitHub wiki is generated from the same `docs/` sources:

```powershell
pwsh ./scripts/Sync-Wiki.ps1 -OutputPath wiki-out
```

The script rewrites links for wiki page names and writes `_Sidebar.md` and `_Footer.md`.

## Common build problems

| Problem | Solution |
|---------|----------|
| `NETSDK1045` / SDK not found | Install the .NET 11 SDK; check `global.json` |
| Missing `mame.dat` at runtime | Rebuild; the file is copied automatically, or copy it manually |
| Analyzer warnings fail the build | Fix the warnings; do not suppress them without a good reason |
| Web tabs do not load | Install the WebView2 Runtime on Windows or WebKitGTK on Linux, then restart the application |

## Related pages

- [Testing](testing.md)
- [CI/CD](ci-cd.md)
- [Contributing](contributing.md)
