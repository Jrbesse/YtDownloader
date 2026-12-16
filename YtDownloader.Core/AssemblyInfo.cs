// Internals the test suites poke at: YtDlpService.BuildArguments / ParseProgress,
// YtDlpOutputParser, the AppSettings/HistoryService test constructors, the
// IAppStoragePaths seam, and PostDownloadActions' IProcessLauncher.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("YtDownloader.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("YtDownloader.Core.Tests")]