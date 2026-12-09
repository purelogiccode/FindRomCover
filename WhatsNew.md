# FindRomCover 3.6.2 - What's New

Small packaging update for Linux software centers.

## Installers & Packages

- **AppStream metadata** - the Linux `.deb`, `.rpm`, and AppImage packages now install `com.purelogiccode.FindRomCover.appdata.xml`. GNOME Software and KDE Discover can show the application name, summary, description, screenshot, license, and release information instead of treating it as an unknown package.
- **Packaging-only change** - the application binaries and behavior are identical to 3.6.1.

## Under the Hood

- The metadata is generated from `installer/linux/com.purelogiccode.FindRomCover.appdata.xml.in` with the release version and date, and is installed to `/usr/share/metainfo/com.purelogiccode.FindRomCover.appdata.xml` by both nfpm and the AppImage layout.
- Version bumped to **3.6.2**.

## Download

- `release_3.6.2_win-x64_setup.exe` - Windows x64 installer
- `release_3.6.2_win-x64.zip` - Windows x64 portable
- `release_3.6.2_win-arm64_setup.exe` - Windows ARM64 installer
- `release_3.6.2_win-arm64.zip` - Windows ARM64 portable
- `release_3.6.2_linux-x64.deb` - Debian/Ubuntu x64
- `release_3.6.2_linux-x64.rpm` - Fedora/RHEL x64
- `release_3.6.2_linux-x64.AppImage` - Linux x64 AppImage
- `release_3.6.2_linux-x64.tar.gz` - Linux x64 portable
- `release_3.6.2_linux-arm64.deb` - Debian/Ubuntu ARM64
- `release_3.6.2_linux-arm64.rpm` - Fedora/RHEL ARM64
- `release_3.6.2_linux-arm64.AppImage` - Linux ARM64 AppImage
- `release_3.6.2_linux-arm64.tar.gz` - Linux ARM64 portable
- `release_3.6.2_osx-arm64.dmg` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent and require the [.NET 11.0 runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). The Windows installer and portable zip extract a single `FindRomCover.exe`; the Linux packages install `findromcover`; the macOS disk image contains `FindRomCover.app`. Each release also includes `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.6.1 - What's New

This release changes how FindRomCover is delivered: every platform now has a native
installer or package format in addition to the portable builds.

## Installers & Packages

- **Windows** - the portable zip is joined by an Inno Setup installer for x64 and ARM64 (`release_<version>_win-<arch>_setup.exe`). The installer is per-user by default, creates Start Menu and optional desktop shortcuts, and registers a proper uninstaller.
- **Linux** - x64 and ARM64 builds now ship as `.deb`, `.rpm`, `.AppImage`, and `.tar.gz`. The `.deb`/`.rpm` packages install to `/opt/findromcover`, add a `/usr/bin/findromcover` launcher, and register a desktop entry and icon for both GNOME and KDE.
- **macOS** - Apple Silicon builds ship as a `.dmg` containing a `FindRomCover.app` bundle with a generated `.icns` icon and a drag-to-Applications layout. The build remains unsigned, so the first launch requires right-click > **Open**.

## Under the Hood

- The release workflow now packages every target on its native runner (including an ARM64 Linux runner) and publishes 13 assets per release.
- New `installer/` definitions (nfpm and Inno Setup) and `scripts/release/` helpers keep the packaging reproducible; the workflow can be dry-run with `workflow_dispatch` without creating a release.
- Documentation updated for the new download formats and first-run steps.
- Version bumped to **3.6.1**.

## Download

- `release_3.6.1_win-x64_setup.exe` - Windows x64 installer
- `release_3.6.1_win-x64.zip` - Windows x64 portable
- `release_3.6.1_win-arm64_setup.exe` - Windows ARM64 installer
- `release_3.6.1_win-arm64.zip` - Windows ARM64 portable
- `release_3.6.1_linux-x64.deb` - Debian/Ubuntu x64
- `release_3.6.1_linux-x64.rpm` - Fedora/RHEL x64
- `release_3.6.1_linux-x64.AppImage` - Linux x64 AppImage
- `release_3.6.1_linux-x64.tar.gz` - Linux x64 portable
- `release_3.6.1_linux-arm64.deb` - Debian/Ubuntu ARM64
- `release_3.6.1_linux-arm64.rpm` - Fedora/RHEL ARM64
- `release_3.6.1_linux-arm64.AppImage` - Linux ARM64 AppImage
- `release_3.6.1_linux-arm64.tar.gz` - Linux ARM64 portable
- `release_3.6.1_osx-arm64.dmg` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent and require the [.NET 11.0 runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). The Windows installer and portable zip extract a single `FindRomCover.exe`; the Linux packages install `findromcover`; the macOS disk image contains `FindRomCover.app`. Each release also includes `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.6.0 - What's New

