namespace Yoinks.ViewModels;

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Microsoft.UI.Dispatching;
using Yoinks.Core.Diagnostics;
using Yoinks.Core.Files;
using Yoinks.Core.Formats;
using Yoinks.Core.Models;
using Yoinks.Core.Settings;
using Yoinks.Core.Text;
using Yoinks.Core.Tools;
using Yoinks.Core.YtDlp;
using Yoinks.Services;

/// <summary>
/// Everything the main window does. All long-running work is async and cancellable, and no
/// method here touches XAML — the view only binds.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IToolLocator _toolLocator;
    private readonly IYtDlpService _engine;
    private readonly IFileService _files;
    private readonly IClipboardService _clipboard;
    private readonly IShellService _shell;
    private readonly IThemeService _theme;
    private readonly ILog _log;
    private readonly DispatcherQueue _dispatcher;
    private readonly Core.Tools.ToolDownloader _toolDownloader;

    private CancellationTokenSource? _operationCts;
    private string? _jobTempDirectory;
    private ProbeOutcome? _lastProbe;
    private IDictionary<ToolKind, ToolInfo> _tools = new Dictionary<ToolKind, ToolInfo>();
    private bool _disposed;

    private DownloadState _state = DownloadState.Empty;
    private string _url = string.Empty;
    private string _statusTitle = string.Empty;
    private string _statusDetail = string.Empty;
    private string _errorText = string.Empty;
    private string _suggestionUrl = string.Empty;
    private bool _showClipboardSuggestion;
    private double? _progressFraction;
    private string _progressPrimary = string.Empty;
    private string _progressSecondary = string.Empty;
    private string _resultPath = string.Empty;
    private string _resultFolder = string.Empty;
    private string _mediaTitle = string.Empty;
    private string _mediaMeta = string.Empty;
    private FormatRowViewModel? _selectedFormat;
    private bool _isBusy;
    private bool _canCancel;
    private bool _ffmpegAvailable;
    private bool _denoAvailable;
    private string _dependencyWarning = string.Empty;
    private string _downloadDirectory = string.Empty;
    private bool _minimizeToTray;
    private string _phaseLabel = string.Empty;
    private bool _ytDlpFound;
    private bool _isDownloadingTool;
    private double _toolDownloadProgress;
    private string _toolDownloadStatus = string.Empty;

    public MainViewModel(
        ISettingsService settings,
        IToolLocator toolLocator,
        IYtDlpService engine,
        IFileService files,
        IClipboardService clipboard,
        IShellService shell,
        IThemeService theme,
        ILog log,
        DispatcherQueue dispatcher)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _toolLocator = toolLocator ?? throw new ArgumentNullException(nameof(toolLocator));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _toolDownloader = new Core.Tools.ToolDownloader(log);

        _downloadDirectory = settings.Current.DownloadDirectory ?? ShellService.ResolveDefaultDownloadDirectory();
        _minimizeToTray = settings.Current.MinimizeToTrayOnClose;

        ResolveUrlCommand = new RelayCommand(ResolveFromTextBox, () => !IsBusy && UrlValidator.IsValidHttpUrl(Url));
        PasteCommand = new RelayCommand(PasteFromClipboard, () => !IsBusy);
        UseSuggestionCommand = new RelayCommand(UseSuggestion, () => !IsBusy && SuggestionUrl.Length > 0);
        DismissSuggestionCommand = new RelayCommand(() => ShowClipboardSuggestion = false, () => !IsBusy);
        DownloadCommand = new RelayCommand(BeginDownload, () => CanDownload);
        CancelCommand = new RelayCommand(CancelOperation, () => CanCancel);
        OpenFolderCommand = new RelayCommand(OpenResultFolder, () => ResultFolder.Length > 0);
        RevealFileCommand = new RelayCommand(RevealResultFile, () => ResultPath.Length > 0);
        StartOverCommand = new RelayCommand(StartOver, () => !IsBusy);
        SelectFormatCommand = new RelayCommand<FormatRowViewModel>(SelectFormat);
        DownloadYtDlpCommand = new RelayCommand(() => _ = DownloadYtDlpAsync(), () => CanDownloadYtDlp);
    }

    // ---- Observable state --------------------------------------------------------

    public ObservableCollection<FormatRowViewModel> Formats { get; } = [];

    public DownloadState State
    {
        get => _state;
        private set
        {
            if (!SetProperty(ref _state, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(IsResolving));
            OnPropertyChanged(nameof(IsFormatsReady));
            OnPropertyChanged(nameof(IsDownloading));
            OnPropertyChanged(nameof(IsPostProcessing));
            OnPropertyChanged(nameof(IsCompleted));
            OnPropertyChanged(nameof(IsCancelled));
            OnPropertyChanged(nameof(IsFailed));
            OnPropertyChanged(nameof(CanDownload));
            OnPropertyChanged(nameof(ShowFormatList));
            OnPropertyChanged(nameof(ShowProgressArea));
            OnPropertyChanged(nameof(ShowResultArea));
            OnPropertyChanged(nameof(ShowErrorArea));
            OnPropertyChanged(nameof(ShowIntroHeading));
            RaiseCommandStates();
        }
    }

    public bool IsEmpty => State is DownloadState.Empty or DownloadState.ClipboardSuggestion;
    public bool IsResolving => State == DownloadState.Resolving;
    public bool IsFormatsReady => State == DownloadState.FormatsReady;
    public bool IsDownloading => State == DownloadState.Downloading;
    public bool IsPostProcessing => State == DownloadState.PostProcessing;
    public bool IsCompleted => State == DownloadState.Completed;
    public bool IsCancelled => State == DownloadState.Cancelled;
    public bool IsFailed => State == DownloadState.Failed;

    public bool ShowFormatList => State == DownloadState.FormatsReady;
    public bool ShowProgressArea => State is DownloadState.Downloading or DownloadState.PostProcessing;
    public bool ShowResultArea => State is DownloadState.Completed or DownloadState.Cancelled;
    public bool ShowErrorArea => State == DownloadState.Failed;

    /// <summary>
    /// The generic task heading belongs to the start screen. Once results are on screen the
    /// media title (or the state heading) becomes the title, so the task heading is hidden and
    /// the page never shows two large titles at once.
    /// </summary>
    public bool ShowIntroHeading => State is DownloadState.Empty or DownloadState.ClipboardSuggestion or DownloadState.Resolving;

    public string Url
    {
        get => _url;
        set
        {
            if (SetProperty(ref _url, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public string StatusTitle
    {
        get => _statusTitle;
        private set => SetProperty(ref _statusTitle, value);
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    public string PhaseLabel
    {
        get => _phaseLabel;
        private set => SetProperty(ref _phaseLabel, value);
    }

    public string ErrorText
    {
        get => _errorText;
        private set => SetProperty(ref _errorText, value);
    }

    public string SuggestionUrl
    {
        get => _suggestionUrl;
        private set
        {
            if (SetProperty(ref _suggestionUrl, value))
            {
                OnPropertyChanged(nameof(SuggestionLabel));
            }
        }
    }

    public string SuggestionLabel => UrlValidator.PlatformLabel(SuggestionUrl) is { Length: > 0 } platform
        ? $"В буфере обмена — ссылка {platform}"
        : "В буфере обмена есть ссылка";

    public bool ShowClipboardSuggestion
    {
        get => _showClipboardSuggestion;
        private set => SetProperty(ref _showClipboardSuggestion, value);
    }

    /// <summary>Null means "indeterminate": the UI shows an animated bar, not a fake percent.</summary>
    public double? ProgressFraction
    {
        get => _progressFraction;
        private set
        {
            if (SetProperty(ref _progressFraction, value))
            {
                OnPropertyChanged(nameof(IsProgressIndeterminate));
                OnPropertyChanged(nameof(ProgressPercentText));
            }
        }
    }

    public bool IsProgressIndeterminate => ProgressFraction is null;

    public string ProgressPercentText => ProgressFraction is { } f ? Humanize.Percent(f) : string.Empty;

    public string ProgressPrimary
    {
        get => _progressPrimary;
        private set => SetProperty(ref _progressPrimary, value);
    }

    public string ProgressSecondary
    {
        get => _progressSecondary;
        private set => SetProperty(ref _progressSecondary, value);
    }

    public string ResultPath
    {
        get => _resultPath;
        private set
        {
            if (SetProperty(ref _resultPath, value))
            {
                OnPropertyChanged(nameof(ResultPathDisplay));
                RaiseCommandStates();
            }
        }
    }

    public string ResultPathDisplay => Humanize.ShortenPath(ResultPath, 72);

    public string ResultFolder
    {
        get => _resultFolder;
        private set
        {
            if (SetProperty(ref _resultFolder, value))
            {
                OnPropertyChanged(nameof(ResultFolderDisplay));
                RaiseCommandStates();
            }
        }
    }

    public string ResultFolderDisplay => Humanize.ShortenPath(ResultFolder, 60);

    public string MediaTitle
    {
        get => _mediaTitle;
        private set => SetProperty(ref _mediaTitle, value);
    }

    public string MediaMeta
    {
        get => _mediaMeta;
        private set => SetProperty(ref _mediaMeta, value);
    }

    public FormatRowViewModel? SelectedFormat
    {
        get => _selectedFormat;
        private set
        {
            if (!SetProperty(ref _selectedFormat, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanDownload));
            RaiseCommandStates();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanDownload));
            OnPropertyChanged(nameof(IsInputEnabled));
            RaiseCommandStates();
        }
    }

    public bool IsInputEnabled => !IsBusy;

    public bool CanCancel
    {
        get => _canCancel;
        private set
        {
            if (!SetProperty(ref _canCancel, value))
            {
                return;
            }

            RaiseCommandStates();
        }
    }

    public bool CanDownload => !IsBusy && SelectedFormat is not null && State == DownloadState.FormatsReady;

    public bool FfmpegAvailable
    {
        get => _ffmpegAvailable;
        private set
        {
            if (SetProperty(ref _ffmpegAvailable, value))
            {
                OnPropertyChanged(nameof(SelectedNeedsFfmpegButMissing));
                OnPropertyChanged(nameof(CanDownload));
            }
        }
    }

    public bool DenoAvailable
    {
        get => _denoAvailable;
        private set => SetProperty(ref _denoAvailable, value);
    }

    /// <summary>Warning shown when the selected format needs FFmpeg and it is missing.</summary>
    public bool SelectedNeedsFfmpegButMissing =>
        SelectedFormat?.RequiresFfmpeg == true && !FfmpegAvailable;

    public string DependencyWarning
    {
        get => _dependencyWarning;
        private set
        {
            if (SetProperty(ref _dependencyWarning, value))
            {
                OnPropertyChanged(nameof(HasDependencyWarning));
            }
        }
    }

    public bool HasDependencyWarning => DependencyWarning.Length > 0;

    /// <summary>Short title shown above the progress bar.</summary>
    public string MediaTitleShort => Humanize.ShortenPath(MediaTitleOrStatus(), 68);

    /// <summary>0..1 value for the progress bar; 0 when indeterminate.</summary>
    public double ProgressValue => ProgressFraction ?? 0d;

    public bool HasPhaseLabel => PhaseLabel.Length > 0;

    /// <summary>Retry is only meaningful for transient/lookup failures, not for user actions.</summary>
    public bool CanRetry => State == DownloadState.Failed
                            && LastErrorKind is not (DownloadErrorKind.UserCancelled
                                or DownloadErrorKind.InvalidUrl
                                or DownloadErrorKind.UnsupportedUrl);

    /// <summary>Show a "settings" affordance when the failure is about a missing tool.</summary>
    public bool ShowSettingsOnError =>
        State == DownloadState.Failed
        && LastErrorKind is DownloadErrorKind.FfmpegMissing
            or DownloadErrorKind.JavaScriptRuntimeMissing
            or DownloadErrorKind.ToolMissing;

    /// <summary>Contextual keyboard hint shown in the footer.</summary>
    public string FooterHint => State switch
    {
        DownloadState.FormatsReady when Formats.Count > 0 =>
            Formats.Count >= 9
                ? "1–9 выбрать · Enter скачать · Esc отмена"
                : "Enter скачать · Tab к настройкам",
        DownloadState.FormatsReady => "Enter скачать",
        DownloadState.Completed => "Enter открыть папку",
        DownloadState.Failed => "Enter повторить · Esc новая ссылка",
        DownloadState.Downloading or DownloadState.PostProcessing => "Esc отмена",
        _ => "Ctrl+V вставить · Ctrl+Shift+Y показать окно",
    };

    // ---- yt-dlp bootstrap -------------------------------------------------------

    /// <summary>True when yt-dlp could not be found, so the app offers to fetch it.</summary>
    public bool NeedsYtDlpDownload => !YtDlpFound && !IsBusy && State != DownloadState.Downloading;

    public bool YtDlpFound { get => _ytDlpFound; private set => SetProperty(ref _ytDlpFound, value); }

    public bool CanDownloadYtDlp => NeedsYtDlpDownload && !_isDownloadingTool;

    public bool IsDownloadingTool
    {
        get => _isDownloadingTool;
        private set
        {
            if (!SetProperty(ref _isDownloadingTool, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanDownloadYtDlp));
            OnPropertyChanged(nameof(NeedsYtDlpDownload));
            RaiseCommandStates();
        }
    }

    public double ToolDownloadProgress
    {
        get => _toolDownloadProgress;
        private set => SetProperty(ref _toolDownloadProgress, value);
    }

    public string ToolDownloadStatus
    {
        get => _toolDownloadStatus;
        private set => SetProperty(ref _toolDownloadStatus, value);
    }

    /// <summary>
    /// Fetches yt-dlp from its official release, verifying the vendor SHA-256 before the
    /// binary is put in place. Only runs on an explicit user action.
    /// </summary>
    public async Task DownloadYtDlpAsync()
    {
        if (_isDownloadingTool)
        {
            return;
        }

        IsDownloadingTool = true;
        ToolDownloadStatus = "Загрузка yt-dlp…";
        ToolDownloadProgress = 0d;

        try
        {
            var progress = new Progress<double>(p =>
            {
                if (_dispatcher.HasThreadAccess)
                {
                    ToolDownloadProgress = p;
                    return;
                }

                _dispatcher.TryEnqueue(() => ToolDownloadProgress = p);
            });

            var result = await Task.Run(
                () => _toolDownloader.DownloadAsync(ToolKind.YtDlp, progress)).ConfigureAwait(true);

            if (!result.Success)
            {
                ToolDownloadStatus = result.Error ?? "Не удалось скачать yt-dlp.";
                _log.Warn($"yt-dlp download failed: {result.Error}");
                return;
            }

            ToolDownloadStatus = $"yt-dlp готов ({result.Version ?? "версия неизвестна"})";
            _log.Info($"yt-dlp installed at {result.Path}");

            // Re-discover tools so the rest of the UI sees the new binary immediately.
            await RefreshToolsAsync().ConfigureAwait(true);
            OnPropertyChanged(nameof(NeedsYtDlpDownload));
        }
        catch (Exception ex)
        {
            _log.Error("Tool download failed unexpectedly.", ex);
            ToolDownloadStatus = "Не удалось скачать yt-dlp.";
        }
        finally
        {
            IsDownloadingTool = false;
        }
    }

    private string MediaTitleOrStatus() =>
        StatusTitle.Length > 0 && StatusTitle != "Вставьте ссылку, чтобы увидеть доступные форматы"
            ? StatusTitle
            : MediaMeta;

    public string DownloadDirectory
    {
        get => _downloadDirectory;
        private set
        {
            if (SetProperty(ref _downloadDirectory, value))
            {
                OnPropertyChanged(nameof(DownloadDirectoryDisplay));
                OnPropertyChanged(nameof(FolderButtonName));
            }
        }
    }

    public string DownloadDirectoryDisplay => Humanize.ShortenPath(DownloadDirectory, 56);

    /// <summary>Accessible name of the clickable footer folder (opens the folder picker).</summary>
    public string FolderButtonName => $"Папка загрузки: {DownloadDirectory}. Нажмите, чтобы изменить.";

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (SetProperty(ref _minimizeToTray, value))
            {
                PersistSettings(s => s with { MinimizeToTrayOnClose = value });
            }
        }
    }

    // ---- Commands ---------------------------------------------------------------

    public RelayCommand ResolveUrlCommand { get; }
    public RelayCommand PasteCommand { get; }
    public RelayCommand UseSuggestionCommand { get; }
    public RelayCommand DismissSuggestionCommand { get; }
    public RelayCommand DownloadCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand RevealFileCommand { get; }
    public RelayCommand StartOverCommand { get; }
    public RelayCommand<FormatRowViewModel> SelectFormatCommand { get; }

    /// <summary>Downloads yt-dlp when it is missing on this machine.</summary>
    public RelayCommand DownloadYtDlpCommand { get; }

    /// <summary>Raised when the window should be brought forward (hotkey/tray/second instance).</summary>
    public event EventHandler? BringToFrontRequested;

    /// <summary>Raised when the user asked to quit from the tray menu.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Raised once a download has been verified and moved to the destination folder.</summary>
    public event EventHandler<DownloadCompletedEventArgs>? DownloadCompleted;

    // ---- Lifecycle --------------------------------------------------------------

    /// <summary>
    /// Startup work: locate tools and offer a clipboard suggestion. Deliberately does NOT
    /// start a download.
    /// </summary>
    public async Task InitializeAsync()
    {
        await RefreshToolsAsync().ConfigureAwait(true);
        TryOfferClipboardSuggestion();
        StatusTitle = "Вставьте ссылку, чтобы увидеть доступные форматы";
        State = ShowClipboardSuggestion ? DownloadState.ClipboardSuggestion : DownloadState.Empty;
    }

    /// <summary>
    /// Last discovered tool snapshot. The settings dialog uses it to render tool rows
    /// immediately, then refreshes them in the background instead of blocking on probes.
    /// </summary>
    public IReadOnlyDictionary<ToolKind, ToolInfo> ToolSnapshot =>
        _tools is IReadOnlyDictionary<ToolKind, ToolInfo> snapshot
            ? snapshot
            : new Dictionary<ToolKind, ToolInfo>();

    /// <summary>Re-runs tool discovery (used after the user edits a path in settings).</summary>
    public async Task RefreshToolsAsync()
    {
        try
        {
            // ToolLocator starts four processes; the synchronous part of LocateAllAsync can take
            // ~1.4s on this machine. Run it on the thread pool so discovery never freezes the UI
            // (previously it blocked Settings open, Save and the theme switch).
            var locator = _toolLocator;
            _tools = await Task.Run(() => locator.LocateAllAsync()).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.Error("Tool discovery failed.", ex);
            _tools = new Dictionary<ToolKind, ToolInfo>();
        }

        FfmpegAvailable = _tools.TryGetValue(ToolKind.Ffmpeg, out var ffmpeg) && ffmpeg.Found;
        DenoAvailable = _tools.TryGetValue(ToolKind.Deno, out var deno) && deno.Found;

        var missing = new List<string>();
        if (!(_tools.TryGetValue(ToolKind.YtDlp, out var ytdlp) && ytdlp.Found))
        {
            missing.Add("yt-dlp");
        }

        YtDlpFound = !missing.Contains("yt-dlp");
        OnPropertyChanged(nameof(NeedsYtDlpDownload));
        OnPropertyChanged(nameof(CanDownloadYtDlp));

        if (!FfmpegAvailable)
        {
            missing.Add("FFmpeg");
        }

        DependencyWarning = missing.Count == 0
            ? string.Empty
            : "Не найдено: " + string.Join(", ", missing) + ". Загрузка недоступна или ограничена — укажите пути в настройках.";

        if (!DenoAvailable)
        {
            // Deno is not fatal (some sites work without it), but YouTube quality/support suffers.
            var suffix = "Для полноценной поддержки YouTube нужен Deno.";
            DependencyWarning = DependencyWarning.Length == 0
                ? suffix + " Укажите путь в настройках."
                : DependencyWarning + " " + suffix;
        }
    }

    /// <summary>Refreshes settings-derived values after the settings page changed something.</summary>
    public void ReloadSettings()
    {
        var current = _settings.Load();
        DownloadDirectory = current.DownloadDirectory ?? ShellService.ResolveDefaultDownloadDirectory();
        MinimizeToTray = current.MinimizeToTrayOnClose;
    }

    private void PersistSettings(Func<AppSettings, AppSettings> mutate)
    {
        try
        {
            var current = _settings.Load();
            var updated = mutate(current);
            _settings.Save(updated);
        }
        catch (Exception ex)
        {
            _log.Error("Saving settings failed.", ex);
        }
    }

    // ---- Clipboard suggestion ---------------------------------------------------

    /// <summary>
    /// Checks the clipboard once. Only offers a suggestion; never downloads and never
    /// overwrites text the user already typed.
    /// </summary>
    public void TryOfferClipboardSuggestion()
    {
        if (Url.Length > 0)
        {
            // Do not replace or compete with what the user is already typing.
            return;
        }

        if (!_clipboard.TryGetSingleUrl(out var url))
        {
            ShowClipboardSuggestion = false;
            return;
        }

        SuggestionUrl = url;
        ShowClipboardSuggestion = true;

        if (State == DownloadState.Empty)
        {
            State = DownloadState.ClipboardSuggestion;
        }
    }

    private void UseSuggestion()
    {
        if (SuggestionUrl.Length == 0)
        {
            return;
        }

        Url = SuggestionUrl;
        ShowClipboardSuggestion = false;
        _ = ResolveAsync();
    }

    private void PasteFromClipboard()
    {
        if (!_clipboard.TryGetSingleUrl(out var url))
        {
            // Helpful, non-destructive feedback: keep whatever the user typed.
            var raw = _clipboard.TryGetSingleUrl(out _) ? string.Empty : "В буфере обмена нет подходящей ссылки.";
            SetTransientStatus(raw);
            return;
        }

        Url = url;
        ShowClipboardSuggestion = false;
        _ = ResolveAsync();
    }

    private void ResolveFromTextBox()
    {
        if (!UrlValidator.IsValidHttpUrl(Url))
        {
            Fail(
                DownloadErrorKind.InvalidUrl,
                "Введите корректную ссылку вида https://…",
                string.Empty);
            return;
        }

        _ = ResolveAsync();
    }

    // ---- Metadata resolution ----------------------------------------------------

    /// <summary>Resolves metadata. Safe to call concurrently: a new run cancels the old one.</summary>
    public async Task ResolveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!UrlValidator.IsValidHttpUrl(Url))
        {
            Fail(DownloadErrorKind.InvalidUrl, "Введите корректную ссылку вида https://…", string.Empty);
            return;
        }

        ShowClipboardSuggestion = false;
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        IsBusy = true;
        CanCancel = true;
        State = DownloadState.Resolving;
        StatusTitle = "Получение форматов…";
        StatusDetail = UrlValidator.PlatformLabel(Url) ?? string.Empty;
        ErrorText = string.Empty;
        Formats.Clear();
        SelectedFormat = null;
        MediaTitle = string.Empty;
        MediaMeta = string.Empty;

        string? job = null;
        try
        {
            job = _files.CreateJobTempDirectory();
            var paths = BuildPaths();
            if (paths is null)
            {
                Fail(
                    DownloadErrorKind.ToolMissing,
                    "Не найден yt-dlp. Укажите путь к yt-dlp.exe в настройках.",
                    "yt-dlp not located");
                return;
            }

            var probe = await _engine.ProbeAsync(paths, Url.Trim(), job, ct).ConfigureAwait(true);

            if (ct.IsCancellationRequested || probe.ErrorKind == DownloadErrorKind.UserCancelled)
            {
                _files.CleanupJob(job);
                State = DownloadState.Cancelled;
                StatusTitle = "Операция отменена";
                StatusDetail = string.Empty;
                return;
            }

            if (!probe.Success)
            {
                _files.CleanupJob(job);
                _log.Warn($"Probe failed: {probe.ErrorKind} — {probe.Diagnostic}");
                Fail(probe.ErrorKind, probe.ErrorMessage ?? "Не удалось получить форматы.", probe.Diagnostic ?? string.Empty);
                return;
            }

            _lastProbe = probe;
            _jobTempDirectory = job;
            job = null; // ownership transferred

            var info = probe.Info!;
            var built = FormatSelector.Build(info, _settings.Current.PreferredResolution);

            PopulateFormats(info, built);

            if (Formats.Count == 0)
            {
                CleanupJobDirectory();
                Fail(
                    DownloadErrorKind.NoFormats,
                    "Для этого материала не найдено доступных форматов.",
                    "no usable formats");
                return;
            }

            State = DownloadState.FormatsReady;
            StatusTitle = info.Title;
            StatusDetail = BuildMediaMeta(info);
        }
        catch (OperationCanceledException)
        {
            State = DownloadState.Cancelled;
            StatusTitle = "Операция отменена";
            StatusDetail = string.Empty;
        }
        catch (Exception ex)
        {
            _log.Error("Resolve failed unexpectedly.", ex);
            Fail(DownloadErrorKind.Unknown, "Не удалось получить форматы. Попробуйте ещё раз.", ex.Message);
        }
        finally
        {
            if (job is not null)
            {
                _files.CleanupJob(job);
            }

            IsBusy = false;
            CanCancel = false;
        }
    }

    private void PopulateFormats(VideoInfo info, FormatSelector.BuildResult built)
    {
        Formats.Clear();

        var index = 1;
        foreach (var option in built.Options)
        {
            Formats.Add(new FormatRowViewModel(option, index, isLast: index == built.Options.Count));
            index++;
        }

        // Pre-select the first row (the preferred resolution) so Download is actionable.
        if (Formats.Count > 0)
        {
            SelectedFormat = Formats[0];
            SelectedFormat.IsSelected = true;
        }
    }

    private static string BuildMediaMeta(VideoInfo info)
    {
        var parts = new List<string>(4);

        if (info.Uploader is { Length: > 0 } uploader)
        {
            parts.Add(uploader);
        }

        if (info.Duration is { } duration)
        {
            parts.Add(Humanize.Duration(duration));
        }

        if (info.ViewCount is { } views && views > 0)
        {
            parts.Add(Humanize.Count(views) + " просмотров");
        }

        if (info.WasPlaylist)
        {
            parts.Add("плейлист: взят первый элемент");
        }

        return string.Join(" · ", parts);
    }

    private void SelectFormat(FormatRowViewModel? row)
    {
        if (row is null || IsBusy)
        {
            return;
        }

        foreach (var item in Formats)
        {
            item.IsSelected = ReferenceEquals(item, row);
        }

        SelectedFormat = row;
    }

    /// <summary>Selects a row by its 1-based index (number-key shortcut).</summary>
    public void SelectFormatByIndex(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > Formats.Count)
        {
            return;
        }

        SelectFormat(Formats[oneBasedIndex - 1]);
    }

    // ---- Download ---------------------------------------------------------------

    private void BeginDownload() => _ = DownloadAsync();

    /// <summary>Runs the download for the selected format.</summary>
    public async Task DownloadAsync()
    {
        if (!CanDownload || SelectedFormat is null || _lastProbe?.Info is null)
        {
            return;
        }

        var info = _lastProbe.Info;
        var option = SelectedFormat.Option;

        // Refuse early when the operation cannot succeed without FFmpeg.
        if (option.RequiresFfmpeg && !FfmpegAvailable)
        {
            Fail(
                DownloadErrorKind.FfmpegMissing,
                option.Kind == FormatKind.AudioMp3
                    ? "Для создания MP3 требуется FFmpeg. Укажите путь к ffmpeg.exe в настройках."
                    : "Для объединения видео и аудио требуется FFmpeg. Укажите путь к ffmpeg.exe в настройках.",
                "ffmpeg missing at download start");
            return;
        }

        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        IsBusy = true;
        CanCancel = true;
        State = DownloadState.Downloading;
        ProgressFraction = null;
        ProgressPrimary = "0%";
        ProgressSecondary = "Подготовка…";
        PhaseLabel = string.Empty;
        ErrorText = string.Empty;

        var job = _jobTempDirectory ?? _files.CreateJobTempDirectory();
        _jobTempDirectory = job;

        // Run the engine entirely on the thread pool: no process or JSON work on the UI thread.
        var progress = new Progress<DownloadProgress>(OnProgressReported);
        var phase = new Progress<DownloadPhase>(OnPhaseReported);

        DownloadOutcome outcome;
        try
        {
            var paths = BuildPaths();
            if (paths is null)
            {
                Fail(DownloadErrorKind.ToolMissing, "Не найден yt-dlp. Укажите путь в настройках.", "yt-dlp missing");
                return;
            }

            var fileName = FileNaming.BuildFileName(info.Title, info.Id, option.OutputExtension ?? "bin");

            outcome = await Task.Run(
                () => _engine.DownloadAsync(
                    paths,
                    new DownloadRequest(Url.Trim(), job, option, _lastProbe.InfoJsonPath, fileName, info.Id),
                    progress,
                    phase,
                    ct),
                ct).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            HandleCancelled();
            return;
        }
        catch (Exception ex)
        {
            _log.Error("Download failed unexpectedly.", ex);
            CleanupJobDirectory();
            Fail(DownloadErrorKind.Unknown, "Не удалось выполнить загрузку.", ex.Message);
            return;
        }
        finally
        {
            IsBusy = false;
            CanCancel = false;
        }

        await FinalizeOutcomeAsync(outcome, option).ConfigureAwait(true);
    }

    private async Task FinalizeOutcomeAsync(DownloadOutcome outcome, FormatOption option)
    {
        if (outcome.Cancelled)
        {
            HandleCancelled();
            return;
        }

        if (!outcome.Success)
        {
            CleanupJobDirectory();
            _log.Warn($"Download failed: {outcome.ErrorKind} — {outcome.Diagnostic}");
            Fail(
                outcome.ErrorKind,
                outcome.ErrorMessage ?? "Не удалось выполнить загрузку.",
                outcome.Diagnostic ?? string.Empty);
            return;
        }

        var produced = outcome.ProducedFilePath!;

        // Move the verified artifact into the destination folder, resolving name conflicts.
        string finalPath;
        try
        {
            if (!_files.EnsureDirectory(DownloadDirectory, out var dirError))
            {
                Fail(DownloadErrorKind.AccessDenied, "Не удалось получить доступ к папке сохранения.", dirError ?? string.Empty);
                return;
            }

            var desiredName = Path.GetFileName(produced);
            finalPath = _files.MoveToDestination(produced, DownloadDirectory, desiredName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _log.Error("Moving the finished file failed.", ex);
            CleanupJobDirectory();
            Fail(DownloadErrorKind.SaveFailed, "Не удалось сохранить файл в выбранную папку.", ex.Message);
            return;
        }

        // Verify the final artifact before claiming success.
        try
        {
            var info = new FileInfo(finalPath);
            if (!info.Exists || info.Length <= 0)
            {
                Fail(DownloadErrorKind.VerificationFailed, "Итоговый файл не найден после сохранения.", finalPath);
                return;
            }

            if (option.Kind == FormatKind.AudioMp3
                && !info.Extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                Fail(DownloadErrorKind.AudioExtractionFailed, "Файл MP3 не был создан.", finalPath);
                return;
            }

            ResultPath = finalPath;
            ResultFolder = DownloadDirectory;
            ProgressFraction = 1d;
            ProgressPrimary = "100%";
            ProgressSecondary = Humanize.Bytes(info.Length);
            State = DownloadState.Completed;
            StatusTitle = "Готово";
            StatusDetail = Path.GetFileName(finalPath);
            _log.Info($"Saved '{Path.GetFileName(finalPath)}' ({info.Length} bytes).");

            // "Dynamic Island" completion pill (separate topmost window, shown by App).
            var optionLine = Humanize.FormatOptionLine(
                option.Height, option.SizeBytes, option.SizeIsApproximate, option.OutputExtension, option.VideoCodec);
            var metaParts = new List<string>(3);
            if (!string.IsNullOrWhiteSpace(MediaTitle))
            {
                metaParts.Add(MediaTitle);
            }

            if (!string.IsNullOrWhiteSpace(optionLine))
            {
                metaParts.Add(optionLine);
            }

            metaParts.Add(Humanize.Bytes(info.Length));
            DownloadCompleted?.Invoke(this, new DownloadCompletedEventArgs
            {
                FilePath = finalPath,
                Folder = DownloadDirectory,
                FileName = Path.GetFileName(finalPath),
                SizeBytes = info.Length,
                SizeText = Humanize.Bytes(info.Length),
                OptionLine = optionLine,
                MediaTitle = MediaTitle,
                MetaLine = string.Join(" · ", metaParts),
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Fail(DownloadErrorKind.VerificationFailed, "Не удалось проверить итоговый файл.", ex.Message);
            return;
        }
        finally
        {
            CleanupJobDirectory();
        }

        await Task.CompletedTask;
    }

    private void HandleCancelled()
    {
        CleanupJobDirectory();
        State = DownloadState.Cancelled;
        StatusTitle = "Загрузка отменена";
        StatusDetail = "Временные файлы удалены";
        ProgressFraction = null;
        ProgressPrimary = string.Empty;
        ProgressSecondary = string.Empty;
        PhaseLabel = string.Empty;
    }

    private void CancelOperation()
    {
        if (!CanCancel)
        {
            return;
        }

        try
        {
            _operationCts?.Cancel();
            StatusDetail = "Отмена…";
        }
        catch (ObjectDisposedException)
        {
            // Already finished.
        }
    }

    private void OnProgressReported(DownloadProgress progress)
    {
        if (progress is null)
        {
            return;
        }

        // Progress<T> already marshals to the captured context, but be explicit: this method
        // may also be called from a raw IProgress implementation on a worker thread.
        if (_dispatcher.HasThreadAccess)
        {
            Apply(progress);
            return;
        }

        _dispatcher.TryEnqueue(() => Apply(progress));
    }

    private void Apply(DownloadProgress progress)
    {
        if (State == DownloadState.PostProcessing)
        {
            // Keep the phase label while post-processing; the fraction is meaningless then.
            return;
        }

        ProgressFraction = progress.Fraction;
        ProgressPrimary = BuildProgressPrimary(progress);
        ProgressSecondary = BuildProgressSecondary(progress);
    }

    private static string BuildProgressPrimary(DownloadProgress p)
    {
        var parts = new List<string>(3);

        if (p.Fraction is { } f)
        {
            parts.Add(Humanize.Percent(f));
        }

        var downloaded = Humanize.Bytes(p.DownloadedBytes);
        var total = Humanize.Bytes(p.TotalBytes);
        if (downloaded.Length > 0 && total.Length > 0)
        {
            parts.Add($"{downloaded} / {total}");
        }
        else if (downloaded.Length > 0)
        {
            parts.Add(downloaded);
        }

        if (p.TotalParts > 1)
        {
            parts.Add($"поток {p.CurrentPart} из {p.TotalParts}");
        }

        return string.Join(" · ", parts);
    }

    private static string BuildProgressSecondary(DownloadProgress p)
    {
        var parts = new List<string>(2);

        var speed = Humanize.Speed(p.SpeedBytesPerSecond);
        if (speed.Length > 0)
        {
            parts.Add(speed);
        }

        var eta = Humanize.Eta(p.EtaSeconds);
        if (eta.Length > 0)
        {
            parts.Add("осталось " + eta);
        }

        return string.Join(" · ", parts);
    }

    private void OnPhaseReported(DownloadPhase phase)
    {
        if (_dispatcher.HasThreadAccess)
        {
            ApplyPhase(phase);
            return;
        }

        _dispatcher.TryEnqueue(() => ApplyPhase(phase));
    }

    private void ApplyPhase(DownloadPhase phase)
    {
        switch (phase)
        {
            case DownloadPhase.Merging:
                State = DownloadState.PostProcessing;
                PhaseLabel = "Объединение видео и аудио";
                ProgressFraction = null;
                ProgressPrimary = "Объединение";
                ProgressSecondary = "FFmpeg";
                break;

            case DownloadPhase.ExtractingAudio:
                State = DownloadState.PostProcessing;
                PhaseLabel = "Обработка аудио";
                ProgressFraction = null;
                ProgressPrimary = "Создание MP3";
                ProgressSecondary = "FFmpeg";
                break;

            case DownloadPhase.Transferring when State == DownloadState.PostProcessing:
                State = DownloadState.Downloading;
                PhaseLabel = string.Empty;
                break;

            case DownloadPhase.Finishing:
                PhaseLabel = "Завершение";
                break;
        }
    }

    // ---- Result actions ---------------------------------------------------------

    private void OpenResultFolder()
    {
        if (ResultFolder.Length == 0)
        {
            return;
        }

        _shell.RevealInExplorer(ResultPath.Length > 0 ? ResultPath : ResultFolder);
    }

    private void RevealResultFile()
    {
        if (ResultPath.Length == 0)
        {
            return;
        }

        _shell.RevealInExplorer(ResultPath);
    }

    private void StartOver()
    {
        CleanupJobDirectory();
        _lastProbe = null;
        Formats.Clear();
        SelectedFormat = null;
        Url = string.Empty;
        ErrorText = string.Empty;
        StatusTitle = "Вставьте ссылку, чтобы увидеть доступные форматы";
        StatusDetail = string.Empty;
        ProgressFraction = null;
        ProgressPrimary = string.Empty;
        ProgressSecondary = string.Empty;
        PhaseLabel = string.Empty;
        ResultPath = string.Empty;
        ResultFolder = string.Empty;
        MediaTitle = string.Empty;
        MediaMeta = string.Empty;

        TryOfferClipboardSuggestion();
        State = ShowClipboardSuggestion ? DownloadState.ClipboardSuggestion : DownloadState.Empty;
    }

    // ---- Helpers ----------------------------------------------------------------

    private YtDlpPaths? BuildPaths()
    {
        if (!_tools.TryGetValue(ToolKind.YtDlp, out var ytdlp) || !ytdlp.Found)
        {
            return null;
        }

        return new YtDlpPaths(
            ytdlp.Path,
            _tools.TryGetValue(ToolKind.Ffmpeg, out var ffmpeg) && ffmpeg.Found ? ffmpeg.Path : null,
            _tools.TryGetValue(ToolKind.Ffprobe, out var ffprobe) && ffprobe.Found ? ffprobe.Path : null,
            _tools.TryGetValue(ToolKind.Deno, out var deno) && deno.Found ? deno.Path : null);
    }

    /// <summary>Kind of the most recent failure, so the UI can offer the right action.</summary>
    public DownloadErrorKind LastErrorKind { get; private set; } = DownloadErrorKind.None;

    private void Fail(DownloadErrorKind kind, string message, string diagnostic)
    {
        LastErrorKind = kind;
        State = DownloadState.Failed;
        StatusTitle = StateTitleFor(kind);
        StatusDetail = string.Empty;
        ErrorText = message;
        ProgressFraction = null;
        ProgressPrimary = string.Empty;
        ProgressSecondary = string.Empty;
        PhaseLabel = string.Empty;

        if (diagnostic.Length > 0)
        {
            _log.Warn($"Failure [{kind}]: {diagnostic}");
        }
    }

    private static string StateTitleFor(DownloadErrorKind kind) => kind switch
    {
        DownloadErrorKind.InvalidUrl => "Некорректная ссылка",
        DownloadErrorKind.UnsupportedUrl => "Адрес не поддерживается",
        DownloadErrorKind.NetworkUnavailable => "Нет подключения",
        DownloadErrorKind.ConnectionFailed => "Ошибка соединения",
        DownloadErrorKind.AccessRestricted => "Доступ ограничен",
        DownloadErrorKind.Unavailable => "Материал недоступен",
        DownloadErrorKind.NoFormats => "Нет форматов",
        DownloadErrorKind.FfmpegMissing => "Нужен FFmpeg",
        DownloadErrorKind.JavaScriptRuntimeMissing => "Нужен JavaScript runtime",
        DownloadErrorKind.MergeFailed => "Ошибка объединения",
        DownloadErrorKind.AudioExtractionFailed => "Ошибка создания MP3",
        DownloadErrorKind.DiskFull => "Недостаточно места",
        DownloadErrorKind.AccessDenied => "Нет доступа к папке",
        DownloadErrorKind.SaveFailed => "Ошибка сохранения",
        DownloadErrorKind.VerificationFailed => "Файл не создан",
        DownloadErrorKind.ToolMissing => "Не найден инструмент",
        DownloadErrorKind.UserCancelled => "Отменено",
        _ => "Не удалось выполнить",
    };

    private void SetTransientStatus(string message)
    {
        if (message.Length == 0)
        {
            return;
        }

        StatusDetail = message;
    }

    private void CleanupJobDirectory()
    {
        if (_jobTempDirectory is null)
        {
            return;
        }

        try
        {
            _files.CleanupJob(_jobTempDirectory);
        }
        catch (Exception ex)
        {
            _log.Warn("Temp cleanup failed: " + ex.Message);
        }
        finally
        {
            _jobTempDirectory = null;
        }
    }

    private void RaiseCommandStates()
    {
        ResolveUrlCommand?.RaiseCanExecuteChanged();
        PasteCommand?.RaiseCanExecuteChanged();
        UseSuggestionCommand?.RaiseCanExecuteChanged();
        DismissSuggestionCommand?.RaiseCanExecuteChanged();
        DownloadCommand?.RaiseCanExecuteChanged();
        CancelCommand?.RaiseCanExecuteChanged();
        OpenFolderCommand?.RaiseCanExecuteChanged();
        RevealFileCommand?.RaiseCanExecuteChanged();
        StartOverCommand?.RaiseCanExecuteChanged();
        DownloadYtDlpCommand?.RaiseCanExecuteChanged();
    }

    /// <summary>Asks the window to come to the front (hotkey / tray / second instance).</summary>
    public void RequestBringToFront() => BringToFrontRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Asks the app to exit (tray menu).</summary>
    public void RequestExit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Accepts a URL passed by a second launch and starts resolving it.
    /// </summary>
    public async Task AcceptExternalUrlAsync(string url)
    {
        if (!UrlValidator.IsValidHttpUrl(url))
        {
            return;
        }

        Url = url;
        ShowClipboardSuggestion = false;

        // Never interrupt an in-flight operation.
        if (IsBusy)
        {
            return;
        }

        await ResolveAsync().ConfigureAwait(true);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            _operationCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _operationCts?.Dispose();
        CleanupJobDirectory();
    }
}
