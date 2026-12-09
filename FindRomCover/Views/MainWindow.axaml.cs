using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using FindRomCover.Managers;
using FindRomCover.Models;
using FindRomCover.Services;
using FindRomCover.Services.Ai;

namespace FindRomCover.Views;

/// <summary>
///     Main application window. This part contains the window lifetime, command bindings and
///     cover-management handlers; local search lives in <c>MainWindow.LocalSearch.cs</c> and
///     web/API search in <c>MainWindow.WebSearch.cs</c>.
/// </summary>
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
    Justification = "Properties and commands are bound from XAML through reflection.")]
[SuppressMessage("ReSharper", "UnusedMember.Global",
    Justification = "Properties are bound from XAML through reflection.")]
public sealed partial class MainWindow : Window, INotifyPropertyChanged, IDisposable
{
    private static readonly HashSet<string> NonRomExtensions =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".dummy", ".bat", ".url", ".lnk", ".exe", ".cmd", ".txt", ".nfo", ".xml", ".json", ".ini", ".cfg", ".log",
        ".dat"
    ];

    private readonly SemaphoreSlim _findSimilarSemaphore = new(1, 1);
    private AiAssistService? _aiAssistService;
    private AiQueryHistory? _aiQueryHistory;
    private CancellationTokenSource? _aiAssistCts;
    private bool _aiBatchRunning;
    private bool _disposed;
    private CancellationTokenSource? _findSimilarCts;
    private Task? _findSimilarTask;
    private ImageFolderWatcher? _imageFolderWatcher;
    private bool _isExiting;
    private DebugWindow? _observedLogWindow;
    private bool _windowSettingsPersisted;
    private WindowState _lastNonMinimizedState = WindowState.Normal;
    private IDisposable? _folderTextDebounce;
    private int _folderTextVersion;
    private readonly List<string> _pendingWatcherMessages = [];
    private bool _watcherMessageScheduled;
    private CancellationTokenSource? _loadMissingCts;
    private Task? _loadMissingTask;
    private readonly Task? _mameLoadTask;
    private Dictionary<string, string>? _mameLookup;
    private string _selectedRomFileName = string.Empty;
    private int _selectionGeneration;
    private TrayIconManager? _systemTrayIcon;
    private string? _watchedFolderPath;
    private bool _webView2NotificationShown;
    private bool _webView2Unavailable;

    /// <summary>
    ///     Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    /// <param name="settingsManager">The settings manager backing the window.</param>
    /// <param name="startupImageFolder">Optional image folder passed on the command line.</param>
    /// <param name="startupRomFolder">Optional ROM folder passed on the command line.</param>
    public MainWindow(SettingsManager settingsManager, string? startupImageFolder = null,
        string? startupRomFolder = null)
    {
        Settings = settingsManager;
        InitializeComponent();

        // Keep the "Log Window" checkmark in sync when the log window is closed with X
        // (it hides instead of closing, so the menu item would stay checked).
        ObserveLogWindow(App.LogWindow);

        CheckForMissingImagesCommand = new DelegateCommand(
            _ => ExecuteCheckForMissingImagesCommand(),
            _ => BtnCheckForMissingImages?.IsEnabled ?? false);
        ExitCommand = new DelegateCommand(_ => Close());

        // DataContext must be assigned after the commands exist: the F5/Escape key
        // bindings in MainWindow.axaml resolve CheckForMissingImagesCommand/ExitCommand
        // once, when the DataContext is attached.
        DataContext = this;

        if (!string.IsNullOrEmpty(startupImageFolder)) TxtImageFolder.Text = startupImageFolder;

        if (!string.IsNullOrEmpty(startupRomFolder)) TxtRomFolder.Text = startupRomFolder;

        UpdateThumbnailSizeMenuChecks();
        UpdateSimilarityAlgorithmChecks();
        UpdateSimilarityThresholdChecks();
        UpdateIgnoreBracketedTextCheck();
        UpdateAccentColorChecks();
        UpdateBaseThemeMenuChecks();
        UpdateMameDescriptionCheck();

        Settings.PropertyChanged += AppSettingsManagerPropertyChangedAsync;
        SimilarImages.CollectionChanged += (_, _) =>
        {
            UpdateAiPickAvailability();
            UpdateStatusImageCount();
            NotifyOverlayProperties();
        };
        PanelImages.CollectionChanged += (_, _) =>
        {
            UpdateAiPickAvailability();
            UpdateStatusImageCount();
            NotifyOverlayProperties();
        };
        MissingImages.CollectionChanged += (_, _) => NotifyOverlayProperties();
        Closing += OnWindowClosing;
        Loaded += MainWindow_LoadedAsync;
        Closed += OnWindowClosed;
        PropertyChanged += OnWindowPropertyChanged;
        GoogleWebView.NavigationCompleted += (_, _) =>
        {
            SetGoogleWebSearching(false);
            if (SearchTabControl.SelectedIndex == 1)
                StatusMessage.Text = "Google web search loaded.";
        };
        BingWebView.NavigationCompleted += (_, _) =>
        {
            SetBingWebSearching(false);
            if (SearchTabControl.SelectedIndex == 2)
                StatusMessage.Text = "Bing web search loaded.";
        };

        ConfigureWebViewEnvironment(GoogleWebView, "Google");
        ConfigureWebViewEnvironment(BingWebView, "Bing");

        InitializeNotifyIcon();

        _mameLoadTask = LoadMameDataAsync();
        UpdateUiStateForFolderPaths();
        UpdateAiPickAvailability();
    }

    /// <summary>
    ///     Gets or sets the images found by the local similarity search for the selected ROM.
    /// </summary>
    public ObservableCollection<ImageData> SimilarImages { get; } = [];

    /// <summary>
    ///     Gets or sets the images returned by the API search for the selected ROM.
    /// </summary>
    public ObservableCollection<ImageData> PanelImages { get; } = [];

    /// <summary>
    ///     Gets or sets the ROM files that currently have no cover image.
    /// </summary>
    public ObservableCollection<MissingImageItem> MissingImages { get; } = [];

    /// <summary>
    ///     Gets or sets a value indicating whether a missing-covers scan is running.
    /// </summary>
    public bool IsCheckingMissing
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether a local similarity search is running.
    /// </summary>
    public bool IsFindingSimilar
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
            NotifyOverlayProperties();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether a local similarity search has completed.
    /// </summary>
    public bool HasSearchedSimilar
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
            NotifyOverlayProperties();
        }
    }

    private bool _isApiSearching;
    private bool _isBingWebSearching;
    private bool _isGoogleWebSearching;

    /// <summary>
    ///     Gets a value indicating whether a web or API search is running.
    /// </summary>
    public bool IsSearching => _isApiSearching || IsWebSearching;

    /// <summary>Gets a value indicating whether the Google API search is running.</summary>
    public bool IsApiSearching => _isApiSearching;

    /// <summary>Gets a value indicating whether an embedded web search is loading.</summary>
    public bool IsWebSearching => _isGoogleWebSearching || _isBingWebSearching;

    private void SetApiSearching(bool value)
    {
        if (_isApiSearching == value) return;

        _isApiSearching = value;
        OnPropertyChanged(nameof(IsApiSearching));
        OnPropertyChanged(nameof(IsSearching));
        NotifyOverlayProperties();
    }

    private void SetGoogleWebSearching(bool value)
    {
        if (_isGoogleWebSearching == value) return;

        _isGoogleWebSearching = value;
        OnPropertyChanged(nameof(IsWebSearching));
        OnPropertyChanged(nameof(IsSearching));
        NotifyOverlayProperties();
    }

    private void SetBingWebSearching(bool value)
    {
        if (_isBingWebSearching == value) return;

        _isBingWebSearching = value;
        OnPropertyChanged(nameof(IsWebSearching));
        OnPropertyChanged(nameof(IsSearching));
        NotifyOverlayProperties();
    }

    private void SetWebSearching(bool value)
    {
        SetGoogleWebSearching(value);
        SetBingWebSearching(value);
    }

    /// <summary>
    ///     Gets or sets a value indicating whether an API search has completed.
    /// </summary>
    public bool HasSearchedApi
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
            NotifyOverlayProperties();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the AI can pick from the local candidates.
    /// </summary>
    public bool IsAiPickAvailable
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the AI can pick from the API results.
    /// </summary>
    public bool IsAiPickApiAvailable
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether an AI request is currently in progress.
    /// </summary>
    public bool IsAiBusy
    {
        get;
        set
        {
            if (field == value) return;

            field = value;
            OnPropertyChanged();
            UpdateAiPickAvailability();
        }
    }

    // --- Computed properties replacing the WPF DataTriggers ---

    /// <summary>
    ///     Gets a value indicating whether the empty-state overlay for the local results is visible.
    /// </summary>
    public bool EmptyLocalOverlayVisible => !IsFindingSimilar && SimilarImages.Count == 0;

    /// <summary>
    ///     Gets a value indicating whether the "select a missing cover" hint is visible.
    /// </summary>
    public bool ShowSelectHint => !HasSearchedSimilar;

    /// <summary>
    ///     Gets a value indicating whether the "no results" message is visible.
    /// </summary>
    public bool ShowNoResults => HasSearchedSimilar;

    /// <summary>
    ///     Gets a value indicating whether the API empty-state message is visible.
    /// </summary>
    public bool ApiEmptyMessageVisible => !IsApiSearching && PanelImages.Count == 0;

    /// <summary>
    ///     Gets the message shown in the API results panel while it has no content.
    /// </summary>
    public string ApiEmptyMessage => HasSearchedApi
        ? "No results found. Try adjusting your search query or API settings."
        : "Select a missing cover from the list to see suggestions.";

    /// <summary>
    ///     Gets the settings manager backing the window.
    /// </summary>
    public SettingsManager Settings { get; }

    /// <summary>
    ///     Gets the command that starts a missing-covers scan.
    /// </summary>
    public ICommand CheckForMissingImagesCommand { get; }

    /// <summary>
    ///     Gets the command that closes the application.
    /// </summary>
    public ICommand ExitCommand { get; }

    /// <summary>
    ///     Releases the window's cancellation sources, watcher, tray icon and commands.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        Settings.PropertyChanged -= AppSettingsManagerPropertyChangedAsync;

        if (_observedLogWindow != null)
        {
            _observedLogWindow.Hidden -= OnLogWindowHidden;
            _observedLogWindow = null;
        }

        _folderTextDebounce?.Dispose();
        _folderTextDebounce = null;
        _pendingWatcherMessages.Clear();

        // NOTE: never block the UI thread on the search/scan tasks here — they post
        // continuations back to this dispatcher. Cancellation is requested here and
        // SettleBackgroundTasksAsync (invoked from OnWindowClosed) awaits them off-thread.
        CancelAndDispose(ref _findSimilarCts);
        CancelAndDispose(ref _loadMissingCts);
        CancelAndDispose(ref _aiAssistCts);
        CancelAndDispose(ref _webSearchCts);
        // Stop the watcher before the AI service: an in-flight verification must not
        // run against a disposed client (it would "fail open" and accept the image).
        _imageFolderWatcher?.Dispose();
        _aiAssistService?.Dispose();
        _aiAssistService = null;

        // The semaphore is intentionally not disposed: cancelled background tasks may
        // still release it while settling, and SemaphoreSlim does not own OS handles
        // unless AvailableWaitHandle is used.
        _systemTrayIcon?.Dispose();

        if (CheckForMissingImagesCommand is IDisposable disposableCheckCommand)
            disposableCheckCommand.Dispose();
        if (ExitCommand is IDisposable disposableExitCommand)
            disposableExitCommand.Dispose();
    }

    private event PropertyChangedEventHandler? PropertyChangedCore;

    event PropertyChangedEventHandler? INotifyPropertyChanged.PropertyChanged
    {
        add => PropertyChangedCore += value;
        remove => PropertyChangedCore -= value;
    }

    private void NotifyOverlayProperties()
    {
        OnPropertyChanged(nameof(EmptyLocalOverlayVisible));
        OnPropertyChanged(nameof(ShowSelectHint));
        OnPropertyChanged(nameof(ShowNoResults));
        OnPropertyChanged(nameof(ApiEmptyMessageVisible));
        OnPropertyChanged(nameof(ApiEmptyMessage));
    }

    private void InitializeNotifyIcon()
    {
        try
        {
            _systemTrayIcon = new TrayIconManager();
            _systemTrayIcon.Initialize();
            _systemTrayIcon.RestoreRequested += RestoreFromTray;
            _systemTrayIcon.ExitRequested += ExitApplication;

            if (!_systemTrayIcon.IsAvailable)
                LogService.WarningTransient("The system tray icon could not be created; minimizing keeps the window in the taskbar.");
        }
        catch (Exception ex)
        {
            _systemTrayIcon?.Dispose();
            _systemTrayIcon = null;
            LogService.Error(ex, "Error in InitializeNotifyIcon");
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        try
        {
            if (e.Property != WindowStateProperty) return;

            if (e.OldValue is WindowState oldState && oldState != WindowState.Minimized)
                _lastNonMinimizedState = oldState;

            if (WindowState == WindowState.Minimized) MinimizeToTray();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in OnWindowStateChanged");
        }
    }

    private void MinimizeToTray()
    {
        try
        {
            // Never hide the window when there is no working tray icon: the user would
            // have no way to bring the application back. Keep it minimized in the taskbar.
            if (_systemTrayIcon is not { IsAvailable: true }) return;

            _systemTrayIcon.SetVisible(true);
            Hide();
            _systemTrayIcon.ShowBalloonTip("FindRomCover", "Application minimized to tray.");
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in MinimizeToTray");
        }
    }

    private void RestoreFromTray()
    {
        try
        {
            Show();
            WindowState = _lastNonMinimizedState;
            Activate();
            _systemTrayIcon?.SetVisible(false);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in RestoreFromTray");
        }
    }

    private void ExitApplication()
    {
        try
        {
            _isExiting = true;
            _systemTrayIcon?.Dispose();
            _systemTrayIcon = null;
            App.ShutdownApplication();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ExitApplication");
        }
    }

    private async void MainWindow_LoadedAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            LstMissingImages.KeyDown += LstMissingImages_KeyDown;

            await InitializeWebViewsAsync();

            if (_mameLoadTask != null) await _mameLoadTask;

            if (!string.IsNullOrEmpty(TxtRomFolder.Text) && !string.IsNullOrEmpty(TxtImageFolder.Text))
                await RefreshMissingImagesListAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in MainWindow_LoadedAsync");
        }
    }

    /// <summary>
    ///     NativeWebView creates its platform adapter (WebView2 / WebKit / WebKitGTK)
    ///     when it is attached to the visual tree; there is no environment to pre-create.
    /// </summary>
    private static Task InitializeWebViewsAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    ///     Gives the WebView2 adapter a writable per-user data folder with its own profile
    ///     name. The default folder lives next to the executable, which fails with E_ABORT
    ///     in managed or read-only installations (for example launcher-managed tool folders)
    ///     and aborts the adapter initialization (issues #68285, #68286).
    /// </summary>
    /// <param name="webView">The web view whose WebView2 environment is configured.</param>
    /// <param name="profileName">Folder name of the per-view profile below the app data folder.</param>
    private static void ConfigureWebViewEnvironment(NativeWebView webView, string profileName)
    {
        webView.EnvironmentRequested += (_, args) =>
        {
            try
            {
                if (args is not WindowsWebView2EnvironmentRequestedEventArgs webView2Args) return;

                var userDataFolder = Path.Combine(AppDataPaths.BaseDirectory, "WebView2", profileName);
                Directory.CreateDirectory(userDataFolder);
                webView2Args.UserDataFolder = userDataFolder;
            }
            catch (Exception ex)
            {
                LogService.WarningTransient(ex,
                    $"Could not configure the WebView2 user data folder for the {profileName} web view.");
            }
        };
    }

    private bool IsWebViewReady()
    {
        return !_webView2Unavailable;
    }

    /// <summary>
    ///     Disables the embedded web views after the WebView2 runtime or its loader could not be
    ///     initialized, and shows the runtime guidance once. Called by the global exception
    ///     handlers when Avalonia reports that the WebView2 runtime is unavailable (issues
    ///     #68439 and #68440).
    /// </summary>
    internal void NotifyWebViewRuntimeUnavailable()
    {
        if (_disposed) return;

        _webView2Unavailable = true;
        _ = NotifyWebViewUnavailableAsync("Google and Bing");
    }

    private void NavigateWebView(NativeWebView webView, string viewName, string url)
    {
        try
        {
            webView.Navigate(new Uri(url));
        }
        catch (Exception ex)
        {
            LogService.WarningTransient(ex, $"{viewName} web view navigation failed; opening the system browser instead.");
            if (!UrlService.TryOpenUrl(url))
                LogService.WarningTransient($"Could not open '{url}' in the system browser.");
            _webView2Unavailable = true;
            _ = NotifyWebViewUnavailableAsync(viewName);
        }
    }

    private async Task NotifyWebViewUnavailableAsync(string viewName)
    {
        if (_webView2NotificationShown || _disposed)
            return;

        _webView2NotificationShown = true;

        try
        {
            var (runtimeName, downloadUrl) = GetWebViewRuntimeInfo();

            var result = await Dialogs.ShowQuestionAsync(this,
                $"The embedded {runtimeName} is not available, so {viewName} web search cannot be displayed.\n\n" +
                "Would you like to open the download page?",
                "Web View Runtime Required");

            if (result == MessageResult.Yes && !UrlService.TryOpenUrl(downloadUrl))
                await Dialogs.ShowMessageAsync(this,
                    "Could not open the download page automatically.\n\nPlease copy this address into your browser:\n" +
                    downloadUrl,
                    "Open Browser Failed", MessageIcon.Warning);
        }
        catch (Exception ex)
        {
            LogService.WarningTransient(ex, "Could not show the WebView runtime guidance.");
        }
    }

    private static (string RuntimeName, string DownloadUrl) GetWebViewRuntimeInfo()
    {
        return OperatingSystem.IsWindows()
            ? ("WebView2 Runtime", "https://developer.microsoft.com/en-us/microsoft-edge/webview2/")
            : OperatingSystem.IsMacOS()
                ? ("WebKit", "https://support.apple.com/guide/safari")
                : ("WebKitGTK", "https://webkitgtk.org/releases/");
    }

    private async Task LoadMameDataAsync()
    {
        try
        {
            var machines = await Task.Run(MameManager.LoadFromDat);
            _mameLookup = machines
                .Where(static m => !string.IsNullOrWhiteSpace(m.MachineName))
                .GroupBy(static m => m.MachineName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(static g => g.Key, static g => g.First().Description,
                    StringComparer.OrdinalIgnoreCase);
            ToggleMameDescriptions.IsEnabled = true;
        }
        catch (Exception ex) when (ex is MameDatNotFoundException or MameDatCorruptError)
        {
            // A missing or corrupt bundled data file is an installation/packaging
            // problem, not an application bug; do not file an automatic report.
            _mameLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ToggleMameDescriptions.IsEnabled = false;
            ToggleMameDescriptions.IsChecked = false;
            LogService.WarningTransient(ex, "Failed to load MAME data");
        }
        catch (Exception ex)
        {
            _mameLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ToggleMameDescriptions.IsEnabled = false;
            ToggleMameDescriptions.IsChecked = false;
            LogService.Error(ex, "Failed to load MAME data");
        }
    }

    private async void AppSettingsManagerPropertyChangedAsync(object? sender, PropertyChangedEventArgs e)
    {
        try
        {
            switch (e.PropertyName)
            {
                case nameof(SettingsManager.BaseTheme):
                    UpdateBaseThemeMenuChecks();
                    break;
                case nameof(SettingsManager.AccentColor):
                    UpdateAccentColorChecks();
                    break;
                case nameof(SettingsManager.ImageWidth):
                case nameof(SettingsManager.ImageHeight):
                    UpdateThumbnailSizeMenuChecks();
                    UpdatePanelImageThumbnailSizes();
                    break;
                case nameof(SettingsManager.SelectedSimilarityAlgorithm):
                    UpdateSimilarityAlgorithmChecks();
                    await RefreshLocalSearchForSelectionAsync();
                    break;
                case nameof(SettingsManager.SimilarityThreshold):
                    UpdateSimilarityThresholdChecks();
                    await RefreshLocalSearchForSelectionAsync();
                    break;
                case nameof(SettingsManager.IgnoreBracketedText):
                    UpdateIgnoreBracketedTextCheck();
                    await RefreshLocalSearchForSelectionAsync();
                    break;
                case nameof(SettingsManager.UseMameDescriptions):
                    UpdateMameDescriptionCheck();
                    if (_mameLoadTask != null) await _mameLoadTask;
                    if (_mameLookup is { Count: > 0 } && FolderPathsAreValid())
                        await RefreshMissingImagesListAsync();
                    break;
                case nameof(SettingsManager.AiAssistEnabled):
                    UpdateAiPickAvailability();
                    break;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in AppSettings_PropertyChanged");
        }
    }

    /// <summary>
    ///     Raises the <c>PropertyChanged</c> event for the given property.
    /// </summary>
    /// <param name="propertyName">Name of the changed property; supplied automatically by the compiler.</param>
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChangedCore?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void ChangeBaseTheme_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not MenuItem menuItem) return;

            var theme = string.Equals(menuItem.Name, "LightTheme", StringComparison.OrdinalIgnoreCase)
                ? "Light"
                : "Dark";
            App.ChangeTheme(theme, Settings.AccentColor);
            UpdateBaseThemeMenuChecks();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ChangeBaseTheme_Click");
        }
    }

    private void ChangeAccentColor_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not MenuItem menuItem) return;

            var accent = menuItem.Name?.Replace("Accent", "") ?? "Blue";
            App.ChangeTheme(Settings.BaseTheme, accent);
            UpdateAccentColorChecks();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ChangeAccentColor_Click");
        }
    }

    private void UpdateAccentColorChecks()
    {
        try
        {
            var currentAccent = Settings.AccentColor;
            foreach (var item in MenuAccentColors.Items)
            {
                if (item is not MenuItem menuItem) continue;

                if (menuItem.Header is StackPanel sp)
                {
                    var tb = sp.Children.OfType<TextBlock>().FirstOrDefault();
                    if (tb != null)
                        menuItem.IsChecked = string.Equals(tb.Text, currentAccent, StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    menuItem.IsChecked = string.Equals(menuItem.Name?.Replace("Accent", ""), currentAccent,
                        StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateAccentColorChecks");
        }
    }

    private void UpdateBaseThemeMenuChecks()
    {
        try
        {
            LightTheme.IsChecked = string.Equals(Settings.BaseTheme, "Light", StringComparison.OrdinalIgnoreCase);
            DarkTheme.IsChecked = string.Equals(Settings.BaseTheme, "Dark", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateBaseThemeMenuChecks");
        }
    }

    private void UpdateMameDescriptionCheck()
    {
        try
        {
            ToggleMameDescriptions.IsChecked = Settings.UseMameDescriptions;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateMameDescriptionCheck");
        }
    }

    private void UpdateIgnoreBracketedTextCheck()
    {
        try
        {
            ToggleIgnoreBracketedText.IsChecked = Settings.IgnoreBracketedText;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateIgnoreBracketedTextCheck");
        }
    }

    private async Task RefreshLocalSearchForSelectionAsync()
    {
        // Toggling a matching option must re-run the similarity calculation for the
        // ROM that is already selected; SelectionChanged will not fire again for it.
        if (LstMissingImages.SelectedItem is not MissingImageItem selectedItem) return;

        _findSimilarTask = RunLocalSearchAsync(selectedItem.SearchName, selectedItem.RomName);
        await _findSimilarTask;
    }

    private void UpdateAiPickAvailability()
    {
        try
        {
            IsAiPickAvailable = Settings.AiAssistEnabled && SimilarImages.Count > 0 && !IsAiBusy;
            IsAiPickApiAvailable = Settings.AiAssistEnabled && PanelImages.Count > 0 && !IsAiBusy;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateAiPickAvailability");
        }
    }

    private void DonateButton_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (!UrlService.TryOpenUrl("https://www.purelogiccode.com/donate"))
                Dialogs.ShowMessage(this,
                    "Could not open the donation link automatically.\n\nPlease copy this address into your browser:\nhttps://www.purelogiccode.com/donate",
                    "Open Browser Failed", MessageIcon.Warning);
        }
        catch (Exception ex)
        {
            Dialogs.ShowMessage(this, $"Unable to open the donation link: {ex.Message}", "Error", MessageIcon.Error);
            LogService.Error(ex, "Error opening donation link");
        }
    }

    private async void ShowAboutWindow_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var aboutWindow = new AboutWindow();
            await aboutWindow.ShowDialog(this);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ShowAboutWindow_ClickAsync");
        }
    }

    private async void CheckForUpdates_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var updateInfo = await UpdateCheckService.CheckForUpdateAsync();

            if (updateInfo is { IsUpdateAvailable: true })
            {
                var choice = await Dialogs.ShowQuestionAsync(this,
                    "A new version of FindRomCover is available!\n\n" +
                    $"Current: {updateInfo.CurrentVersion}\n" +
                    $"Latest: {updateInfo.LatestVersion}\n\n" +
                    "Would you like to go to the download page?",
                    "Update Available", MessageIcon.Information);

                if (choice == MessageResult.Yes)
                    UrlService.TryOpenUrl(updateInfo.ReleaseUrl);
            }
            else if (updateInfo.Succeeded)
            {
                await Dialogs.ShowMessageAsync(this,
                    $"You are running the latest version (v{updateInfo.CurrentVersion}).",
                    "No Updates Available");
            }
            else
            {
                await Dialogs.ShowMessageAsync(this,
                    "The update check could not be completed. Check your internet connection and try again.",
                    "Update Check Failed", MessageIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            await Dialogs.ShowMessageAsync(this, $"Unable to check for updates: {ex.Message}", "Error",
                MessageIcon.Error);
            LogService.Error(ex, "Error checking for updates");
        }
    }

    private async void ApiSettings_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var window = new ApiSettingsWindow(Settings);
            await window.ShowDialog(this);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ApiSettings_ClickAsync");
        }
    }

    private async void AiSettings_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var window = new AiSettingsWindow(Settings);
            await window.ShowDialog(this);
            UpdateAiPickAvailability();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in AiSettings_ClickAsync");
        }
    }

    private void ToggleDebugWindow_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            // A closed window cannot be shown again; GetOrCreateLogWindow returns the
            // existing instance or creates a fresh one when the old one was closed.
            var logWindow = App.GetOrCreateLogWindow();
            if (logWindow == null) return;

            ObserveLogWindow(logWindow);

            var shouldShow = !logWindow.IsVisible;
            ToggleDebugWindow.IsChecked = shouldShow;
            if (shouldShow)
            {
                logWindow.Show();
                logWindow.RefreshLog();
            }
            else
            {
                logWindow.Hide();
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ToggleDebugWindow_Click");
        }
    }

    /// <summary>
    ///     Subscribes to the log window's <see cref="DebugWindow.Hidden"/> event exactly once
    ///     per window instance so the menu checkmark follows the window state.
    /// </summary>
    private void ObserveLogWindow(DebugWindow? logWindow)
    {
        if (logWindow == null || ReferenceEquals(_observedLogWindow, logWindow)) return;

        if (_observedLogWindow != null) _observedLogWindow.Hidden -= OnLogWindowHidden;

        _observedLogWindow = logWindow;
        logWindow.Hidden += OnLogWindowHidden;
    }

    private void OnLogWindowHidden()
    {
        ToggleDebugWindow.IsChecked = false;
    }

    private void ToggleMameDescriptions_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            Settings.UseMameDescriptions = ToggleMameDescriptions.IsChecked;
            Settings.SaveSettings();
            UpdateMameDescriptionCheck();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ToggleMameDescriptions_Click");
        }
    }

    private void ToggleIgnoreBracketedText_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            Settings.IgnoreBracketedText = ToggleIgnoreBracketedText.IsChecked;
            Settings.SaveSettings();
            UpdateIgnoreBracketedTextCheck();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ToggleIgnoreBracketedText_Click");
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        PersistWindowSettings();

        // An OS shutdown/logoff must not be vetoed by the tray-style close handling.
        // Cancel the work, then let Avalonia close the window and exit.
        if (e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown)
        {
            _isExiting = true;
            CancelBackgroundWorkForClose();
            return;
        }

        if (_isExiting)
        {
            // Allow close when explicitly exiting
            CancelBackgroundWorkForClose();
            return;
        }

        // X button or Alt+F4: cancel the raw close and run the explicit shutdown after
        // this Closing dispatch completes. Calling desktop.Shutdown() from inside the
        // handler re-enters Closing/Exit and saves/disposes everything twice.
        e.Cancel = true;
        Dispatcher.UIThread.Post(ExitApplication);
    }

    private void CancelBackgroundWorkForClose()
    {
        CancelForClose(_findSimilarCts, "find-similar");
        CancelForClose(_loadMissingCts, "missing-covers scan");
        CancelForClose(_aiAssistCts, "AI assist");
        CancelForClose(_webSearchCts, "API search");
    }

    private static void CancelForClose(CancellationTokenSource? source, string operation)
    {
        try
        {
            source?.Cancel();
        }
        catch (Exception ex)
        {
            LogService.Debug($"Cancelling {operation} during close failed: {ex.Message}");
        }
    }

    /// <summary>
    ///     Saves window-derived settings (last image folder) when the window closes, so a
    ///     manually typed folder is persisted like a browsed one.
    /// </summary>
    private void PersistWindowSettings()
    {
        // The forced shutdown re-raises Closing; never write the settings twice.
        if (_windowSettingsPersisted) return;
        _windowSettingsPersisted = true;

        try
        {
            var imageFolder = TxtImageFolder.Text?.Trim();
            if (!string.IsNullOrEmpty(imageFolder) && Directory.Exists(imageFolder))
                Settings.LastImageFolder = imageFolder;

            Settings.SaveSettings();
        }
        catch (Exception ex)
        {
            LogService.WarningTransient(ex, "Could not persist window settings on close.");
        }
    }

    private void Exit_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            ExitApplication();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in Exit_Click");
        }
    }

    private async void BtnBrowseRomFolder_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select the folder where your ROM or ISO files are stored.",
                AllowMultiple = false
            });

            var folderPath = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
            if (!string.IsNullOrEmpty(folderPath))
            {
                TxtRomFolder.Text = folderPath;
                UpdateUiStateForFolderPaths();
                if (FolderPathsAreValid()) await CheckForMissingImagesSafeAsync();
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in BtnBrowseRomFolder_ClickAsync");
        }
    }

    private async void BtnBrowseImageFolder_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Select the folder where your image files are stored.",
                AllowMultiple = false
            });

            var folderPath = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
            if (string.IsNullOrEmpty(folderPath)) return;

            TxtImageFolder.Text = folderPath;
            UpdateUiStateForFolderPaths();
            Settings.LastImageFolder = folderPath;
            Settings.SaveSettings();
            if (FolderPathsAreValid()) await CheckForMissingImagesSafeAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in BtnBrowseImageFolder_ClickAsync");
        }
    }

    private async void BtnCheckForMissingImages_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            await RefreshMissingImagesListAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in BtnCheckForMissingImages_Click");
        }
    }

    private void ExecuteCheckForMissingImagesCommand()
    {
        _ = CheckForMissingImagesSafeAsync();
    }

    private async void BtnAiPickApi_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            await RunAiPickApiAsync();
        }
        catch (Exception ex)
        {
            LogService.Warning(ex, "Error in BtnAiPickApi_ClickAsync");
        }
    }

    private async void SaveApiImage_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Control { DataContext: ImageData { ImagePath: not null } imageData }) return;

            await SaveApiImageAsync(_selectedRomFileName, imageData);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error saving API image");
        }
    }

    private async Task CheckForMissingImagesSafeAsync()
    {
        try
        {
            await RefreshMissingImagesListAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in CheckForMissingImagesCommand");
        }
    }

    private async void BtnAiBatchFill_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (!Settings.AiAssistEnabled)
            {
                await Dialogs.ShowMessageAsync(this,
                    "AI Assist is disabled.\n\nEnable it in Settings > AI Settings... to use this feature.",
                    "AI Batch Fill");
                return;
            }

            var imageFolderPath = GetValidatedImageFolderPath();
            if (string.IsNullOrEmpty(imageFolderPath)) return;

            // Wait for an in-progress scan first: checking the count before the await
            // reported "no missing covers" while the scan was still filling the list.
            if (_loadMissingTask is { } pendingScan) await pendingScan;

            if (MissingImages.Count == 0)
            {
                await Dialogs.ShowMessageAsync(this, "There are no missing covers to process.", "AI Batch Fill");
                return;
            }

            var resolvedCount = 0;
            var window = new AiBatchWindow(
                Settings,
                MissingImages.ToList(),
                imageFolderPath,
                _imageFolderWatcher != null ? _imageFolderWatcher.PreRegisterExpectedFile : null,
                TxtExtraQuery.Text?.Trim() ?? string.Empty,
                _imageFolderWatcher != null ? _imageFolderWatcher.UnregisterExpectedFile : null);

            void OnItemResolved(string romName)
            {
                resolvedCount++;
                RemoveMissingItemByName(romName);
            }

            window.ItemResolved += OnItemResolved;
            _aiBatchRunning = true;
            try
            {
                await window.ShowDialog(this);
            }
            finally
            {
                _aiBatchRunning = false;
                window.ItemResolved -= OnItemResolved;
            }

            if (resolvedCount > 0)
                StatusMessage.Text = $"AI batch fill resolved {resolvedCount} cover(s).";

            await RefreshMissingImagesListAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in BtnAiBatchFill_ClickAsync");
        }
    }

    private void RemoveMissingItemByName(string romName)
    {
        var index = MissingImages.ToList().FindIndex(m =>
            string.Equals(m.RomName, romName, StringComparison.OrdinalIgnoreCase));

        if (index < 0) return;

        var wasSelected = index == LstMissingImages.SelectedIndex;
        MissingImages.RemoveAt(index);

        if (MissingImages.Count > 0 && (wasSelected || LstMissingImages.SelectedItem == null))
        {
            var newIndex = Math.Min(index, MissingImages.Count - 1);
            LstMissingImages.SelectedIndex = newIndex;
            LstMissingImages.ScrollIntoView(MissingImages[newIndex]);
        }

        UpdateMissingCount();
    }

    private async Task RefreshMissingImagesListAsync()
    {
        CancelAndDispose(ref _loadMissingCts);

        var cts = new CancellationTokenSource();
        _loadMissingCts = cts;
        // The flag belongs to the refresh wrapper: a superseded run cannot clear it,
        // and a new run that returns early (invalid folders/extensions) never sets it.
        IsCheckingMissing = true;
        var task = LoadMissingImagesListAsync(cts.Token);
        _loadMissingTask = task;
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error refreshing missing images list.");
        }
        finally
        {
            if (_loadMissingCts == cts)
            {
                _loadMissingCts = null;
                IsCheckingMissing = false;
            }

            if (ReferenceEquals(_loadMissingTask, task)) _loadMissingTask = null;
            cts.Dispose();
        }
    }

    private async Task LoadMissingImagesListAsync(CancellationToken cancellationToken = default)
    {
        if (Settings.SupportedExtensions.Count == 0)
        {
            await Dialogs.ShowMessageAsync(this, "No supported file extensions loaded. Please check settings.",
                "Warning", MessageIcon.Warning);
            return;
        }

        // Validate without showing per-folder dialogs; the caller shows one combined message.
        var romFolderPath = GetValidatedRomFolderPath(showWarning: false);
        var imageFolderPath = GetValidatedImageFolderPath(showWarning: false);

        if (string.IsNullOrEmpty(romFolderPath) || string.IsNullOrEmpty(imageFolderPath))
        {
            var problems = new List<string>();
            var romText = TxtRomFolder.Text?.Trim();
            var imageText = TxtImageFolder.Text?.Trim();

            if (string.IsNullOrEmpty(romFolderPath) && !string.IsNullOrEmpty(romText))
                problems.Add($"The ROM folder path '{romText}' is invalid or does not exist.");
            if (string.IsNullOrEmpty(imageFolderPath) && !string.IsNullOrEmpty(imageText))
                problems.Add($"The image folder path '{imageText}' is invalid or does not exist.");
            if (problems.Count == 0)
                problems.Add("Please select both ROM and Image folders.");

            await Dialogs.ShowMessageAsync(this, string.Join("\n\n", problems), "Warning", MessageIcon.Warning);
            return;
        }

        try
        {
            var missingResult = await Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var romNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var supportedExtensionsSet = new HashSet<string>(
                    Settings.SupportedExtensions.Select(static ext => "." + ext), StringComparer.OrdinalIgnoreCase);

                var files = Directory.EnumerateFiles(romFolderPath, "*.*",
                    new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true });

                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (supportedExtensionsSet.Contains(Path.GetExtension(file)))
                    {
                        var fileName = Path.GetFileNameWithoutExtension(file);
                        if (!string.IsNullOrEmpty(fileName)) romNames.Add(fileName);
                    }
                }

                var missing = new List<(string RomName, string SearchName)>();
                var processedCount = 0;
                foreach (var romName in romNames)
                {
                    if (++processedCount % 100 == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }

                    if (CoverFileResolver.FindCover(imageFolderPath, romName) == null)
                    {
                        if (Settings.UseMameDescriptions && _mameLookup != null &&
                            _mameLookup.TryGetValue(romName, out var description) && !string.IsNullOrEmpty(description))
                            missing.Add((romName, description));
                        else
                            missing.Add((romName, romName));
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                return (missing.OrderBy(static x => x.RomName, StringComparer.OrdinalIgnoreCase).ToList(),
                    romNames);
            }, cancellationToken);

            var (missingFiles, allRomNames) = missingResult;
            var romCount = allRomNames.Count;

            cancellationToken.ThrowIfCancellationRequested();
            _imageFolderWatcher?.KnownRomNames = allRomNames;
            MissingImages.Clear();
            DisposeAndClearImages(SimilarImages);

            foreach (var item in missingFiles.Select(static mf => new MissingImageItem(mf.RomName, mf.SearchName)))
                MissingImages.Add(item);

            UpdateMissingCount();
            StatusMessage.Text = romCount == 0
                ? $"No ROM files found in \"{romFolderPath}\" matching the supported extensions."
                : $"Found {romCount} ROM file(s) matching the supported extensions; " +
                  $"{missingFiles.Count} missing cover(s).";
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await Dialogs.ShowMessageAsync(this, $"Error checking for missing images: {ex.Message}", "Error",
                MessageIcon.Error);
            LogService.Error(ex, "Error checking for missing images");
        }
    }

    private void RemoveSelectedItem(int? index = null)
    {
        var removeIndex = index ?? LstMissingImages.SelectedIndex;
        if (removeIndex < 0 || removeIndex >= MissingImages.Count) return;

        try
        {
            var wasSelected = removeIndex == LstMissingImages.SelectedIndex;
            MissingImages.RemoveAt(removeIndex);
            if (MissingImages.Count > 0 && (wasSelected || LstMissingImages.SelectedItem == null))
            {
                var newIndex = Math.Min(removeIndex, MissingImages.Count - 1);
                LstMissingImages.SelectedIndex = newIndex;
                LstMissingImages.ScrollIntoView(MissingImages[newIndex]);
            }
            else if (MissingImages.Count == 0)
            {
                LblLocalSearchQuery.Content = null;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in RemoveSelectedItem");
        }

        UpdateMissingCount();
    }

    private static void DisposeAndClearImages(ObservableCollection<ImageData> images)
    {
        // Remove the items before disposing: the ItemsControl must stop binding to the
        // bitmaps before they are destroyed, otherwise a render pass can hit a disposed
        // image.
        var snapshot = images.ToList();
        images.Clear();
        foreach (var image in snapshot) image.Dispose();
    }

    private void UpdateStatusImageCount()
    {
        var count = SearchTabControl?.SelectedIndex switch
        {
            0 => SimilarImages.Count,
            3 => PanelImages.Count,
            _ => 0
        };

        if (StatusImageCount != null)
            StatusImageCount.Text = count.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateMissingCount()
    {
        try
        {
            LabelMissingRoms.Content = AppConstants.Messages.MissingCoversPrefix + MissingImages.Count;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateMissingCount");
        }
    }

    private void BtnRemoveSelectedItem_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            RemoveSelectedItem();
            DisposeAndClearImages(SimilarImages);
            App.AudioService.PlayClickSound();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in BtnRemoveSelectedItem_Click");
        }
    }

    private void RemoveItemFromList_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            RemoveSelectedItem();
            App.AudioService.PlayClickSound();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in RemoveItemFromList_Click");
        }
    }

    private async void CopyFileName_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (LstMissingImages.SelectedItem is MissingImageItem item)
            {
                var clipboard = GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                    await clipboard.SetTextAsync(item.RomName);
            }
        }
        catch (Exception ex)
        {
            LogService.WarningTransient(ex, "Could not copy the ROM name to the clipboard.");
        }
    }

    private async void DeleteCorrespondingRom_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (LstMissingImages.SelectedItem is not MissingImageItem selectedItem) return;

            var romFolderPath = GetValidatedRomFolderPath();
            if (string.IsNullOrEmpty(romFolderPath)) return;

            var romFilePath = await Task.Run(() =>
                FindCorrespondingRomFile(selectedItem.RomName, romFolderPath, Settings.SupportedExtensions));
            if (romFilePath == null)
            {
                await Dialogs.ShowMessageAsync(this,
                    $"Could not find a ROM or ISO file for '{selectedItem.RomName}' in the ROM folder.",
                    "File Not Found", MessageIcon.Warning);
                return;
            }

            var result = await Dialogs.ShowQuestionAsync(this,
                $"Are you sure you want to permanently delete this file?\n\n{romFilePath}\n\nThis action cannot be undone.",
                "Confirm Delete", MessageIcon.Warning, MessageResult.No);

            if (result != MessageResult.Yes) return;

            try
            {
                File.Delete(romFilePath);
                LogService.Information($"Deleted ROM file: {romFilePath}");
                RemoveMissingItemByName(selectedItem.RomName);
            }
            catch (Exception ex)
            {
                await Dialogs.ShowMessageAsync(this, $"Failed to delete file: {ex.Message}", "Delete Error",
                    MessageIcon.Error);
                LogService.Error(ex, $"Error deleting ROM file: {romFilePath}");
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error deleting ROM file");
        }
    }

    private static string? FindCorrespondingRomFile(string fileNameWithoutExtension, string romFolderPath,
        List<string> supportedExtensions)
    {
        var extensionsWithDot = supportedExtensions
            .Select(static ext => ext.StartsWith('.') ? ext : "." + ext)
            .Where(static ext => !NonRomExtensions.Contains(ext))
            .ToArray();

        foreach (var ext in extensionsWithDot)
        {
            var romPath = Path.Combine(romFolderPath, fileNameWithoutExtension + ext);
            if (File.Exists(romPath)) return romPath;
        }

        // Try case-insensitive search
        if (!Directory.Exists(romFolderPath)) return null;

        var extensionsSet = new HashSet<string>(extensionsWithDot, StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(romFolderPath, "*.*",
                     new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true }))
            if (extensionsSet.Contains(Path.GetExtension(file)) &&
                string.Equals(Path.GetFileNameWithoutExtension(file), fileNameWithoutExtension,
                    StringComparison.OrdinalIgnoreCase))
                return file;

        return null;
    }

    private async void EditExtensions_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SettingsWindow(Settings);
            var saved = await dialog.ShowDialog<bool>(this);
            if (saved && FolderPathsAreValid()) await CheckForMissingImagesSafeAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in EditExtensions_ClickAsync");
        }
    }

    private void SetSimilarityAlgorithm_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not MenuItem menuItem) return;

            Settings.SelectedSimilarityAlgorithm = menuItem.Header?.ToString() ?? "Jaro-Winkler Distance";
            Settings.SaveSettings();
            UpdateSimilarityAlgorithmChecks();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in SetSimilarityAlgorithm_Click");
        }
    }

    private void UpdateSimilarityAlgorithmChecks()
    {
        try
        {
            foreach (var item in MenuSimilarityAlgorithms.Items)
                if (item is MenuItem menuItem)
                    menuItem.IsChecked = string.Equals(menuItem.Header?.ToString(),
                        Settings.SelectedSimilarityAlgorithm, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateSimilarityAlgorithmChecks");
        }
    }

    private void SetSimilarityThreshold_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not MenuItem clickedItem) return;

            var headerText = clickedItem.Header?.ToString()?.Replace("%", "") ?? "70";
            if (double.TryParse(headerText, CultureInfo.InvariantCulture, out var rate))
            {
                Settings.SimilarityThreshold = rate;
                Settings.SaveSettings();
                UpdateSimilarityThresholdChecks();
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in SetSimilarityThreshold_Click");
        }
    }

    private void UpdateSimilarityThresholdChecks()
    {
        try
        {
            var currentThreshold = Settings.SimilarityThreshold;
            foreach (var item in MySimilarityMenu.Items)
            {
                if (item is not MenuItem menuItem) continue;

                var thresholdString = menuItem.Header?.ToString()?.Replace("%", "") ?? "70";
                if (double.TryParse(thresholdString, NumberStyles.Any, CultureInfo.InvariantCulture,
                        out var menuItemThreshold))
                    menuItem.IsChecked = Math.Abs(menuItemThreshold - currentThreshold) < 0.001;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateSimilarityThresholdChecks");
        }
    }

    private void SetThumbnailSize_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not MenuItem menuItem) return;
            if (menuItem.Tag is not int size &&
                !int.TryParse(menuItem.Tag?.ToString(), CultureInfo.InvariantCulture, out size))
                return;

            Settings.ImageWidth = size;
            Settings.ImageHeight = size;
            Settings.SaveSettings();
            UpdateThumbnailSizeMenuChecks();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in SetThumbnailSize_Click");
        }
    }

    private void UpdateThumbnailSizeMenuChecks()
    {
        try
        {
            var currentWidth = Settings.ImageWidth;
            foreach (var item in ImageSizeMenu.Items)
            {
                if (item is not MenuItem menuItem) continue;

                if (menuItem.Tag is int size ||
                    int.TryParse(menuItem.Tag?.ToString(), CultureInfo.InvariantCulture, out size))
                    menuItem.IsChecked = size == currentWidth;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateThumbnailSizeMenuChecks");
        }
    }

    /// <summary>
    ///     Resizes the API search result images currently displayed in the Google API tab to the
    ///     configured thumbnail size. Local result images follow <c>Settings.ImageWidth</c>/
    ///     <c>Settings.ImageHeight</c> through their template binding and need no update here.
    /// </summary>
    private void UpdatePanelImageThumbnailSizes()
    {
        try
        {
            var size = Settings.ThumbnailSize;
            foreach (var image in PanelImages)
            {
                image.ThumbnailWidth = size;
                image.ThumbnailHeight = size;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdatePanelImageThumbnailSizes");
        }
    }

    private async void LstMissingImages_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        try
        {
            if (_aiBatchRunning) return;

            // Invalidate queued AI picks and cancel every running search before the
            // first await. Otherwise a queued pick can start while this handler is
            // suspended and combine the previous ROM's images with the new selection.
            var generation = ++_selectionGeneration;
            var selectedItem = LstMissingImages.SelectedItem as MissingImageItem;

            CancelAndDispose(ref _findSimilarCts);
            CancelAndDispose(ref _webSearchCts);
            CancelAndDispose(ref _aiAssistCts);
            SetApiSearching(false);
            SetWebSearching(false);

            if (selectedItem == null)
            {
                // No ROM selected anymore — the watcher must not rename a future dropped
                // file onto the previously selected (possibly already filled) ROM.
                _imageFolderWatcher?.PendingRenameTarget = null;

                DisposeAndClearImages(SimilarImages);
                DisposeAndClearImages(PanelImages);
                LblLocalSearchQuery.Content = null;
                LblApiSearchQuery.Content = null;
                IsFindingSimilar = false;
                HasSearchedSimilar = false;
                HasSearchedApi = false;
                UpdateStatusImageCount();
                return;
            }

            var selectedItemRomName = selectedItem.RomName;
            var selectedItemSearchName = selectedItem.SearchName;
            _selectedRomFileName = selectedItemRomName;
            _imageFolderWatcher?.PendingRenameTarget = selectedItemRomName;

            // The API results belong to the previous ROM. Drop them before the new
            // search starts so a stale thumbnail can never be saved under this ROM.
            DisposeAndClearImages(PanelImages);
            LblApiSearchQuery.Content = null;
            HasSearchedApi = false;
            UpdateStatusImageCount();

            try
            {
                var clipboard = GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                    await clipboard.SetTextAsync(selectedItemRomName);
            }
            catch (Exception ex)
            {
                // Clipboard may be locked by another process
                LogService.Debug($"Could not copy ROM name to clipboard: {ex.Message}");
            }

            // A newer selection may have superseded this handler while the clipboard
            // write was in progress.
            if (_disposed || generation != _selectionGeneration) return;

            // Always do local search
            _findSimilarTask = RunLocalSearchAsync(selectedItemSearchName, selectedItemRomName);
            _ = _findSimilarTask;

            TriggerActiveTabSearch(selectedItemSearchName);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in LstMissingImages_SelectionChanged");
        }
    }

    private void ImageCell_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var romName = _selectedRomFileName;

            if (sender is Control { DataContext: ImageData { ImagePath: not null } imageData })
                _ = UseImageAsync(romName, imageData.ImagePath);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in ImageCell_Click");
        }
    }

    private void Image_ContextMenuOpening(object? sender, CancelEventArgs e)
    {
        try
        {
            if (sender is not ContextMenu contextMenu) return;
            if (contextMenu.PlacementTarget is not { DataContext: ImageData imageData }) return;

            if (imageData.ImagePath != null)
            {
                var romName = _selectedRomFileName;
                ButtonFactory.CreateContextMenu(imageData.ImagePath,
                    path => _ = UseImageAsync(romName, path), contextMenu);
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in Image_ContextMenuOpening");
        }
    }

    private async void BtnAiPickLocal_ClickAsync(object? sender, RoutedEventArgs e)
    {
        try
        {
            await RunAiPickAsync();
        }
        catch (Exception ex)
        {
            LogService.Warning(ex, "Error in BtnAiPickLocal_ClickAsync");
        }
    }

    private void LstMissingImages_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (e.Key == Key.Delete)
            {
                RemoveSelectedItem();
                App.AudioService.PlayClickSound();
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in LstMissingImages_KeyDown");
        }
    }

    private void TxtRomFolder_TextChanged(object? sender, TextChangedEventArgs e)
    {
        try
        {
            ScheduleFolderStateUpdate();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtRomFolder_TextChanged");
        }
    }

    private void TxtImageFolder_TextChanged(object? sender, TextChangedEventArgs e)
    {
        try
        {
            ScheduleFolderStateUpdate();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtImageFolder_TextChanged");
        }
    }

    /// <summary>
    ///     Debounces folder-path validation so typing or pasting a path does not call
    ///     Directory.Exists (which can block on a slow UNC share) and restart the
    ///     file-system watcher for every character.
    /// </summary>
    private void ScheduleFolderStateUpdate()
    {
        var version = ++_folderTextVersion;
        _folderTextDebounce?.Dispose();
        _folderTextDebounce = DispatcherTimer.RunOnce(() =>
        {
            if (version != _folderTextVersion) return;

            try
            {
                UpdateUiStateForFolderPaths();
            }
            catch (Exception ex)
            {
                LogService.Error(ex, "Error updating folder state after a path change");
            }
        }, TimeSpan.FromMilliseconds(300));
    }

    private void TxtRomFolder_LostFocus(object? sender, RoutedEventArgs e)
    {
        try
        {
            UpdateUiStateForFolderPaths();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtRomFolder_LostFocus");
        }
    }

    private void TxtImageFolder_LostFocus(object? sender, RoutedEventArgs e)
    {
        try
        {
            UpdateUiStateForFolderPaths();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtImageFolder_LostFocus");
        }
    }

    private void TxtRomFolder_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (e.Key == Key.Enter)
            {
                UpdateUiStateForFolderPaths();
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtRomFolder_KeyDown");
        }
    }

    private void TxtImageFolder_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (e.Key == Key.Enter)
            {
                UpdateUiStateForFolderPaths();
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in TxtImageFolder_KeyDown");
        }
    }

    private void MainWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (e.Key != Key.F8) return;

            var filePath = ScreenshotService.CaptureWindow(this);
            StatusMessage.Text = filePath is not null
                ? $"Screenshot saved: {filePath}"
                : "Screenshot failed. Check the log for details.";

            e.Handled = true;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in MainWindow_KeyDown");
        }
    }

    private string? GetValidatedImageFolderPath(bool showWarning = true)
    {
        return ValidateFolderPath(TxtImageFolder.Text?.Trim(), "Image", showWarning);
    }

    private string? GetValidatedRomFolderPath(bool showWarning = true)
    {
        return ValidateFolderPath(TxtRomFolder.Text?.Trim(), "ROM", showWarning);
    }

    private string? ValidateFolderPath(string? path, string folderType, bool showWarning)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (Directory.Exists(path)) return path;

        if (showWarning)
            Dialogs.ShowMessage(this,
                $"The {folderType.ToLowerInvariant()} folder path '{path}' is invalid or does not exist.",
                $"Invalid {folderType} Folder", MessageIcon.Warning);

        return null;
    }

    private bool FolderPathsAreValid()
    {
        return !string.IsNullOrEmpty(TxtRomFolder.Text?.Trim()) &&
               Directory.Exists(TxtRomFolder.Text.Trim()) &&
               !string.IsNullOrEmpty(TxtImageFolder.Text?.Trim()) &&
               Directory.Exists(TxtImageFolder.Text.Trim());
    }

    private void UpdateUiStateForFolderPaths()
    {
        try
        {
            var romText = TxtRomFolder.Text?.Trim() ?? string.Empty;
            var imageText = TxtImageFolder.Text?.Trim() ?? string.Empty;
            var romPathValid = !string.IsNullOrEmpty(romText) && Directory.Exists(romText);
            var imagePathValid = !string.IsNullOrEmpty(imageText) && Directory.Exists(imageText);
            BtnCheckForMissingImages.IsEnabled = romPathValid && imagePathValid;
            LstMissingImages.IsEnabled = romPathValid && imagePathValid;
            if (!romPathValid || !imagePathValid)
            {
                // Invalidate any running scan/search for the previous (now invalid)
                // paths so stale results cannot repopulate the cleared lists.
                _loadMissingCts?.Cancel();
                _findSimilarCts?.Cancel();
                _webSearchCts?.Cancel();
                _aiAssistCts?.Cancel();

                SetGoogleWebSearching(false);
                SetBingWebSearching(false);
                SetApiSearching(false);

                _imageFolderWatcher?.KnownRomNames = null;
                MissingImages.Clear();
                DisposeAndClearImages(SimilarImages);
                DisposeAndClearImages(PanelImages);
                LblApiSearchQuery.Content = null;
                HasSearchedApi = false;
                UpdateMissingCount();
                UpdateStatusImageCount();
            }

            StartImageFolderWatcher(imagePathValid ? imageText : null);

            if (CheckForMissingImagesCommand is DelegateCommand delegateCommand)
                delegateCommand.RaiseCanExecuteChanged();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in UpdateUiStateForFolderPaths");
        }
    }

    private void StartImageFolderWatcher(string? folderPath)
    {
        var samePath = AppConstants.FilePathComparer.Equals(_watchedFolderPath, folderPath);
        var watcherAlive = _imageFolderWatcher is { IsWatching: true };

        if (samePath && watcherAlive)
            return;

        _watchedFolderPath = folderPath;

        _imageFolderWatcher?.Stop();

        if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath))
        {
            LogService.Information(
                $"StartImageFolderWatcher: skipped (path='{folderPath}', exists={Directory.Exists(folderPath ?? "")})");
            return;
        }

        _imageFolderWatcher ??= new ImageFolderWatcher();
        _imageFolderWatcher.ImageFound -= OnImageFolderImageFound;
        _imageFolderWatcher.ImageFound += OnImageFolderImageFound;
        _imageFolderWatcher.ConversionFailed -= OnImageFolderConversionFailed;
        _imageFolderWatcher.ConversionFailed += OnImageFolderConversionFailed;
        _imageFolderWatcher.VerificationFailed -= OnImageFolderVerificationFailed;
        _imageFolderWatcher.VerificationFailed += OnImageFolderVerificationFailed;
        _imageFolderWatcher.VerifyImageAsync = VerifyImageWithAiAsync;
        try
        {
            if (_imageFolderWatcher.Start(folderPath))
                LogService.Information($"StartImageFolderWatcher: watcher started for '{folderPath}'");
        }
        catch (Exception ex)
        {
            LogService.Warning(ex,
                $"StartImageFolderWatcher: cannot watch folder '{folderPath}' — automatic detection disabled");
        }
    }

    private void OnImageFolderImageFound(string fileNameWithoutExtension)
    {
        _ = Dispatcher.UIThread.InvokeAsync(() =>
        {
            var index = MissingImages.ToList().FindIndex(m =>
                string.Equals(m.RomName, fileNameWithoutExtension, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                LogService.Information(
                    $"ImageFolderWatcher: image '{fileNameWithoutExtension}' does not match any missing ROM name — skipping");
                StatusMessage.Text =
                    $"Image '{fileNameWithoutExtension}.png' was saved but doesn't match any missing ROM name.";
                return;
            }

            RemoveSelectedItem(index);
            LogService.Information($"Auto-removed '{fileNameWithoutExtension}' from missing images.");
        });
    }

    private void OnImageFolderConversionFailed(string filePath, string errorMessage)
    {
        QueueWatcherMessage(
            $"Failed to convert image '{Path.GetFileName(filePath)}': {errorMessage}");
    }

    private void OnImageFolderVerificationFailed(string filePath, string romName)
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                StatusMessage.Text =
                    $"AI thinks '{Path.GetFileName(filePath)}' is not a cover for '{romName}' — rename skipped.";
            }
            catch (Exception ex)
            {
                LogService.WarningTransient(ex, "Could not update the status for an AI verification rejection.");
            }
        });

        QueueWatcherMessage(
            $"AI thinks '{Path.GetFileName(filePath)}' is not a cover for '{romName}' — the file was left as-is.");
    }

    /// <summary>
    ///     Collects watcher failures for a short window and shows a single summary dialog.
    ///     A folder of unsupported images used to stack one modal dialog per file.
    /// </summary>
    private void QueueWatcherMessage(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                _pendingWatcherMessages.Add(message);
                if (_watcherMessageScheduled) return;

                _watcherMessageScheduled = true;
                DispatcherTimer.RunOnce(FlushWatcherMessages, TimeSpan.FromMilliseconds(750));
            }
            catch (Exception ex)
            {
                LogService.WarningTransient(ex, "Could not queue an image-watcher message.");
            }
        });
    }

    private void FlushWatcherMessages()
    {
        _watcherMessageScheduled = false;
        if (_disposed || _pendingWatcherMessages.Count == 0) return;

        var messages = _pendingWatcherMessages.ToList();
        _pendingWatcherMessages.Clear();

        var body = messages.Count == 1
            ? messages[0]
            : $"{messages.Count} images could not be processed:\n\n" +
              string.Join("\n", messages.Take(5)) +
              (messages.Count > 5 ? $"\n...and {messages.Count - 5} more." : string.Empty);

        Dialogs.ShowMessage(this, body, "Image Processing", MessageIcon.Warning);
    }

    private async Task<bool> VerifyImageWithAiAsync(string filePath, string romName,
        CancellationToken cancellationToken)
    {
        if (!Settings.AiAssistEnabled || !Settings.AiVerifyOnSave) return true;

        // Shutting down: reject the rename instead of letting an unverified image
        // become a cover (the catch path below makes the same choice).
        if (_disposed) return false;

        try
        {
            _aiAssistService ??= new AiAssistService(Settings);
            var result = await _aiAssistService.VerifyAsync(romName, ResolveSearchName(romName), filePath,
                cancellationToken);

            if (result is null || result.IsMatch) return true;

            LogService.Information(
                $"AI verification rejected '{Path.GetFileName(filePath)}' for '{romName}' " +
                $"(confidence {result.Confidence:P0}): {result.Reason}");
            return false;
        }
        catch (Exception ex)
        {
            // During shutdown the AI service is disposed; reject the rename instead of
            // letting a possibly wrong image become a cover.
            if (_disposed) return false;

            LogService.WarningTransient(ex, "AI verification failed; proceeding without verification.");
            return true;
        }
    }

    private async Task<AiVerificationResult?> TryVerifyImageAsync(string romName, string imagePath)
    {
        if (_disposed || !Settings.AiAssistEnabled || !Settings.AiVerifyOnSave) return null;

        try
        {
            _aiAssistService ??= new AiAssistService(Settings);
            return await _aiAssistService.VerifyAsync(romName, ResolveSearchName(romName), imagePath,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogService.WarningTransient(ex, "AI verification failed; proceeding without verification.");
            return null;
        }
    }

    private string ResolveSearchName(string romName)
    {
        if (!Settings.UseMameDescriptions || _mameLookup is not { Count: > 0 }) return romName;

        return _mameLookup.TryGetValue(romName, out var description) && !string.IsNullOrEmpty(description)
            ? description
            : romName;
    }

    private async void SearchTabControl_SelectionChangedAsync(object? sender, SelectionChangedEventArgs e)
    {
        try
        {
            if (StatusSearchEngine == null) return;

            var tab = SearchTabControl.SelectedIndex;
            StatusSearchEngine.Text = tab switch
            {
                0 => "Local Files",
                1 => "Google Web",
                2 => "Bing Web",
                3 => "Google API",
                _ => "Unknown"
            };
            UpdateStatusImageCount();

            if (tab == 3 && string.IsNullOrWhiteSpace(Settings.GoogleKey))
            {
                await Dialogs.ShowMessageAsync(this,
                    "A Google API key is required to use the Google API search.\n\nPlease enter your API key in the settings window that will open.",
                    "API Key Required");

                var apiSettingsWindow = new ApiSettingsWindow(Settings);
                await apiSettingsWindow.ShowDialog(this);

                if (string.IsNullOrWhiteSpace(Settings.GoogleKey))
                {
                    StatusMessage.Text = "API key not set. Google API search is unavailable.";
                    return;
                }
            }

            // If an item is already selected, trigger the search for the new tab
            if (LstMissingImages.SelectedItem is MissingImageItem selectedItem)
                TriggerActiveTabSearch(selectedItem.SearchName);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "Error in SearchTabControl_SelectionChangedAsync");
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Dispose();
        _ = SettleBackgroundTasksAsync();
    }

    /// <summary>
    ///     Awaits the cancelled search/scan tasks after the window closes so they do not
    ///     keep running against disposed state. Never blocks the UI thread; each task is
    ///     bounded by a timeout.
    /// </summary>
    private async Task SettleBackgroundTasksAsync()
    {
        var timeout = Task.Delay(TimeSpan.FromSeconds(5));

        try
        {
            if (_findSimilarTask != null) await Task.WhenAny(_findSimilarTask, timeout);
        }
        catch (Exception ex)
        {
            LogService.Debug($"Find-similar task did not settle cleanly: {ex.Message}");
        }

        try
        {
            if (_loadMissingTask != null) await Task.WhenAny(_loadMissingTask, timeout);
        }
        catch (Exception ex)
        {
            LogService.Debug($"Missing-covers task did not settle cleanly: {ex.Message}");
        }

        try
        {
            // A queued pick may still be waiting behind the cancelled one; Dispose
            // marks the window disposed and the queue exits without writing a cover.
            await Task.WhenAny(_aiAutoPickQueue, timeout);
        }
        catch (Exception ex)
        {
            LogService.Debug($"AI pick queue did not settle cleanly: {ex.Message}");
        }
    }
}
