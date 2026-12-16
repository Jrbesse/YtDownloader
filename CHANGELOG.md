# Changelog

All notable changes to YtDownloader will be documented in this file.
Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed

- Simple Mode history entries, the "Saved to …" message and the completion toast now record the output folder the download actually ran with (the options snapshot), instead of the live form value that can be edited while a download is in flight — matching the snapshot behavior Advanced Mode has had since #16. (#25)

### Added

- Cross-platform foundation (issue #20) — the platform-agnostic logic (data models, yt-dlp argument building and progress parsing, settings/history persistence, post-download actions, and the Simple Mode completion rule) now lives in a portable `YtDownloader.Core` class library (`net10.0`, no Windows-only APIs), with the settings/history storage locations behind an `IAppStoragePaths` abstraction whose default resolves to the same `%LocalAppData%\YtDownloader` folder as before — existing installs are untouched. A first .NET MAUI shell (`YtDownloader.Maui`, Windows-only for now) implements the Simple Mode flow on the shared core: paste URL → preview → download → progress → completion, with history recording and post-download actions. The WinUI app is unchanged in behavior. Platform-specific equivalents (browser cookie detection, notifications, packaging, and the other platform targets) are tracked in #21.
- Configurable post-download actions — a new setting under Settings → Preferences chooses what happens when a download completes: **None** (default — today's behavior, notification only), **Open folder** (opens the output folder in Explorer), or **Play file** (opens the finished file with its default associated app). Applies to both Simple and Advanced modes; in Advanced Mode each queue item fires its own action with the file that item produced. To support Play file, yt-dlp now reports each finished file's final path (`--print after_move:filepath`), which the app captures instead of showing it as progress. (#17)
- History replay — every new history entry records a snapshot of the exact download options it ran with (format, quality, codec, bitrate, SponsorBlock, cookie source, playlist range, thumbnails, subtitles, output template, output folder), and the History page gains a **Re-queue** button that restores those options into the Simple or Advanced form so the download can be run again as-is. Entries persisted by older versions still load; they re-queue with best-effort defaults built from the stored title/URL/format/quality. (#16)
- Parallel queue processing in Advanced Mode — the download queue now runs several downloads at once instead of strictly sequentially. Concurrency is configurable under Settings → Advanced Mode (1–8, default 2). Stop cancels every in-flight download; items that never started are marked cancelled. (#15)

## [1.2.0] - 2026-12-09

### Changed

- Upgraded to .NET 10 LTS (`net10.0-windows10.0.19041.0`) — global.json pins SDK 10, CI/release workflows, launcher and test projects all bumped
- Windows App SDK 1.5.240607001 -> 1.8.260921001
- Windows SDK BuildTools 10.0.22621.756 -> 10.0.28000.3231
- CommunityToolkit.Mvvm 8.2.2 -> 8.4.2
- CommunityToolkit.WinUI.UI.Controls unchanged (7.1.2 was already latest)
- Test stack: Microsoft.NET.Test.Sdk 17.10.0 -> 18.13.0; xunit 2.9.0 -> 2.9.3; xunit.runner.visualstudio 2.8.2 -> 4.0.2; FluentAssertions 6.12.0 -> 7.2.2 (latest Apache-2.0 release — 8.x is under the Xceed non-commercial community license); coverlet.collector 6.0.2 -> 10.1.1
- Bundled yt-dlp 2026.x -> **2026.12.06**
- Bundled ffmpeg/ffprobe -> **9.1** (from gyan.dev essentials)
- AtomicParsley kept at the 2024-06-08 release (no newer release exists)

### Fixed

- In-app yt-dlp updater no longer downloads the binary twice per update (a duplicated download/swap block in `YtDlpUpdaterService`)

## [1.1.0] - 2026-03-28

### Added

- Advanced mode with batch download queue
- SponsorBlock removal integration (`--sponsorblock-remove all`) — `ffprobe.exe` is bundled; no extra setup required
- Browser cookie selection for age-restricted content (Advanced mode)
- Auto-detect default browser cookies in Simple mode (transparent cookie pass-through)
- Playlist range controls (start/end index)
- Video codec override (H.264, H.265/HEVC, AV1, VP9)
- Audio bitrate override (128k, 192k, 320k)
- Subtitle download and embed options
- Thumbnail download and embed options
- Custom yt-dlp output template editor
- Persistent download history with storage diagnostics
- Verbose logging toggle in Settings — displays raw yt-dlp output during downloads; full error output on failure
- AtomicParsley bundled for MP3 thumbnail embedding
- `ffprobe.exe` bundled in `Assets/` alongside `ffmpeg.exe`

### Fixed

- Silent yt-dlp error reporting — stderr is now captured and surfaced to the user
- SponsorBlock downloads failing with exit code 1 ("ffprobe not found") — `ffprobe.exe` is now bundled with the release

### Changed

- Navigation redesigned to NavigationView with Advanced page toggle in Settings
- `YtDlpService.BuildArguments` and `ParseProgress` promoted to `internal` for testability
- `BrowserDetectionService.MapProgIdToBrowser` extracted as `internal static` method
- `HistoryService` and `AppSettings` gained internal test constructors with path injection

### Infrastructure

- Comprehensive unit test suite (`YtDownloader.Tests`) — xUnit + FluentAssertions, no network calls or process spawning
- GitHub Actions CI workflow — tests (with code coverage) and WinUI build run on every push and PR
- GitHub Actions release workflow — tagged `v*.*.*` pushes auto-create a GitHub Release with ZIP artifact
- PR template with testing checklist

---

## [1.0.0] - Initial release

### Added

- Single video and playlist download (MP4, MP3, AVI, WAV)
- Quality selection (Best available through 360p)
- Real-time progress display with speed and ETA
- Download cancellation
- Output folder picker with remembered last-used folder
- Video preview card (thumbnail, title, channel, duration)
- Theme support (System / Light / Dark)
- Windows toast notifications on completion
- Silent yt-dlp auto-updater
- Lightweight launcher executable
