# YT Downloader

A portable Windows desktop application for downloading videos and audio from YouTube and other sites supported by yt-dlp.

Built with **WinUI 3**, **.NET 10**, and **yt-dlp**. No installation required — all dependencies are bundled.

---

## Features

### Simple Mode
- Paste a URL and download in one click
- Supports MP4, MP3, AVI, WAV output formats
- Automatically uses your default browser's cookies for age-restricted or members-only content
- Remembers your last output folder

### Advanced Mode
- **Download queue** — queue multiple URLs for parallel processing (configurable concurrency, default 2)
- **Extended formats** — MKV, WebM, FLAC, OGG, OPUS, M4A
- **Video codec selection** — H.264, H.265/HEVC, AV1, VP9
- **Audio bitrate control** — 128k, 192k, 320k
- **Metadata embedding** — title, uploader, date via `--embed-metadata`
- **Thumbnail embedding and export**
- **SponsorBlock** — automatically remove sponsor segments (ffprobe is bundled)
- **Subtitle support** — download, embed, or write auto-generated subtitles
- **Playlist range** — specify start and end items for playlist downloads
- **Custom output templates** — full yt-dlp `--output` template support
- **Cookie source selection** — choose which browser's cookies to use per download

### General
- **Verbose logging** — stream raw yt-dlp output during downloads; full error output on failure
- **Windows toast notifications** on download completion
- **Post-download actions** — optionally open the output folder or play the finished file with its default app when a download completes (Settings → Preferences)
- **Auto-update check** for yt-dlp on launch
- **Persistent settings and download history**
- **History replay** — re-queue a past download from History with its original options
- **Theme support** — Light, Dark, and System

---

## Bundled Dependencies

| Binary | Purpose |
|--------|---------|
| `yt-dlp.exe` | Core download engine |
| `ffmpeg.exe` | Post-processing and format conversion |
| `AtomicParsley.exe` | Metadata and thumbnail embedding for MP4/M4A |
| `ffprobe.exe` | Video duration probing for SponsorBlock — bundled with the app |

No separate installation of these tools is required.

---

## Requirements

- Windows 10 version 1803 (build 17763) or later
- **x64** (the distributed release targets `win-x64` only)

### To build from source
- Visual Studio 2022
- Windows App SDK workload
- .NET 10 SDK
- Git LFS — the bundled `ffmpeg.exe` / `ffprobe.exe` binaries are stored in Git LFS (they exceed GitHub's 100 MB file limit): `git lfs install && git lfs pull` after cloning
- .NET MAUI workload — only needed to build the cross-platform shell: `dotnet workload install maui`

> **Note:** The project file lists x86 and ARM64 platform targets, but neither CI nor the release pipeline currently builds or tests those configurations. Building for non-x64 targets from source is unsupported and may require additional adjustments.

---

## Project Structure

```
YtDownloader/          # Main WinUI 3 application
  Assets/              # Bundled binaries (yt-dlp, ffmpeg, ffprobe, AtomicParsley)
  Services/            # Windows-specific services (browser detection, notifications, auto-updater, parallel queue)
  Themes/              # Generic.xaml — NavigationView pane background overrides (transparent)
  ViewModels/          # MVVM view models (CommunityToolkit.Mvvm)
  Views/               # XAML pages (DownloadPage, AdvancedPage, SettingsPage, HistoryPage)
YtDownloader.Core/     # Platform-agnostic core (net10.0): models, YtDlpService, settings/history
                       # persistence behind IAppStoragePaths, post-download actions (issue #20)
YtDownloader.Core.Tests/ # Core tests — plain net10.0, buildable and runnable on any OS
YtDownloader.Maui/     # .NET MAUI shell — Simple Mode, Windows first (issue #20; other platforms: #21)
YtDownloader.Tests/    # xUnit test suite for the WinUI app (no network or process calls)
YtDownloaderLauncher/  # Lightweight launcher executable
```

---

## Testing

The project ships a unit test suite under `YtDownloader.Tests/` using **xUnit** and **FluentAssertions**. Tests cover all major services and models using in-memory fakes — no network calls, no spawned processes.

```
dotnet test YtDownloader.Tests/YtDownloader.Tests.csproj -p:Platform=x64
```

The core library has its own suite (`YtDownloader.Core.Tests/`), a plain `net10.0` project that — unlike the WinUI suite — builds and runs on any OS:

```
dotnet test YtDownloader.Core.Tests/YtDownloader.Core.Tests.csproj
```

CI runs the full test suite (with code coverage) and a Release x64 WinUI build on every push and pull request via GitHub Actions. Releases are published automatically when a `v*.*.*` tag is pushed.

---

## Settings

Settings are persisted to `%LocalAppData%\YtDownloader\settings.json`.

| Setting | Default | Description |
|---------|---------|-------------|
| Theme | System | Light / Dark / System |
| Advanced Mode | Off | Enable the Advanced Mode UI |
| Show Notifications | On | Windows toast notifications on completion |
| Post-Download Action | None | None / Open folder / Play file when a download completes |
| Auto-Check Updates | On | Check for a newer yt-dlp on launch |
| Remember Output Folder | On | Restore the last-used output folder |
| Verbose Logging | Off | Show raw yt-dlp output in a log panel |

---

## Roadmap

Roadmap items are tracked as GitHub issues — the [Issues](https://github.com/Jrbesse/YtDownloader/issues) tab is the queue:

- [#15](https://github.com/Jrbesse/YtDownloader/issues/15) — Parallel queue processing
- [#16](https://github.com/Jrbesse/YtDownloader/issues/16) — History replay (re-queue a past download)
- [#17](https://github.com/Jrbesse/YtDownloader/issues/17) — Configurable post-download actions
- [#18](https://github.com/Jrbesse/YtDownloader/issues/18) — Cross-platform support — **decided 2026-12-10: .NET MAUI**, core + platform equivalents, after the items above; work tracked in [#20](https://github.com/Jrbesse/YtDownloader/issues/20) (foundation) and [#21](https://github.com/Jrbesse/YtDownloader/issues/21) (platform equivalents)

*(This checklist was migrated to issues on 2026-12-10; please work from the issues, not from this section.)*