This release moves FindRomCover to .NET 11 (C# 15) and refreshes the UI, data, and
logging dependencies. It also fixes the log window so it can always be reopened.

## Fixes & Improvements

- **The log window reopens reliably** - after the Application Log window was closed, the *Show/Hide Log Window* menu item threw `InvalidOperationException: Cannot re-show a closed window`. The application now discards the closed window, creates a fresh one on demand, and keeps the menu checkmark in sync. A window is never recreated while the application is shutting down.

## Platform & Dependencies

- **.NET 11** - the application and test projects target `net11.0` / `net11.0-windows` with C# 15. Released bundles remain framework-dependent and now require the [.NET 11.0 runtime](https://dotnet.microsoft.com/download/dotnet/11.0).
- **Avalonia 12.2.1** - Avalonia, Avalonia.Desktop, Avalonia.Fonts.Inter, and Avalonia.Themes.Fluent updated, with Avalonia.Controls.WebView 12.1.2.
- **Data, services, and logging** - Microsoft.Data.Sqlite 11.0.1, Microsoft.Extensions.DependencyInjection 11.0.1, MessagePack 4.0.0, Magick.NET 15.1.2 (ImageMagick 7.1.2-36 security fixes), Serilog 4.4.2, and Serilog.Sinks.File 8.0.0.
- **Tooling** - analyzers and test tooling updated (Meziantou.Analyzer 3.0.346, Microsoft.CodeAnalysis.Analyzers 5.12.0, Microsoft.EntityFrameworkCore.Analyzers 11.0.1, Microsoft.NET.Test.Sdk 18.13.0, coverlet.collector 10.1.1, and xunit.runner.visualstudio 4.0.2). CI uses `actions/dependency-review-action` 5.0.1 and the documentation build uses `mkdocs-material>=9.8.2`.

## Under the Hood

- **991 passing tests** on .NET 11.
- CI, CodeQL, and the release workflow now install the .NET 11 SDK, and the release bundle staging path follows `net11.0`.
- Documentation updated for the .NET 11, C# 15, and Avalonia 12.2.1 stack.
- Version bumped to **3.6.0**.

## Download

- `release_3.6.0_win-x64.zip` - Windows x64
- `release_3.6.0_win-arm64.zip` - Windows ARM64
- `release_3.6.0_linux-x64.zip` - Linux x64
- `release_3.6.0_linux-arm64.zip` - Linux ARM64
- `release_3.6.0_osx-arm64.zip` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent single-file executables and require the [.NET 11.0 runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.5.1 - What's New

This is a maintenance release. Application behavior is unchanged apart from two
diagnostics fixes and dependency updates.

## Fixes & Improvements

- **Test runs can no longer file fake bugs** - a test run used to write its synthetic "test"/marker reports into the real per-user `PendingBugReports.json` queue; the next application launch then uploaded them to the production bug tracker. Test runs now redirect every writable path to a temporary folder, and reports whose recorded base directory belongs to a test host are never queued, logged, or uploaded. Reports left in the queue by older test runs are dropped without an API call.
- **A corrupt pending queue no longer stalls retries** - an entry with a missing report (`"report": null`, for example after a hand edit or a truncated write) made the startup retry throw before the queue could be cleaned up. Malformed entries are now discarded and the remaining reports are still retried.
- **Test isolation cannot be undone accidentally** - the application-data test seam can no longer be cleared, which previously let a concurrently running logger test fall back to the real `%LocalAppData%\FindRomCover` folder.

## Under the Hood

- **991 passing tests** (up from 973), including regressions for the leaked test reports and malformed queue entries.
- **Dependency updates**: Avalonia, Avalonia.Desktop, Avalonia.Fonts.Inter, and Avalonia.Themes.Fluent 12.1.5; Magick.NET 15.1.0, which brings the ImageMagick 7.1.2-35 security fixes (including GHSA-67p3-xhc7-g797, GHSA-gr4q-6v79-qj3g, GHSA-q66g-3m63-78mh, and GHSA-xvqp-rcj6-3h2q); Meziantou.Analyzer 3.0.322; mkdocs-material 9.8.0.
- **Refactor**: Avalonia windows and dialogs moved to `FindRomCover/Views` under the `FindRomCover.Views` namespace; the solution no longer nests the application project in a redundant solution folder.
- Documentation updated for the new project layout, test isolation rules, and dependencies.
- Version bumped to **3.5.1**.

## Download

- `release_3.5.1_win-x64.zip` - Windows x64
- `release_3.5.1_win-arm64.zip` - Windows ARM64
- `release_3.5.1_linux-x64.zip` - Linux x64
- `release_3.5.1_linux-arm64.zip` - Linux ARM64
- `release_3.5.1_osx-arm64.zip` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent single-file executables and require the [.NET 10.0 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.5.0 - What's New

## Reliability & Safety

- **Covers always land on the selected game** - fixed a race where a queued AI pick could combine the previous ROM's candidates with the newly selected ROM, and a cancellation race that could let a superseded local search repopulate the results. AI picks now capture the selection generation and abort if it changed.
- **Existing covers are protected** - manual local saves now ask before replacing a cover, the folder watcher never overwrites a cover that appeared during conversion, and files that are still being written are left alone until the writer releases them.
- **Settings survive upgrades and resets** - legacy migration is retried after transient I/O, a successful migration leaves a marker so deleting `Settings.dat` is a real reset, SQLite sidecars are quarantined together with a corrupt database, and two running instances no longer overwrite each other's settings.
- **Failed settings saves roll back** - AI, API-key, and extension changes are restored when persistence fails instead of silently staying active for the session.
- **Update checks report failures honestly** - offline, rate-limited, or timed-out checks now say the check could not be completed instead of claiming the app is up to date.

## AI & Search

- **More robust AI responses** - truncated output is reported as an output-budget problem, the last verdict object wins over reasoning examples, model lists follow Gemini/Anthropic pagination, and cached verdicts honor custom request parameters and candidate names.
- **Safer AI downloads** - response bodies are streamed with size limits, batch downloads have a 15-second timeout, and oversized decoded images are rejected before they can exhaust memory.
- **Better OpenAI reasoning support** - o-series and gpt-5 requests use the `developer` system role.
- **Cleaner API key handling** - request logging masks both `?key=` and `&key=`.

## Diagnostics & Platform

- **Logging stays bounded and reliable** - app logs roll at 32 MB, bug-report retries distinguish permanent from transient failures, cross-process queues and shared log writes are safe, and trim failures can no longer recurse.
- **Cleaner shutdown** - OS shutdown/logoff is no longer vetoed by the tray close handling, and audio disposal no longer blocks the UI thread.
- **macOS path handling** - the default case-insensitive macOS filesystem is now treated consistently.

## Under the Hood

- **973 passing tests** (up from 930).
- **InspectCode is now a required CI gate** - CI runs JetBrains InspectCode on every push and pull request and fails on any finding; the check is required on `master`.
- **Security hardening** - added `SECURITY.md` and enabled private vulnerability reporting, Dependabot security updates, secret scanning, and push protection.
- Dependency updates: Meziantou.Analyzer 3.0.320 and mkdocs-material 9.7.7.
- Version bumped to **3.5.0**.

## Download

- `release_3.5.0_win-x64.zip` - Windows x64
- `release_3.5.0_win-arm64.zip` - Windows ARM64
- `release_3.5.0_linux-x64.zip` - Linux x64
- `release_3.5.0_linux-arm64.zip` - Linux ARM64
- `release_3.5.0_osx-arm64.zip` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent single-file executables and require the [.NET 10.0 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.4.0 - What's New

## New

- **Custom AI request parameters** - AI Settings now includes an advanced JSON box that is merged into every vision request. Change temperature, `top_p`, output-token budgets, reasoning options, or provider-specific fields without waiting for an application update. Nested objects are merged recursively, `null` removes a default, and structural keys are protected. OpenAI, Anthropic, and Gemini examples are documented in [AI Settings](https://github.com/purelogiccode/FindRomCover/blob/master/docs/ai/settings.md#custom-request-parameters).

## Fixes & Improvements

- **Missing WebView2 runtime is handled cleanly** - when the WebView2 runtime or its loader is missing or incompatible, the app logs an environmental warning, suppresses the generic error dialog, and shows the normal runtime prompt once instead of submitting bug reports ([#68439](https://github.com/purelogiccode/FindRomCover/issues/68439), [#68440](https://github.com/purelogiccode/FindRomCover/issues/68440)).
- **Browser-saved covers convert reliably** - Google Web and Bing Web saves now use the same tolerant Magick.NET pipeline as manual saves. Mislabeled `.png`/`.jpg` files, WebP or JPEG content saved under the wrong extension, truncated PNGs, and `.jfif`, `.jpe`, and `.apng` files are converted to real PNGs. The watcher waits for a stable file before converting and retries transient failures.
- **Custom AI parameters are validated** - invalid JSON is rejected when saving; a hand-edited invalid value is ignored and logged instead of breaking every AI request.

## Under the Hood

- **930 passing tests** (up from 885), including new suites for WebView exception classification, AI request-parameter merging, and watcher conversion.
- **CI/CD hardened** - warnings-as-errors builds, coverage artifacts, cross-platform builds, a formatting/analyzer gate, CodeQL, dependency review, grouped Dependabot updates, release version validation, and documentation/wiki checks on every pull request.
- **Protected releases** - `master` now has rulesets that block force pushes and deletion and require the CI, CodeQL, Pages, and wiki checks before a pull request merges.
- Dependency update: Meziantou.Analyzer 3.0.315.
- Version bumped to **3.4.0**.

## Download

- `release_3.4.0_win-x64.zip` - Windows x64
- `release_3.4.0_win-arm64.zip` - Windows ARM64
- `release_3.4.0_linux-x64.zip` - Linux x64
- `release_3.4.0_linux-arm64.zip` - Linux ARM64
- `release_3.4.0_osx-arm64.zip` - macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library.

All builds are framework-dependent single-file executables and require the [.NET 10.0 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the base runtime; the Windows Desktop Runtime is not required because the UI is Avalonia). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.3.1 - What's New

## Fixes & Improvements

- **Web search no longer errors on launch or exit** — Avalonia's WebView2 adapter can fail while the window is opening or closing (`Operation aborted` / `ERROR_INVALID_STATE` COM exceptions). These framework races were reported as application errors; they are now recognized, logged as transient, and never show an error dialog ([#68285](https://github.com/purelogiccode/FindRomCover/issues/68285), [#68286](https://github.com/purelogiccode/FindRomCover/issues/68286), [#68251](https://github.com/purelogiccode/FindRomCover/issues/68251), [#68252](https://github.com/purelogiccode/FindRomCover/issues/68252)).
- **Web tabs work from managed or read-only installs** — the embedded browser (WebView2 on Windows) now keeps its profile in your per-user data folder (`%LocalAppData%\FindRomCover\WebView2`) instead of next to the executable, so launcher-managed tool folders can no longer abort the web view.
- **Cover files that display can now be used** — "Use This Image" failed with a `Magick.NET error` when the saved file's content did not match its extension (or a partially written PNG had a CRC mismatch), even though the image displayed fine. The save path now falls back to content detection exactly like the display path, and failed saves log the real error message ([#68280](https://github.com/purelogiccode/FindRomCover/issues/68280), [#68282](https://github.com/purelogiccode/FindRomCover/issues/68282), [#68283](https://github.com/purelogiccode/FindRomCover/issues/68283)).
- **Pasting several model IDs is handled** — pasting the whole recommended-models list into the Model box made every AI request fail with "... is not a valid model ID" ([#68255](https://github.com/purelogiccode/FindRomCover/issues/68255)). Only the first ID is kept now, the app tells you when the field was adjusted, and the runtime ignores extra IDs even in hand-edited settings.
- **Screenshot stability** — the screenshot service no longer captures a bitmap that is disposed before the save delegate runs.

## Under the Hood

- **885 passing tests**; screenshot, image-conversion, and model-resolution regressions are covered by new tests.
- The legacy WPF project is gone from the repository and the application icon is back on every window and the tray icon (`FindRomCover/icon/`).
- **True single-file bundles** — the native libraries (Skia, HarfBuzz, Magick.NET, SQLite) are now embedded in the executable; the .NET 10 runtime is still required and never bundled.
- Dependency updates: Avalonia.Controls.WebView 12.1.1, MessagePack 3.1.12, Microsoft.Data.Sqlite / DependencyInjection 10.0.13, EFCore analyzers 10.0.13, Meziantou.Analyzer 3.0.303, .NET test SDK 18.11.0.
- Version bumped to **3.3.1**.

## Download

- `release_3.3.1_win-x64.zip` — Windows x64
- `release_3.3.1_win-arm64.zip` — Windows ARM64
- `release_3.3.1_linux-x64.zip` — Linux x64
- `release_3.3.1_linux-arm64.zip` — Linux ARM64
- `release_3.3.1_osx-arm64.zip` — macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library. Replacing it with a fully cross-platform engine is planned for a future release.

All builds are framework-dependent single-file executables and require the [.NET 10.0 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the **Desktop Runtime** on Windows). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.3.0 — What's New

## Cross-Platform Release (Avalonia)

- **Windows, Linux, and macOS** — the application was migrated from WPF to **Avalonia 12.1.4** and now runs on all three operating systems from a single codebase, with the same themes, accent colors, and dark/light modes.
- **Native web views** — the embedded browser uses WebView2 on Windows, WKWebView on macOS, and WebKitGTK on Linux. When the engine is missing, the affected tab falls back to the system browser and a one-time prompt links to the correct runtime.
- **Per-OS services** — click sounds, screenshots, and data folders all use platform-appropriate implementations (`%LocalAppData%\FindRomCover` on Windows, `~/.local/share/FindRomCover` on Linux, `~/Library/Application Support/FindRomCover` on macOS).

## Fixes & Improvements

- **Covers land on the right game** — recycled context menus now refresh their target, so "Use This Image" can never save a cover to the previously selected ROM.
- **AI query history is protected** — a healthy `QueryHistory.dat` is no longer quarantined when schema creation fails (read-only file, disk full); only real SQLite corruption triggers a fresh database.
- **Quieter bug reports** — network hiccups, invalid API keys, quota limits, corrupt user images, and other environmental failures are logged locally instead of filing automatic bug reports; genuine failures still report exactly once.
- **Small lifecycle fixes** — the progress spinner resumes after tab switches, refreshed watcher registrations keep their full 60-second window, and invalid folder paths also cancel in-flight AI picks.

## Under the Hood

- **879 passing tests** across 68 files; the legacy WPF project has been removed from the repository.
- Service interfaces moved to `Interfaces/`, models/enums to `Models/`; asynchronous methods use the `Async` suffix throughout.
- Version bumped to **3.3.0**.

## Download

- `release_3.3.0_win-x64.zip` — Windows x64
- `release_3.3.0_win-arm64.zip` — Windows ARM64
- `release_3.3.0_linux-x64.zip` — Linux x64
- `release_3.3.0_linux-arm64.zip` — Linux ARM64
- `release_3.3.0_osx-arm64.zip` — macOS Apple Silicon

> **Note:** there is no Intel-Mac build: Magick.NET 15 (the image conversion engine) no longer ships a macOS x64 native library. Replacing it with a fully cross-platform engine is planned for a future release.

All builds are framework-dependent and require the [.NET 10.0 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (the **Desktop Runtime** on Windows). Extract and run `FindRomCover.exe` on Windows or `FindRomCover` on Linux/macOS. Each archive also contains `LICENSE.txt`, `README.md`, and `WhatsNew.md`.

---

# FindRomCover 3.2.2 — What's New

- **Settings menu cleanup** — `Ignore Bracketed Text in Matching` now lives under the **Settings** menu instead of the top level, grouping it with the other matching and display toggles.

## Download

- `release_3.2.2_win-x64.zip` — Windows x64
- `release_3.2.2_win-arm64.zip` — Windows ARM64

Both builds are framework-dependent and require the [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Extract and run `FindRomCover.exe`.

---

# FindRomCover 3.2.1 — What's New

- **New default OpenRouter model** — the OpenRouter provider now defaults to `google/gemma-4-26b-a4b-it`, which follows the cover/box-art instructions more reliably than the previous default. Existing installations keep their configured model; the new default applies to fresh setups and whenever the Model field is left empty.

## Download

- `release_3.2.1_win-x64.zip` — Windows x64
- `release_3.2.1_win-arm64.zip` — Windows ARM64

Both builds are framework-dependent and require the [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Extract and run `FindRomCover.exe`.

---

# FindRomCover 3.2.0 — What's New

## AI Vision Assist (New)

- **AI Pick Best** on the Local Files and Google API tabs: a vision-capable model looks at the candidate images and highlights the best cover (green badge, moved to the front).
- **Cloud or local models**: OpenRouter, OpenAI, Anthropic (Claude), Google Gemini and GLM (Zhipu/Z.AI), plus local OpenAI-compatible servers (Ollama, LM Studio) and custom OpenAI/Anthropic-compatible endpoints.
- **Default OpenRouter model** is now `qwen/qwen3.7-flash`, the cheapest vision-capable model on OpenRouter (roughly $0.21 per 1,000 cover picks).
- **AI Settings** window: provider presets, encrypted API key storage, an editable model picker with **Test / Load Models**, request timeout, candidate/image limits, auto-save threshold, auto-run and verify-on-save toggles.
- **Smart model picker**: the loaded model list is filtered to vision-capable models by default (using provider modality metadata where available and a model-name heuristic otherwise), searchable with a filter box, and cached per provider for 7 days so it is available instantly next time.
- **Verify before saving**: the folder watcher asks the model to confirm that a newly saved image matches the selected game before renaming it. Mismatches are left untouched and reported instead of being silently renamed.
- **AI Batch Fill**: process the whole missing-covers list — local candidates first, optional Google API fallback — saving only when the confidence is above the threshold, with live progress, cancel and per-item results.
- **AI candidate similarity threshold**: the existing filename matcher now pre-filters candidates — only local images whose filename similarity is at or above the configured value (default 70%) are sent to the AI, saving tokens and reducing noise.
- **No duplicate queries**: missing covers that were already queried (manually or by batch fill) are remembered across sessions in the SQLite database `QueryHistory.dat`, so the AI is not asked twice for the same cover. Batch Fill skips them, and the history can be reviewed and cleared in AI Settings.
- Images are downscaled before upload (default 512px) and verdicts are cached for 30 days to keep API usage low.
- **Minimum cover size** — downloads narrower than the configured **Min cover width** (default 200px) are rejected, so tiny thumbnails never become covers.
- **Cover-first API picks** — when ranking Google API results, the model is told to prefer real cover art or an in-game screenshot over a photo of a physical cartridge, cart, or disc.
- **Fixed empty AI responses**: reasoning models (GPT-5 Nano, Qwen3.7 Flash, Gemini thinking models) could spend the entire 400-token output limit on internal reasoning and return no text; the limit is now 4,096 tokens, and a clear error explains the cause if a model still runs out.
- **More reliable batch downloads**: images are requested with browser-like headers, and when a source blocks the full-size Google API image, the provider-hosted thumbnail is used as a fallback instead of failing.
- **Accurate already-filled detection**: cover detection now recognizes every supported image format and sanitized filenames, so the missing list no longer keeps games whose covers are already on disk; Batch Fill reports them once and removes them, and the list refreshes after every run.

## Fixes & Improvements

- **Ignore bracketed text when matching** — a new `Ignore Bracketed Text in Matching` menu option (enabled by default) removes balanced `(...)`, `[...]`, and `{...}` groups from ROM and image names before scoring, so `Game (USA) [En]` matches a cover named `Game`. Works with all three similarity algorithms and with AI candidate pre-filtering.
- **Image download failures no longer trigger bug reports** — a dead or unreachable image host (connection timeout, refused connection, reset) is now logged as a warning and the thumbnail fallback is still tried, instead of aborting the download and filing an automatic bug report ([#67379](https://github.com/purelogiccode/FindRomCover/issues/67379), [#67382](https://github.com/purelogiccode/FindRomCover/issues/67382), [#67383](https://github.com/purelogiccode/FindRomCover/issues/67383), [#67432](https://github.com/purelogiccode/FindRomCover/issues/67432)).
- **"File is being used by another process" when saving covers** — each save attempt now writes to a uniquely named temp file and write failures after all retries return a clear error dialog instead of an unhandled exception, fixing collisions from double-clicks, AI auto-save racing a manual save, and antivirus/sync locks ([#67436](https://github.com/purelogiccode/FindRomCover/issues/67436), [#67437](https://github.com/purelogiccode/FindRomCover/issues/67437), [#67438](https://github.com/purelogiccode/FindRomCover/issues/67438)).
- **Save failure details in the UI** — when a cover cannot be saved, the dialog and log now include the real reason (locked file, permissions) instead of a generic "Failed to save the image." message.
- **Watched folders recover automatically** — a folder that becomes temporarily unreadable (permissions, disconnected drive, antivirus) is logged as a warning, the watcher retries with backoff, and it no longer files automatic bug reports ([#66867](https://github.com/purelogiccode/FindRomCover/issues/66867)).
- **Missing-list selection is kept** — removing an item keeps the selection on the nearest entry instead of resetting to the top.
- **Anthropic and Gemini providers now actually work** — the provider adapters were never selected at runtime, so those requests went to an OpenAI-compatible endpoint and failed. Picks and verification now use the correct native adapter per provider.
- **Covers are protected from accidental replacement** — Google API downloads are verified before they replace an existing cover, the folder watcher no longer overwrites an existing PNG, and startup cleanup only removes the app's own temp files instead of any file containing `.tmp`.
- **Picks never land on the wrong game** — verification, saving, and missing-list removal use the ROM that was selected when the action started, even if the selection changes while the AI is still working.
- **Google API timeouts handled properly** — a timeout now shows a real error instead of "Search canceled." with a stuck progress state, and no longer aborts an entire AI batch fill.
- **OpenAI reasoning models fixed** — `gpt-5-nano` and o-series models are called with `max_completion_tokens` and without `temperature`, which the OpenAI API requires.
- **Large missing lists no longer freeze the AI Batch window** — query-history status is loaded in a single query instead of one database open per item.
- **Sturdier settings storage** — an unreadable settings database is preserved as `Settings.dat.corrupt` instead of being overwritten with defaults, and legacy settings are kept until the SQLite save succeeds.

## Under the Hood

- New `IVisionModelClient` abstraction with native Anthropic Messages API and Gemini `generateContent` adapters; OpenAI, GLM, local and custom OpenAI-compatible endpoints share one adapter, while custom Anthropic-compatible endpoints reuse the Anthropic adapter. Shared prompts, JSON parsing, timeouts and friendly error messages.
- **Settings moved to SQLite**: all settings (including API keys, encrypted) now live in `%LocalAppData%\FindRomCover\Settings.dat`. The old encrypted `settings.dat` is migrated automatically on first start and kept as `settings.dat.legacy`.
- **Full documentation**: a professional documentation site (GitHub Pages) and a synchronized GitHub wiki with side navigation, including release notes and recommended AI models. CI publishes both.
- **Dependency updates**: Magick.NET, NAudio, Microsoft.Extensions.DependencyInjection, the Roslyn/Meziantou analyzers and the .NET test SDK were updated.
- **Log writes are serialized**: the error logger clears and appends under one lock, so entries cannot be lost or truncated during concurrent reporting.
- AI request failures are logged as warnings and never trigger the automatic bug-report pipeline.
- Version bumped to **3.2.0**.
- GitHub Actions CI now builds and tests every push and pull request on Windows.

## Download

- `release_3.2.0_win-x64.zip` — Windows x64
- `release_3.2.0_win-arm64.zip` — Windows ARM64

Both builds are framework-dependent and require the [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Extract and run `FindRomCover.exe`.

---

# FindRomCover 3.1.0 — What's New

## Fixes & Improvements

- **Automatic scan after selecting a folder** — Browsing to your ROM or Image folder now scans automatically as soon as both folders are set. No more wondering why the list stays empty after using "Browse..." ([#1](https://github.com/purelogiccode/FindRomCover/issues/1))
- **Clear scan feedback** — The status bar now reports how many ROM files matched the supported extensions and how many are missing covers. If nothing matches, you get an explicit message instead of a silently empty list. ([#1](https://github.com/purelogiccode/FindRomCover/issues/1))
- **Refresh after editing supported extensions** — Changing the extension list (Settings > Edit Supported Extensions...) now re-scans immediately instead of showing stale results.
- **Repository migrated** — The project now lives at [purelogiccode/FindRomCover](https://github.com/purelogiccode/FindRomCover). The built-in update checker follows the new releases page.

## Under the Hood

- Hardened settings loading: a corrupt `settings.dat` is quarantined as `settings.dat.corrupt` and defaults are restored instead of failing.
- Added a managed PBKDF2 fallback so settings decryption no longer crashes on systems where the OS cryptographic implementation fails.
- Friendlier Google Custom Search API error messages (invalid API key, quota exceeded, bad requests) instead of raw JSON dumps.
- More robust link opening with an `explorer.exe` fallback for systems without a default browser association.
- Version bumped to **3.1.0**.

## Download

- `release_3.1.0_win-x64.zip` — Windows x64
- `release_3.1.0_win-arm64.zip` — Windows ARM64

Both builds are framework-dependent and require the [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Extract and run `FindRomCover.exe`.
