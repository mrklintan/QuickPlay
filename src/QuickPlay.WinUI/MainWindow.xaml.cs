using System.Diagnostics;
using System.Collections.ObjectModel;
using QuickPlay.Audio;
using QuickPlay.Core;
using QuickPlay.Waveform;
using QuickPlay.WinUI.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

using Windows.System;
using WinRT.Interop;

namespace QuickPlay.WinUI;

public sealed partial class MainWindow : Window
{
    private const int WaveformPreviewPeakCount = 75;
    private const int WaveformDetailedPeakCount = 300;
    private readonly TrackCatalog _catalog = new();
    private readonly PlaybackQueue _queue = new();
    private readonly FolderNavigator _folderNavigator = new();
    private readonly ITrackMetadataReader _metadataReader = new TagLibTrackMetadataReader();
    private readonly ISettingsStore _settingsStore;
    private readonly ApplicationSettings _settings;
    private readonly PlaylistState _startupPlaylist;
    private readonly PlaylistSaveCoordinator _playlistSaveCoordinator;
    private readonly ShortcutManager _shortcutManager;
    private readonly ClipboardFileService _clipboardService = new();
    private readonly ShellFileService _shellFileService = new();
    private readonly ExplorerFileSelector _explorerFileSelector = new();
    private readonly PlaylistRestoreLogWriter _restoreLogWriter = new();
    private readonly HttpClient _updateHttpClient = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly GitHubUpdateService _updateService;
    private readonly AudioPlayer _player;
    private readonly PlaybackController _playback;
    private readonly IWaveformAnalyzer _waveformAnalyzer = new BassWaveformAnalyzer();
    private readonly DispatcherTimer _positionTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Dictionary<Track, TrackListItemViewModel> _itemsByTrack = [];
    private readonly Dictionary<Track, WaveformData> _waveformCache = [];
    private readonly Dictionary<PlaylistColumn, FrameworkElement> _playlistHeaderContainers = [];
    private readonly Dictionary<PlaylistColumn, Button> _playlistHeaderButtons = [];
    private Dictionary<PlaylistColumn, string> _playlistFilters => _settings.PlaylistLayout.Filters;
    private CancellationTokenSource? _waveformCancellation;
    private CancellationTokenSource? _waveformPreloadCancellation;
    private CancellationTokenSource? _metadataCancellation;
    private Task _waveformPreloadTask = Task.CompletedTask;
    private WaveformData? _waveform;
    private Line? _playheadLine;
    // This is always the explicitly opened folder, never a recursively discovered subfolder.
    // Manual and automatic sibling navigation both use its parent as their sibling scope.
    private string? _currentFolderPath;
    private bool _updatingSelection;
    private bool _dialogOpen;
    private ScrollViewer? _trackListScrollViewer;
    private PlaylistColumn? _resizingColumn;
    private double _resizeStartWidth;
    private TimeSpan _currentPlayedTime;
    private DateTimeOffset? _playbackClockStartedAt;
    private bool _playlistReadyForNavigation;
    private bool _naturalEndHandled;
    private bool _pausedByUser;
    private bool _priorityWaveformAnalysisInProgress;
    private bool _updateCheckInProgress;
    private TimeSpan _lastObservedPlaybackPosition;
    private bool _exitConfirmed;
    private bool _exitConfirmationOpen;
    private int _playlistSaveOverlayUsers;
    private DateTimeOffset _playlistSaveOverlayShownAt;

    public ObservableCollection<TrackListItemViewModel> Tracks { get; } = [];

    public MainWindow()
    {
        InitializeComponent();
        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "QuickPlay.ico");
        if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        ConfigureTitleBar();
        RootGrid.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKeyDown), true);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var settingsPath = System.IO.Path.Combine(localAppData, "QuickPlay", "settings.json");
        var playlistPath = System.IO.Path.Combine(localAppData, "QuickPlay", "playlist.json");
        MigrateLegacySettings(
            System.IO.Path.Combine(localAppData, "DJPlayer", "settings.json"),
            settingsPath);
        _settingsStore = new JsonSettingsStore(settingsPath);
        _settings = _settingsStore.Load();
        WindowPlacement.Restore(this, _settings.Window);
        var playlistStore = new JsonPlaylistStore(playlistPath, settingsPath);
        _startupPlaylist = playlistStore.Load();
        _playlistSaveCoordinator = new PlaylistSaveCoordinator(playlistStore, _startupPlaylist);
        _shortcutManager = new ShortcutManager(_settings);
        _updateService = new GitHubUpdateService(_updateHttpClient);
        _player = new AudioPlayer(new BassAudioBackend());
        _playback = new PlaybackController(_queue, _player, _settings);
        _positionTimer.Tick += OnPositionTimerTick;
        AppWindow.Closing += OnAppWindowClosing;
        Closed += OnClosed;
    }

    private static void MigrateLegacySettings(string legacyPath, string newPath)
    {
        if (File.Exists(newPath) || !File.Exists(legacyPath)) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(newPath)!);
            File.Copy(legacyPath, newPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyRibbonMode();
        if (_settings.RibbonLayout is { Length: > 0 } ribbonLayout)
        {
            try { Ribbon.LoadStateFromJson(ribbonLayout); }
            catch (Exception ex) { Debug.WriteLine(ex); }
        }
        if (_settings.QuickAccessToolbarVisible is bool quickAccessVisible)
            Ribbon.IsQuickAccessVisible = quickAccessVisible;
        _defaultLayout = _layoutSerializer.SaveToString(Dock);
        if (_settings.DockLayout is { Length: > 0 } savedLayout)
        {
            try { _layoutSerializer.LoadFromString(Dock, savedLayout); }
            catch (Exception) { _layoutSerializer.LoadFromString(Dock, _defaultLayout); }
        }
        UpdateMenuShortcutLabels();
        UpdateContinuePlaybackUi();
        ApplyPlaylistLayout(reorderQueue: false);
        _positionTimer.Start();
        RootGrid.Focus(FocusState.Programmatic);
        var launchArgs = Environment.GetCommandLineArgs();
        if (launchArgs.Length == 2 && TrackCatalog.SourceExists(launchArgs[1]))
            await OpenFolderAsync(System.IO.Path.GetFullPath(launchArgs[1]));
        else
            await RestoreSavedPlaylistAsync();

        _ = FolderActivation.ListenAsync(ActivateFolderAsync, _activationStop.Token);
    }

    private readonly CancellationTokenSource _activationStop = new();

    private async Task ActivateFolderAsync(string folder)
    {
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter &&
            presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
            presenter.Restore();
        Activate();
        if (System.IO.Path.IsPathFullyQualified(folder) && TrackCatalog.SourceExists(folder))
            await OpenFolderAsync(folder);
    }

    private async Task RestoreSavedPlaylistAsync()
    {
        var session = _startupPlaylist;
        if (!session.HasSavedPlaylist) return;

        var folderPath = session.RootFolder!;
        var savedFiles = session.Tracks.Select(track => track.Path).ToArray();
        var completedFiles = session.Tracks
            .Where(track => track.Played)
            .Select(track => track.Path)
            .ToArray();
        var savedCount = savedFiles.Length;
        if (!TrackCatalog.SourceExists(folderPath))
        {
            var missingRootFailures = savedFiles
                .Select(path => new PlaylistRestoreFailure(path, "The restore root folder does not exist."))
                .ToArray();
            ResetToDefaultState();
            await ShowRestoreWarningAsync(missingRootFailures, folderPath, useDefault: true);
            return;
        }

        var loadedCount = await OpenFolderAsync(
            folderPath,
            autoPlay: false,
            savedFiles,
            session.CurrentTrack,
            completedFiles);
        var missingCount = Math.Max(0, savedCount - loadedCount);
        var restoredPaths = _itemsByTrack.Keys
            .Select(track => track.FilePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var failures = savedFiles
            .Where(path => !restoredPaths.Contains(path))
            .Select(path => new PlaylistRestoreFailure(
                path,
                File.Exists(path)
                    ? "The file is not a supported audio file under the restore root."
                    : "File does not exist."))
            .ToArray();
        if (loadedCount == 0)
        {
            ResetToDefaultState();
            await ShowRestoreWarningAsync(failures, folderPath, useDefault: true);
        }
        else if (missingCount > 0)
        {
            await ShowRestoreWarningAsync(failures, folderPath, useDefault: false);
        }
    }

    private async Task ShowRestoreWarningAsync(
        IReadOnlyCollection<PlaylistRestoreFailure> failures,
        string folderPath,
        bool useDefault)
    {
        var fileCount = failures.Count;
        string? logPath = null;
        string? logError = null;
        try { logPath = _restoreLogWriter.Write(folderPath, failures); }
        catch (Exception exception) { logError = exception.Message; }
        var suffix = useDefault
            ? "QuickPlay will continue with an empty playlist and the default layout."
            : "The available tracks were restored.";
        var logStatus = logPath is not null
            ? $"\n\nA detailed report was saved to:\n{logPath}"
            : $"\n\nA detailed report could not be created{(string.IsNullOrWhiteSpace(logError) ? "." : $": {logError}")}";
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Playlist could not be fully restored",
            PrimaryButtonText = logPath is null ? string.Empty : "Open Log",
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close,
            Content = new TextBlock
            {
                Text = $"Could not load {fileCount} file{(fileCount == 1 ? string.Empty : "s")} from folder:\n{folderPath}\n\n{suffix}{logStatus}",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560
            }
        };
        _dialogOpen = true;
        try
        {
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && logPath is not null)
            {
                try { Process.Start(new ProcessStartInfo(logPath) { UseShellExecute = true }); }
                catch (Exception exception) { ShowNotice($"Could not open the restore log: {exception.Message}"); }
            }
        }
        finally
        {
            _dialogOpen = false;
            FocusPlaybackSurface();
        }
    }

    private void ResetToDefaultState()
    {
        CancelWaveformPreload(clearCache: true);
        _waveformCancellation?.Cancel();
        _player.Stop();
        _currentFolderPath = null;
        _itemsByTrack.Clear();
        _queue.SetTracks([]);
        _playlistReadyForNavigation = true;
        _naturalEndHandled = true;
        _settings.PlaylistLayout.ResetColumns();
        _settings.PlaylistLayout.ColumnWidths = PlaylistLayoutSettings.CreateDefaultWidths();
        ApplyPlaylistLayout(reorderQueue: false);
        CurrentFolderText.Label = "Folder —";
        ToolTipService.SetToolTip(CurrentFolderText, null);
        _waveform = null;
        DrawWaveform();
        ResetNowPlaying();
        UpdateTimeDisplay();
        SavePlaylistSession();
    }

    private async void OnChooseFolder(object sender, RoutedEventArgs e)
    {
        await ChooseFolderAsync();
    }

    private async Task ChoosePlaylistAsync()
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add(".m3u");
            picker.FileTypeFilter.Add(".m3u8");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            var file = await picker.PickSingleFileAsync();
            if (file is not null) await OpenFolderAsync(file.Path);
        }
        catch (Exception ex) { ShowNotice($"Could not open playlist: {ex.Message}"); }
        finally { FocusPlaybackSurface(); }
    }

    private async Task ChooseFolderAsync()
    {
        try
        {
            var path = await MusicFolderPicker.PickAsync(WindowNative.GetWindowHandle(this), _currentFolderPath);
            if (path is not null) await OpenFolderAsync(path);
        }
        catch (Exception ex)
        {
            ShowNotice($"Could not select a folder: {ex.Message}");
        }
        finally
        {
            FocusPlaybackSurface();
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Open a music folder or M3U playlist";
        e.DragUIOverride.IsCaptionVisible = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        try
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            var items = await e.DataView.GetStorageItemsAsync();
            var folder = items.FirstOrDefault(item => item is StorageFolder || TrackCatalog.IsPlaylist(item.Path));
            if (folder is null)
            {
                ShowNotice("Drop a music folder or M3U playlist.");
                return;
            }
            await OpenFolderAsync(folder.Path);
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private void OnExit(object sender, RoutedEventArgs e)
    {
        if (_exitConfirmed || _exitConfirmationOpen || _dialogOpen) return;
        _ = ConfirmExitAsync();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exitConfirmed) return;
        args.Cancel = true;
        if (_exitConfirmationOpen || _dialogOpen) return;
        _ = ConfirmExitAsync();
    }

    private async Task ConfirmExitAsync()
    {
        _exitConfirmationOpen = true;
        _dialogOpen = true;
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Exit QuickPlay?",
            PrimaryButtonText = "Exit",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            Content = new TextBlock
            {
                Text = "Are you sure you want to exit QuickPlay?",
                TextWrapping = TextWrapping.Wrap
            }
        };
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            await MonitorPlaylistSaveAsync(QueuePlaylistSave());
            try { SaveWorkspace(); }
            catch (Exception ex)
            {
                ShowNotice($"Could not save the workspace: {ex.Message}");
                return;
            }
            _exitConfirmed = true;
            Close();
        }
        finally
        {
            _dialogOpen = false;
            _exitConfirmationOpen = false;
            if (!_exitConfirmed) FocusPlaybackSurface();
        }
    }

    private async void OnClearPlaylist(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Clear playlist?",
            PrimaryButtonText = "Yes",
            CloseButtonText = "No",
            DefaultButton = ContentDialogButton.Close,
            Content = new TextBlock
            {
                Text = "Clear the current playlist and close the current folder?",
                TextWrapping = TextWrapping.Wrap
            }
        };
        _dialogOpen = true;
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            ClearPlaylist();
        }
        finally
        {
            _dialogOpen = false;
            FocusPlaybackSurface();
        }
    }

    private void ClearPlaylist()
    {
        _metadataCancellation?.Cancel();
        _waveformCancellation?.Cancel();
        CancelWaveformPreload(clearCache: true);
        _player.Stop();
        StopPlaybackClock();
        _currentPlayedTime = TimeSpan.Zero;
        _currentFolderPath = null;
        _itemsByTrack.Clear();
        _queue.SetTracks([]);
        RefreshVisibleQueue();
        _playlistReadyForNavigation = true;
        _naturalEndHandled = true;
        _pausedByUser = false;
        CurrentFolderText.Label = "Folder —";
        ToolTipService.SetToolTip(CurrentFolderText, null);
        _waveform = null;
        DrawWaveform();
        ResetNowPlaying();
        UpdateTimeDisplay();
        SavePlaylistSession();
    }

    private void OnOpenCurrentFileInExplorer(object sender, RoutedEventArgs e)
    {
        var track = _playback.CurrentTrack ?? _queue.Current;
        if (track is null)
        {
            ShowNotice("No current file to show in File Explorer.");
            return;
        }
        try { _explorerFileSelector.Select(track.FilePath); }
        catch (Exception exception) { ShowNotice($"Could not open File Explorer: {exception.Message}"); }
        FocusPlaybackSurface();
    }

    private readonly Digi21.WinUI.Docking.Serialization.DockSiteLayoutSerializer _layoutSerializer = new();
    private string _defaultLayout = "";

    private void OnRibbonCommand(object sender, RibbonSpace.Controls.RibbonItemInvokedEventArgs args)
    {
        if (_dialogOpen) return;
        FocusPlaybackSurface();
        if (Enum.TryParse<ApplicationCommand>(args.ItemId, out var command))
        {
            ExecuteCommand(command);
            return;
        }
        switch (args.ItemId)
        {
            case "ChooseFolder": OnChooseFolder(sender, new RoutedEventArgs()); break;
            case "OpenPlaylist": _ = ChoosePlaylistAsync(); break;
            case "Exit": OnExit(sender, new RoutedEventArgs()); break;
            case "ContinuePlayMenuClick": OnContinuePlayMenuClick(sender, new RoutedEventArgs()); break;
            case "DjModeMenuClick": OnDjModeMenuClick(sender, new RoutedEventArgs()); break;
            case "ClearPlaylist": OnClearPlaylist(sender, new RoutedEventArgs()); break;
            case "OpenCurrentFileInExplorer": OnOpenCurrentFileInExplorer(sender, new RoutedEventArgs()); break;
            case "HidePlayedMenuClick": OnHidePlayedMenuClick(sender, new RoutedEventArgs()); break;
            case "ShowFilterButtonMenuClick": OnShowFilterButtonMenuClick(sender, new RoutedEventArgs()); break;
            case "ShowFiltersMenuClick": OnShowFiltersMenuClick(sender, new RoutedEventArgs()); break;
            case "ClearPlaylistFiltersClick": OnClearPlaylistFiltersClick(sender, new RoutedEventArgs()); break;
            case "GeneralSettings": OnGeneralSettings(sender, new RoutedEventArgs()); break;
            case "ShortcutSettings": OnShortcutSettings(sender, new RoutedEventArgs()); break;
            case "PlaylistColumnsSettings": OnPlaylistColumnsSettings(sender, new RoutedEventArgs()); break;
            case "CheckForUpdates": OnCheckForUpdates(sender, new RoutedEventArgs()); break;
            case "About": OnAbout(sender, new RoutedEventArgs()); break;
            case "Playlist": TogglePanel(ListPanel, Digi21.WinUI.Docking.DockSide.Bottom); break;
            case "Waveform": TogglePanel(WavePanel, Digi21.WinUI.Docking.DockSide.Top); break;
            case "Reset": _layoutSerializer.LoadFromString(Dock, _defaultLayout); break;
            case "ShowQuickAccessToolbar": Ribbon.IsQuickAccessVisible = true; break;
            case "Compact":
                _settings.CompactRibbon = !_settings.CompactRibbon;
                ApplyRibbonMode();
                break;
        }
    }

    private void ApplyRibbonMode() => Ribbon.DisplayMode = _settings.CompactRibbon
        ? RibbonSpace.RibbonDisplayMode.Simplified : RibbonSpace.RibbonDisplayMode.Classic;

    private void TogglePanel(Digi21.WinUI.Docking.ToolWindow panel, Digi21.WinUI.Docking.DockSide side)
    {
        if (panel.IsOpen) Dock.CloseWindow(panel);
        else Dock.DockToolWindow(panel, side);
    }

    private void UpdateMenuShortcutLabels()
    {
        var menuItems = new (RibbonSpace.Controls.RibbonButton Item, ApplicationCommand Command)[]
        {
            (PlayPauseMenuItem, ApplicationCommand.PlayPause),
            (PreviousTrackMenuItem, ApplicationCommand.PreviousTrack),
            (NextTrackMenuItem, ApplicationCommand.NextTrack),
            (SeekBackwardShortMenuItem, ApplicationCommand.SeekBackwardShort),
            (SeekForwardShortMenuItem, ApplicationCommand.SeekForwardShort),
            (SeekBackwardLongMenuItem, ApplicationCommand.SeekBackwardLong),
            (SeekForwardLongMenuItem, ApplicationCommand.SeekForwardLong),
            (PreviousFolderMenuItem, ApplicationCommand.PreviousFolder),
            (NextFolderMenuItem, ApplicationCommand.NextFolder),
            (CopyTrackMenuItem, ApplicationCommand.CopyCurrentTrack),
            (DeleteTrackMenuItem, ApplicationCommand.DeleteCurrentTrack)
        };
        foreach (var (item, command) in menuItems)
        {
            var gesture = _settings.Shortcuts.GetValueOrDefault(command);
            ToolTipService.SetToolTip(item, gesture is { IsAssigned: true } ? gesture.DisplayText : item.Label);
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_dialogOpen || KeyboardGestureFactory.IsModifier(e.Key)) return;
        var gesture = KeyboardGestureFactory.Create(e.Key);
        if (IsMenuFocus() || VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot).Any(popup => popup.Child is MenuFlyoutPresenter))
        {
            if (e.Key == VirtualKey.Escape && !Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot).Any())
            {
                FocusPlaybackSurface();
                e.Handled = true;
            }
            return;
        }
        if (gesture == new ShortcutGesture((int)VirtualKey.O, ShortcutModifiers.Control))
        {
            e.Handled = true;
            _ = ChooseFolderAsync();
            return;
        }
        if (e.Handled || IsEditableFocus()) return;
        var command = _shortcutManager.Resolve(gesture);
        if (command is null) return;
        e.Handled = true;
        ExecuteCommand(command.Value);
    }

    private void OnTrackSelected(object sender, Microsoft.UI.Xaml.Controls.SelectionChangedEventArgs e)
    {
        if (_updatingSelection || TrackList.SelectedItem is not TrackListItemViewModel item ||
            ReferenceEquals(item.Track, _queue.Current)) return;
        if (!_playlistReadyForNavigation)
        {
            return;
        }
        try
        {
            UpdateCurrentCompletionStatus();
            var startPosition = _playback.SelectAndPlay(item.Track, _settings.RemovePlayedTracks);
            if (startPosition is null) return;
            RefreshVisibleQueue();
            PlayAndPresent(startPosition);
            SavePlaylistSession();
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private void OnTrackContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.ItemContainer is not ListViewItem container ||
            args.Item is not TrackListItemViewModel item) return;

        var selected = new MenuFlyoutItem();
        selected.Click += (_, _) =>
        {
            if (_queue.IsCompleted(item.Track))
            {
                _queue.MarkUnplayed(item.Track);
                if (ReferenceEquals(item.Track, _queue.Current)) ResetPlaybackClock();
            }
            else
            {
                _queue.MarkCompleted(item.Track);
            }
            UpdatePlaybackStyles();
            SavePlaylistSession();
        };
        var all = new MenuFlyoutItem { Text = "Mark All as Unplayed" };
        all.Click += (_, _) =>
        {
            _queue.MarkAllUnplayed();
            ResetPlaybackClock();
            UpdatePlaybackStyles();
            SavePlaylistSession();
        };
        var menu = new MenuFlyout();
        menu.Items.Add(selected);
        menu.Items.Add(all);
        menu.Opening += (_, _) =>
        {
            selected.Text = _queue.IsCompleted(item.Track)
                ? "Mark as Unplayed"
                : "Mark as Played";
            _updatingSelection = true;
            TrackList.SelectedItem = item;
            _updatingSelection = false;
        };
        container.ContextFlyout = menu;
    }

    private async void OnGeneralSettings(object sender, RoutedEventArgs e) =>
        await ShowSettingsAsync(SettingsCategory.Playback);

    private async void OnShortcutSettings(object sender, RoutedEventArgs e) =>
        await ShowSettingsAsync(SettingsCategory.Keyboard);

    private async void OnPlaylistColumnsSettings(object sender, RoutedEventArgs e) =>
        await ShowSettingsAsync(SettingsCategory.Playlist);

    private async Task ShowSettingsAsync(SettingsCategory initialCategory)
    {
        var dialog = new SettingsDialog(
            _settings,
            WindowNative.GetWindowHandle(this),
            initialCategory)
        {
            XamlRoot = RootGrid.XamlRoot
        };
        _dialogOpen = true;
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            dialog.ApplyTo(_settings);
            _settingsStore.Save(_settings);
            UpdateMenuShortcutLabels();
            UpdateContinuePlaybackUi();
            ApplyPlaylistLayout(reorderQueue: true);
            RootGrid.Focus(FocusState.Programmatic);
        }
        finally
        {
            _dialogOpen = false;
            FocusPlaybackSurface();
        }
    }

    private void ConfigureTitleBar()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            CustomTitleBar.Visibility = Visibility.Collapsed;
            return;
        }

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        var titleBar = AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = Colors.White;
        titleBar.ButtonInactiveForegroundColor = Colors.Gray;

        // Do not update XAML from AppWindow.Changed while Windows is switching
        // presenter state. In particular, minimize can briefly make title-bar
        // metrics unavailable and cause a COM failure in unpackaged WinUI apps.
        CustomTitleBar.Height = titleBar.Height;
        TitleBarRightInsetColumn.Width = new GridLength(titleBar.RightInset);
    }

    private void OnContinuePlayMenuClick(object sender, RoutedEventArgs e)
    {
        _settings.ContinuePlay = !_settings.ContinuePlay;
        SaveContinuePlaybackMode();
    }

    private void OnDjModeMenuClick(object sender, RoutedEventArgs e)
    {
        _settings.DjMode = !_settings.DjMode;
        SaveContinuePlaybackMode();
    }

    private void OnTitleBarPlaybackModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioMenuFlyoutItem { Tag: string mode }) return;
        switch (mode)
        {
            case "Full":
                _settings.ContinuePlay = true;
                _settings.DjMode = false;
                break;
            case "Dj":
                _settings.ContinuePlay = true;
                _settings.DjMode = true;
                break;
            case "Off":
                _settings.ContinuePlay = false;
                break;
            default:
                return;
        }

        SaveContinuePlaybackMode();
    }

    private void SaveContinuePlaybackMode()
    {
        _settingsStore.Save(_settings);
        UpdateContinuePlaybackUi();
    }

    private void UpdateContinuePlaybackUi()
    {
        ContinuePlayMenuItem.Label = (_settings.ContinuePlay ? "✓ " : "") + ContinuePlayMenuItem.Label?.TrimStart('✓', ' ');
        DjModeMenuItem.Label = (_settings.DjMode ? "✓ " : "") + DjModeMenuItem.Label?.TrimStart('✓', ' ');
        DjModeMenuItem.IsEnabled = _settings.ContinuePlay;

        ContinueFullTracksTitleBarItem.IsChecked = _settings.ContinuePlay && !_settings.DjMode;
        ContinueDjModeTitleBarItem.IsChecked = _settings.ContinuePlay && _settings.DjMode;
        ContinueOffTitleBarItem.IsChecked = !_settings.ContinuePlay;
        ContinueModeTitleBarButton.Content = $"Continue: {ContinuePlaybackModeLabel()}";
    }

    private string ContinuePlaybackModeLabel() =>
        !_settings.ContinuePlay
            ? "Off"
            : _settings.DjMode
                ? "DJ Mode"
                : "Full tracks";

    private async void OnAbout(object sender, RoutedEventArgs e)
    {
        var version = typeof(MainWindow).Assembly.GetName().Version;
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "About QuickPlay",
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close,
            Content = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "QuickPlay", FontSize = 22 },
                    new TextBlock { Text = $"Version {version?.ToString(4) ?? "1.2.0.0"}" },
                    new TextBlock
                    {
                        Text = "Fast Windows audio player for auditioning DJ and music libraries.",
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 420
                    }
                }
            }
        };
        _dialogOpen = true;
        try { await dialog.ShowAsync(); }
        finally
        {
            _dialogOpen = false;
            FocusPlaybackSurface();
        }
    }

    private async void PlayAndPresent(TimeSpan? startPosition)
    {
        var track = _queue.Current;
        if (startPosition is null || track is null) return;
        var item = FindItem(track);
        _updatingSelection = true;
        TrackList.SelectedItem = item;
        if (item is not null) TrackList.ScrollIntoView(item);
        _updatingSelection = false;
        UpdateNowPlaying(item);
        UpdatePlaybackStyles();
        _naturalEndHandled = false;
        _pausedByUser = false;
        _lastObservedPlaybackPosition = startPosition.Value;
        ResetPlaybackClock();
        UpdateTimeDisplay();

        _waveformCancellation?.Cancel();
        _waveformCancellation?.Dispose();
        _waveformCancellation = null;
        CancelWaveformPreload(clearCache: false);
        _waveform = null;
        DrawWaveform();
        CancellationTokenSource? priorityCancellation = null;

        try
        {
            try { await _waveformPreloadTask; }
            catch (Exception) { }
            if (!ReferenceEquals(track, _queue.Current)) return;

            if (_waveformCache.TryGetValue(track, out var cachedWaveform))
            {
                _waveform = cachedWaveform;
                DrawWaveform();
                RestartWaveformPreload();
                return;
            }

            var waveformCancellation = new CancellationTokenSource();
            priorityCancellation = waveformCancellation;
            _waveformCancellation = waveformCancellation;
            _priorityWaveformAnalysisInProgress = true;
            var waveform = await _waveformAnalyzer.AnalyzeAsync(
                track.FilePath,
                WaveformPreviewPeakCount,
                waveformCancellation.Token);
            if (waveformCancellation.IsCancellationRequested ||
                !ReferenceEquals(track, _queue.Current)) return;
            _waveform = waveform;
            DrawWaveform();

            waveform = await _waveformAnalyzer.AnalyzeAsync(
                track.FilePath,
                WaveformDetailedPeakCount,
                waveformCancellation.Token);
            if (waveformCancellation.IsCancellationRequested ||
                !ReferenceEquals(track, _queue.Current)) return;
            _waveform = waveform;
            _waveformCache[track] = waveform;
            DrawWaveform();
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
        finally
        {
            if (priorityCancellation is not null &&
                ReferenceEquals(_waveformCancellation, priorityCancellation))
            {
                _priorityWaveformAnalysisInProgress = false;
                RestartWaveformPreload();
            }
        }
    }

    private void OnWaveformPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_playback.Duration <= TimeSpan.Zero || WaveformCanvas.ActualWidth <= 0) return;
        var point = e.GetCurrentPoint(WaveformCanvas).Position;
        var position = _playback.SeekToFraction(Math.Clamp(point.X / WaveformCanvas.ActualWidth, 0, 1));
        if (position is not null)
        {
            _lastObservedPlaybackPosition = position.Value;
            _pausedByUser = false;
            StartPlaybackClock();
            UpdateTimeDisplay();
        }
        e.Handled = true;
    }

    private void OnWaveformSizeChanged(object sender, SizeChangedEventArgs e) => DrawWaveform();

    private void DrawWaveform()
    {
        WaveformCanvas.Children.Clear();
        var width = Math.Max(1, WaveformCanvas.ActualWidth);
        var height = Math.Max(1, WaveformCanvas.ActualHeight);
        if (_waveform is not null && _waveform.Peaks.Count > 0)
        {
            var center = height / 2;
            var points = new PointCollection();
            for (var index = 0; index < _waveform.Peaks.Count; index++)
            {
                var x = index * width / Math.Max(1, _waveform.Peaks.Count - 1);
                points.Add(new Windows.Foundation.Point(x, center - (_waveform.Peaks[index] * center)));
            }
            for (var index = _waveform.Peaks.Count - 1; index >= 0; index--)
            {
                var x = index * width / Math.Max(1, _waveform.Peaks.Count - 1);
                points.Add(new Windows.Foundation.Point(x, center + (_waveform.Peaks[index] * center)));
            }
            WaveformCanvas.Children.Add(new Polygon
            {
                Points = points,
                Fill = new SolidColorBrush(ColorHelper.FromArgb(255, 0, 153, 255))
            });
        }
        _playheadLine = new Line
        {
            Y1 = 0,
            Y2 = height,
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 2
        };
        WaveformCanvas.Children.Add(_playheadLine);
        UpdatePlayhead();
    }

    private async Task<int> OpenFolderAsync(
        string folderPath,
        bool autoPlay = true,
        IReadOnlyList<string>? savedPlaylist = null,
        string? savedCurrentTrack = null,
        IReadOnlyList<string>? savedCompletedFiles = null,
        TimeSpan? autoPlayStartPosition = null)
    {
        var showLoadingOverlay = false;
        try
        {
            CancelWaveformPreload(clearCache: true);
            _waveformCancellation?.Cancel();
            _player.Stop();
            _playlistReadyForNavigation = false;
            _naturalEndHandled = true;
            _pausedByUser = false;
            _metadataCancellation?.Cancel();
            _metadataCancellation?.Dispose();
            _metadataCancellation = new CancellationTokenSource();
            _currentFolderPath = System.IO.Path.GetFullPath(System.IO.Path.TrimEndingDirectorySeparator(folderPath));
            CurrentFolderText.Label = "Folder: " + System.IO.Path.GetFileName(_currentFolderPath);
            ToolTipService.SetToolTip(CurrentFolderText, _currentFolderPath);
            _waveform = null;
            DrawWaveform();
            var folderTracks = _catalog.LoadFolder(_currentFolderPath);
            IReadOnlyList<Track> tracks;
            Track? restoredCurrent = null;
            if (savedPlaylist is null)
            {
                tracks = folderTracks;
            }
            else
            {
                var byPath = folderTracks.ToDictionary(track => track.FilePath, StringComparer.OrdinalIgnoreCase);
                tracks = savedPlaylist
                    .Where(byPath.ContainsKey)
                    .Select(path => byPath[path])
                    .ToArray();
                if (!string.IsNullOrWhiteSpace(savedCurrentTrack))
                    restoredCurrent = tracks.FirstOrDefault(track =>
                        string.Equals(track.FilePath, savedCurrentTrack, StringComparison.OrdinalIgnoreCase));
            }
            _itemsByTrack.Clear();
            var items = tracks.Select(track => new TrackListItemViewModel(track)).ToArray();
            foreach (var item in items)
            {
                item.ConfigureColumns(_settings.PlaylistLayout.Columns, _settings.PlaylistLayout.ColumnWidths);
                _itemsByTrack.Add(item.Track, item);
            }
            var orderedTracks = savedPlaylist is null && !File.Exists(_currentFolderPath)
                ? SortItems(items).Select(item => item.Track).ToArray()
                : items.Select(item => item.Track).ToArray();
            var completedTracks = savedCompletedFiles is null
                ? []
                : tracks.Where(track => savedCompletedFiles.Contains(track.FilePath, StringComparer.OrdinalIgnoreCase));
            _queue.SetTracks(orderedTracks, restoredCurrent, completedTracks);
            RefreshVisibleQueue();
            SavePlaylistSession();
            if (tracks.Count == 0)
            {
                _playlistReadyForNavigation = true;
                ResetNowPlaying();
                ShowNotice("No supported audio files were found in that folder.");
                return 0;
            }
            if (FolderLoadingPolicy.ShouldShowProgress(tracks.Count))
            {
                showLoadingOverlay = true;
                FolderLoadingText.Text = $"Loading track 0 of {tracks.Count}";
                FolderLoadingProgress.Maximum = tracks.Count;
                FolderLoadingProgress.Value = 0;
                FolderLoadingOverlay.Visibility = Visibility.Visible;
                _dialogOpen = true;
                await Task.Yield();
            }
            if (!autoPlay)
            {
                ResetNowPlaying();
                UpdateTimeDisplay();
            }
            await LoadMetadataAsync(
                items,
                _metadataCancellation.Token,
                autoPlay,
                autoPlayStartPosition,
                completed =>
                {
                    if (!showLoadingOverlay) return;
                    FolderLoadingText.Text = $"Loading track {completed} of {tracks.Count}";
                    FolderLoadingProgress.Value = completed;
                });
            return tracks.Count;
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
            return 0;
        }
        finally
        {
            if (showLoadingOverlay)
            {
                FolderLoadingOverlay.Visibility = Visibility.Collapsed;
                _dialogOpen = false;
                FocusPlaybackSurface();
            }
        }
    }

    private async void OnCheckForUpdates(object sender, RoutedEventArgs e)
    {
        if (_updateCheckInProgress) return;
        _updateCheckInProgress = true;
        var closingForUpdate = false;
        try
        {
            var installedVersion = ReleaseVersion.Parse(
                typeof(MainWindow).Assembly.GetName().Version?.ToString(4) ?? "0.0.0.0");
            var update = await _updateService.CheckAsync(installedVersion);
            if (!update.IsUpdateAvailable)
            {
                await ShowUpdateMessageAsync(
                    "QuickPlay is up to date",
                    $"Installed version: {installedVersion}\nLatest version: {update.AvailableVersion}");
                return;
            }
            if (update.MsiAsset is null)
            {
                await ShowUpdateMessageAsync(
                    "Update unavailable",
                    $"Version {update.AvailableVersion} is available, but its x64 MSI installer could not be found.");
                return;
            }

            var confirmation = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = "A new version of QuickPlay is available",
                PrimaryButtonText = "Download and Install",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                Content = new TextBlock
                {
                    Text = $"Installed version: {installedVersion}\nAvailable version: {update.AvailableVersion}",
                    TextWrapping = TextWrapping.Wrap
                }
            };
            _dialogOpen = true;
            ContentDialogResult confirmationResult;
            try { confirmationResult = await confirmation.ShowAsync(); }
            finally { _dialogOpen = false; }
            if (confirmationResult != ContentDialogResult.Primary)
            {
                return;
            }

            var msiPath = await DownloadUpdateWithProgressAsync(update.MsiAsset);
            // Persist state before launching the installer so shutdown can be immediate.
            UpdateCurrentCompletionStatus();
            SaveWorkspace();
            await QueuePlaylistSave();
            var installerProcess = MsiInstallerLauncher.Start(msiPath);
            installerProcess.Dispose();

            closingForUpdate = true;
            _exitConfirmed = true;
            Close();
        }
        catch (Exception exception)
        {
            await ShowUpdateMessageAsync(
                "Could not check for updates",
                $"QuickPlay could not complete the update check.\n\n{exception.Message}");
        }
        finally
        {
            _updateCheckInProgress = false;
            if (!closingForUpdate && !_dialogOpen) FocusPlaybackSurface();
        }
    }

    private async Task<string> DownloadUpdateWithProgressAsync(UpdateAsset asset)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Downloading update...",
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = asset.Name, TextWrapping = TextWrapping.Wrap },
                    new ProgressBar { IsIndeterminate = true, Width = 420 }
                }
            }
        };
        _dialogOpen = true;
        var dialogTask = ShowDialogUntilHiddenAsync(dialog);
        await Task.Yield();
        try
        {
            return await _updateService.DownloadMsiAsync(asset);
        }
        finally
        {
            dialog.Hide();
            try { await dialogTask; } catch (Exception) { }
            _dialogOpen = false;
        }
    }

    private async Task ShowUpdateMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = title,
            CloseButtonText = "OK",
            DefaultButton = ContentDialogButton.Close,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 520
            }
        };
        _dialogOpen = true;
        try { await dialog.ShowAsync(); }
        finally { _dialogOpen = false; }
    }

    private static async Task ShowDialogUntilHiddenAsync(ContentDialog dialog) => await dialog.ShowAsync();

    private async Task LoadMetadataAsync(
        IReadOnlyList<TrackListItemViewModel> items,
        CancellationToken cancellationToken,
        bool autoPlay = false,
        TimeSpan? autoPlayStartPosition = null,
        Action<int>? reportProgress = null)
    {
        try
        {
            var current = _queue.Current;
            var ordered = items.OrderByDescending(item => ReferenceEquals(item.Track, current));
            var completed = 0;
            foreach (var item in ordered)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var metadata = await _metadataReader.ReadAsync(item.Track.FilePath, cancellationToken);
                item.ApplyMetadata(metadata);
                if (ReferenceEquals(item.Track, _queue.Current)) UpdateNowPlaying(item);
                reportProgress?.Invoke(++completed);
            }
            SortPlaylistAndRefresh();
            _playlistReadyForNavigation = true;
            if (autoPlay)
            {
                if (autoPlayStartPosition is TimeSpan startPosition)
                    ExecutePlayback(() => _playback.PlayCurrentFrom(startPosition));
                else
                    ExecutePlayback(_playback.PlayCurrent);
            }
        }
        catch (OperationCanceledException) { }
    }

    private async void ExecuteCommand(ApplicationCommand command)
    {
        switch (command)
        {
            case ApplicationCommand.PlayPause:
                TogglePlayPause();
                break;
            case ApplicationCommand.PreviousTrack:
                await PlayPreviousTrackAsync();
                break;
            case ApplicationCommand.NextTrack:
                await PlayNextTrackAsync();
                break;
            case ApplicationCommand.PreviousFolder:
                await NavigateSiblingFolderAsync(next: false);
                break;
            case ApplicationCommand.NextFolder:
                await NavigateSiblingFolderAsync(next: true);
                break;
            case ApplicationCommand.SeekBackwardShort:
                SeekAndPresent(TimeSpan.FromSeconds(-_settings.ShortSeekSeconds));
                break;
            case ApplicationCommand.SeekForwardShort:
                SeekAndPresent(TimeSpan.FromSeconds(_settings.ShortSeekSeconds));
                break;
            case ApplicationCommand.SeekBackwardLong:
                SeekAndPresent(TimeSpan.FromSeconds(-_settings.LongSeekSeconds));
                break;
            case ApplicationCommand.SeekForwardLong:
                SeekAndPresent(TimeSpan.FromSeconds(_settings.LongSeekSeconds));
                break;
            case ApplicationCommand.CopyCurrentTrack:
                await CopyCurrentTrackAsync();
                break;
            case ApplicationCommand.DeleteCurrentTrack:
                DeleteCurrentTrack();
                break;
        }
    }

    private async Task CopyCurrentTrackAsync()
    {
        var track = _playback.CurrentTrack;
        if (track is null)
        {
            ShowNotice("No active track to copy.");
            return;
        }
        try
        {
            await _clipboardService.CopyFileAsync(track.FilePath);
        }
        catch (Exception exception)
        {
            ShowNotice($"Could not copy track: {exception.Message}");
        }
    }

    private void DeleteCurrentTrack()
    {
        var track = _playback.CurrentTrack;
        if (track is null)
        {
            ShowNotice("No active track to delete.");
            return;
        }

        var position = _playback.Position;
        var wasPlaying = _playback.IsPlaying;
        var item = FindItem(track);
        _waveformCancellation?.Cancel();
        _player.Unload();

        bool deleted;
        try
        {
            deleted = _shellFileService.MoveToRecycleBinWithConfirmation(track.FilePath);
        }
        catch (Exception exception)
        {
            RestoreTrackAfterCancelledDelete(track, position, wasPlaying);
            ShowNotice($"Could not delete track: {exception.Message}");
            return;
        }

        if (!deleted)
        {
            RestoreTrackAfterCancelledDelete(track, position, wasPlaying);
            return;
        }

        _metadataCancellation?.Cancel();
        _queue.RemoveCurrent();
        _itemsByTrack.Remove(track);
        RefreshVisibleQueue();
        SavePlaylistSession();
        if (_queue.Current is null)
        {
            _waveform = null;
            DrawWaveform();
            ResetNowPlaying();
            UpdateTimeDisplay();
            return;
        }

        ExecutePlayback(_playback.PlayCurrent);
        _metadataCancellation?.Dispose();
        _metadataCancellation = new CancellationTokenSource();
        _ = LoadMetadataAsync(_itemsByTrack.Values.ToArray(), _metadataCancellation.Token);
    }

    private void RestoreTrackAfterCancelledDelete(Track track, TimeSpan position, bool wasPlaying)
    {
        var restoredPosition = _player.Play(track, position);
        PlayAndPresent(restoredPosition);
        if (wasPlaying) return;
        _player.TogglePause();
        _pausedByUser = true;
    }

    private void TogglePlayPause()
    {
        try
        {
            if (_playback.CurrentTrack is null && _queue.Current is not null)
            {
                if (!_playlistReadyForNavigation)
                {
                    return;
                }
                ExecutePlayback(_playback.PlayCurrent);
                return;
            }

            var wasPlaying = _playback.IsPlaying;
            if (wasPlaying) StopPlaybackClock();
            var isPlaying = _playback.TogglePause();
            if (isPlaying is null)
            {
                ShowNotice("Open a folder first.");
                return;
            }
            if (isPlaying.Value) StartPlaybackClock();
            _pausedByUser = !isPlaying.Value;
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private async Task NavigateSiblingFolderAsync(bool next)
    {
        if (_currentFolderPath is null) return;
        try
        {
            var folder = next
                ? _folderNavigator.MoveNext(_currentFolderPath)
                : _folderNavigator.MovePrevious(_currentFolderPath);
            if (folder is not null)
            {
                await OpenFolderAsync(folder);
                return;
            }

        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private async Task PlayNextTrackAsync()
    {
        try
        {
            if (!EnsurePlaylistReady()) return;
            UpdateCurrentCompletionStatus();
            var startPosition = _playback.MoveNextAndPlay(_settings.RemovePlayedTracks);
            if (startPosition is not null)
            {
                RefreshVisibleQueue();
                PlayAndPresent(startPosition);
                SavePlaylistSession();
                return;
            }

            if (_currentFolderPath is null) return;
            var nextFolder = _folderNavigator.MoveNext(_currentFolderPath);
            if (nextFolder is null)
            {
                return;
            }

            await OpenFolderAsync(nextFolder);
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private bool EnsurePlaylistReady()
    {
        if (_playlistReadyForNavigation) return true;
        return false;
    }

    private async void HandleContinuePlayback()
    {
        if (_naturalEndHandled || !_playlistReadyForNavigation || _playback.CurrentTrack is null)
            return;
        var position = _playback.Position;
        var action = ContinuePlaybackPolicy.Resolve(
                _settings.ContinuePlay,
                _settings.DjMode,
                _lastObservedPlaybackPosition,
                position,
                _playback.Duration,
                _settings.AdvanceBeforeTrackEnd,
                _playback.IsPlaying,
                _pausedByUser);
        _lastObservedPlaybackPosition = position;
        if (action == NaturalPlaybackEndAction.None) return;

        _naturalEndHandled = true;
        StopPlaybackClock();
        _queue.MarkCurrentCompleted();
        UpdatePlaybackStyles();
        SavePlaylistSession();

        if (action == NaturalPlaybackEndAction.Stop)
        {
            return;
        }

        try
        {
            var automaticStartPosition = ContinuePlaybackPolicy.AutomaticStartPosition(
                _settings.DjMode,
                _settings.ContinuePlayStartPosition);
            var startPosition = _playback.MoveNextAndPlayFrom(
                automaticStartPosition,
                _settings.RemovePlayedTracks);
            if (startPosition is not null)
            {
                RefreshVisibleQueue();
                PlayAndPresent(startPosition);
                SavePlaylistSession();
                return;
            }

            if (_currentFolderPath is null) return;
            var nextFolder = _folderNavigator.MoveNext(_currentFolderPath);
            if (nextFolder is null)
            {
                return;
            }

            await OpenFolderAsync(
                nextFolder,
                autoPlay: true,
                autoPlayStartPosition: automaticStartPosition);
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private async Task PlayPreviousTrackAsync()
    {
        try
        {
            if (!EnsurePlaylistReady()) return;
            UpdateCurrentCompletionStatus();
            var startPosition = _playback.MovePreviousAndPlay(_settings.RemovePlayedTracks);
            if (startPosition is null)
            {
                if (_currentFolderPath is null) return;
                var previousFolder = _folderNavigator.MovePrevious(_currentFolderPath);
                if (previousFolder is not null)
                {
                    await OpenFolderAsync(previousFolder);
                    return;
                }
                return;
            }
            RefreshVisibleQueue();
            PlayAndPresent(startPosition);
            SavePlaylistSession();
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private void ExecutePlayback(Func<TimeSpan?> action)
    {
        try { PlayAndPresent(action()); }
        catch (Exception exception) { ShowNotice(exception.Message); }
    }

    private void SeekAndPresent(TimeSpan offset)
    {
        try
        {
            var position = _playback.SeekBy(offset);
            if (position is null) return;
            _lastObservedPlaybackPosition = position.Value;
            _pausedByUser = false;
            StartPlaybackClock();
            UpdateTimeDisplay();
        }
        catch (Exception exception)
        {
            ShowNotice(exception.Message);
        }
    }

    private void UpdateNowPlaying(TrackListItemViewModel? item)
    {
        if (item is null) return;
        NowPlayingTitleText.Label = item.Title;
        NowPlayingArtistText.Label = string.IsNullOrWhiteSpace(item.Artist) ? "Unknown artist" : item.Artist;
        NowPlayingBpmText.Label = string.IsNullOrWhiteSpace(item.Bpm) ? "BPM —" : $"BPM {item.Bpm}";
        NowPlayingKeyText.Label = string.IsNullOrWhiteSpace(item.InitialKey) ? "Key —" : $"Key {item.InitialKey}";
        NowPlayingEnergyText.Label = string.IsNullOrWhiteSpace(item.Energy) ? "Energy —" : $"Energy {item.Energy}";
        CurrentFileNameText.Label = item.FileName;
    }

    private void ResetNowPlaying()
    {
        NowPlayingTitleText.Label = "Nothing playing";
        NowPlayingArtistText.Label = "Artist —";
        NowPlayingBpmText.Label = "BPM —";
        NowPlayingKeyText.Label = "Key —";
        NowPlayingEnergyText.Label = "Energy —";
        CurrentFileNameText.Label = "File —";
    }

    private void UpdateCurrentCompletionStatus()
    {
        var current = _queue.Current;
        if (current is null || _queue.IsCompleted(current) ||
            !PlayedTrackPolicy.ShouldMarkCompleted(_settings, CurrentPlayedTime)) return;
        _queue.MarkCurrentCompleted();
        UpdatePlaybackStyles();
        SavePlaylistSession();
    }

    private TimeSpan CurrentPlayedTime => _currentPlayedTime +
        (_playbackClockStartedAt is DateTimeOffset started && _playback.IsPlaying
            ? DateTimeOffset.UtcNow - started
            : TimeSpan.Zero);

    private void ResetPlaybackClock()
    {
        _currentPlayedTime = TimeSpan.Zero;
        _playbackClockStartedAt = _playback.IsPlaying ? DateTimeOffset.UtcNow : null;
    }

    private void StartPlaybackClock()
    {
        if (_playbackClockStartedAt is null) _playbackClockStartedAt = DateTimeOffset.UtcNow;
    }

    private void StopPlaybackClock()
    {
        if (_playbackClockStartedAt is not DateTimeOffset started) return;
        _currentPlayedTime += DateTimeOffset.UtcNow - started;
        _playbackClockStartedAt = null;
    }

    private void ApplyPlaylistLayout(bool reorderQueue)
    {
        _settings.PlaylistLayout.EnsureValid();
        BuildPlaylistHeaders();
        foreach (var item in _itemsByTrack.Values)
            item.ConfigureColumns(_settings.PlaylistLayout.Columns, _settings.PlaylistLayout.ColumnWidths);

        if (reorderQueue) SortPlaylistAndRefresh();
        else RefreshVisibleQueue();
    }

    private IEnumerable<TrackListItemViewModel> SortItems(IEnumerable<TrackListItemViewModel> items)
    {
        var layout = _settings.PlaylistLayout;
        var sorter = new PlaylistSorter(layout.SortColumn, layout.SortDirection);
        return items.OrderBy(item => item.Metadata, sorter);
    }

    private void SortPlaylistAndRefresh()
    {
        var ordered = SortItems(_queue.Tracks.Select(track => _itemsByTrack[track]))
            .Select(item => item.Track)
            .ToArray();
        _queue.ReorderTracks(ordered);
        RefreshVisibleQueue();
        SavePlaylistSession();
        RestartWaveformPreload();
    }

    private void RestartWaveformPreload()
    {
        CancelWaveformPreload(clearCache: false);
        if (_priorityWaveformAnalysisInProgress || _queue.Tracks.Count == 0) return;

        var tracks = _queue.Tracks.ToArray();
        var previousTask = _waveformPreloadTask;
        var cancellation = new CancellationTokenSource();
        _waveformPreloadCancellation = cancellation;
        _waveformPreloadTask = PreloadWaveformsAsync(previousTask, tracks, cancellation.Token);
    }

    private async Task PreloadWaveformsAsync(
        Task previousTask,
        IReadOnlyList<Track> tracks,
        CancellationToken cancellationToken)
    {
        try { await previousTask; }
        catch (Exception) { }
        if (cancellationToken.IsCancellationRequested) return;

        foreach (var track in tracks)
        {
            if (cancellationToken.IsCancellationRequested) return;
            if (_waveformCache.ContainsKey(track)) continue;
            try
            {
                var waveform = await _waveformAnalyzer.AnalyzeAsync(
                    track.FilePath,
                    WaveformDetailedPeakCount,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested) return;
                if (waveform.Peaks.Count > 0) _waveformCache[track] = waveform;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception)
            {
                // A single unreadable file must not stop the rest of the preload queue.
            }
        }
    }

    private void CancelWaveformPreload(bool clearCache)
    {
        _waveformPreloadCancellation?.Cancel();
        _waveformPreloadCancellation?.Dispose();
        _waveformPreloadCancellation = null;
        if (clearCache) _waveformCache.Clear();
    }

    private void RefreshVisibleQueue()
    {
        _updatingSelection = true;
        try
        {
            Tracks.Clear();
            foreach (var track in _queue.VisibleTracks)
            {
                if (_itemsByTrack.TryGetValue(track, out var item) &&
                    (!_settings.PlaylistLayout.HidePlayed || !_queue.IsCompleted(track) ||
                        ReferenceEquals(track, _queue.Current)) &&
                    PlaylistFilter.Matches(item.GetDisplayText, _playlistFilters)) Tracks.Add(item);
            }
            var currentItem = _queue.Current is not null ? FindItem(_queue.Current) : null;
            TrackList.SelectedItem = currentItem is not null && Tracks.Contains(currentItem) ? currentItem : null;
            if (TrackList.SelectedItem is not null) TrackList.ScrollIntoView(TrackList.SelectedItem);
        }
        finally
        {
            _updatingSelection = false;
        }
        UpdatePlaybackStyles(refreshVisibility: false);
        ApplyPlaylistWidthsToViewport();
    }

    private void UpdatePlaybackStyles(bool refreshVisibility = true)
    {
        if (refreshVisibility && _settings.PlaylistLayout.HidePlayed)
        {
            RefreshVisibleQueue();
            return;
        }
        foreach (var (track, item) in _itemsByTrack)
            item.SetPlaybackState(
                _queue.IsCompleted(track),
                ReferenceEquals(track, _queue.Current) && _playback.CurrentTrack is not null);
    }

    private void BuildPlaylistHeaders()
    {
        foreach (var column in _playlistFilters.Keys.Except(_settings.PlaylistLayout.Columns).ToArray())
            _playlistFilters.Remove(column);
        PlaylistHeaderPanel.Children.Clear();
        _playlistHeaderContainers.Clear();
        _playlistHeaderButtons.Clear();
        foreach (var column in _settings.PlaylistLayout.Columns)
        {
            var width = _settings.PlaylistLayout.ColumnWidths[column];
            var container = new Grid
            {
                Width = width,
                Height = _settings.PlaylistLayout.ShowFilters ? 76 : 36,
                Background = new SolidColorBrush(ColorHelper.FromArgb(255, 41, 41, 41))
            };
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_settings.PlaylistLayout.ShowFilters ? 40 : 0) });
            var button = new Button
            {
                Tag = column,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Stretch,
                Padding = new Thickness(8, 0, 8, 0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            button.Click += OnPlaylistHeaderClick;
            container.Children.Add(button);

            var filter = new TextBox
            {
                Tag = column,
                Text = _playlistFilters.GetValueOrDefault(column, string.Empty),
                PlaceholderText = "Filter...",
                Visibility = _settings.PlaylistLayout.ShowFilters ? Visibility.Visible : Visibility.Collapsed,
                MinWidth = 0,
                Margin = new Thickness(4, 0, 8, 4),
                Padding = new Thickness(4, 3, 4, 3),
                FontSize = 12
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                filter, $"Filter {PlaylistColumns.Get(column).DisplayName}");
            ToolTipService.SetToolTip(filter, "Contains text (case-insensitive). Escape clears this filter.");
            filter.TextChanged += OnPlaylistFilterChanged;
            filter.KeyDown += (_, e) =>
            {
                if (e.Key != VirtualKey.Escape) return;
                filter.Text = string.Empty;
                e.Handled = true;
            };
            Grid.SetRow(filter, 1);
            container.Children.Add(filter);

            var resizeHandle = new Thumb
            {
                Tag = column,
                Width = 12,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Colors.Transparent)
            };
            ToolTipService.SetToolTip(resizeHandle, "Drag to resize column");
            resizeHandle.DragStarted += OnColumnResizeStarted;
            resizeHandle.DragDelta += OnColumnResizeDelta;
            resizeHandle.DragCompleted += OnColumnResizeCompleted;
            Grid.SetRowSpan(resizeHandle, 2);
            Canvas.SetZIndex(resizeHandle, 1);
            container.Children.Add(resizeHandle);

            var divider = new Border
            {
                Width = 1,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(ColorHelper.FromArgb(255, 82, 82, 82))
            };
            Grid.SetRowSpan(divider, 2);
            container.Children.Add(divider);

            _playlistHeaderContainers[column] = container;
            _playlistHeaderButtons[column] = button;
            PlaylistHeaderPanel.Children.Add(container);
        }
        UpdatePlaylistHeaderLabels();
        UpdatePlaylistFilterControls();
        ApplyPlaylistWidthsToViewport();
    }

    private void OnHidePlayedMenuClick(object sender, RoutedEventArgs e)
    {
        _settings.PlaylistLayout.HidePlayed = !_settings.PlaylistLayout.HidePlayed;
        RefreshVisibleQueue();
        SavePlaylistLayout();
    }

    private void OnShowFilterButtonMenuClick(object sender, RoutedEventArgs e)
    {
        _settings.PlaylistLayout.ShowFilterButton = !_settings.PlaylistLayout.ShowFilterButton;
        if (!_settings.PlaylistLayout.ShowFilterButton)
        {
            _playlistFilters.Clear();
            _settings.PlaylistLayout.ShowFilters = false;
        }
        BuildPlaylistHeaders();
        RefreshVisibleQueue();
        SavePlaylistLayout();
    }

    private void OnShowFiltersMenuClick(object sender, RoutedEventArgs e)
    {
        SetPlaylistFiltersVisible(!_settings.PlaylistLayout.ShowFilters);
    }

    private void OnPlaylistFiltersToggleClick(object sender, RoutedEventArgs e)
    {
        SetPlaylistFiltersVisible(PlaylistFiltersToggle.IsChecked == true);
    }

    private void SetPlaylistFiltersVisible(bool visible)
    {
        _settings.PlaylistLayout.ShowFilters = visible && _settings.PlaylistLayout.ShowFilterButton;
        BuildPlaylistHeaders();
        SavePlaylistLayout();
    }

    private void OnClearPlaylistFiltersClick(object sender, RoutedEventArgs e)
    {
        _playlistFilters.Clear();
        BuildPlaylistHeaders();
        RefreshVisibleQueue();
        PlaylistFiltersToggle.Focus(FocusState.Programmatic);
        SavePlaylistLayout();
    }

    private void UpdatePlaylistFilterControls()
    {
        HidePlayedMenuItem.Label = (_settings.PlaylistLayout.HidePlayed ? "✓ " : "") + HidePlayedMenuItem.Label?.TrimStart('✓', ' ');
        var showButton = _settings.PlaylistLayout.ShowFilterButton;
        ShowFilterButtonMenuItem.Label = (showButton ? "✓ " : "") + ShowFilterButtonMenuItem.Label?.TrimStart('✓', ' ');
        ShowFiltersMenuItem.IsEnabled = showButton;
        PlaylistFiltersToggle.Visibility = showButton ? Visibility.Visible : Visibility.Collapsed;
        PlaylistFilterButtonColumn.Width = new GridLength(showButton ? 56 : 0);
        TrackList.Margin = new Thickness(0, 0, showButton ? 56 : 0, 0);
        PlaylistFiltersToggle.IsChecked = _settings.PlaylistLayout.ShowFilters;
        ShowFiltersMenuItem.Label = (_settings.PlaylistLayout.ShowFilters ? "✓ " : "") + ShowFiltersMenuItem.Label?.TrimStart('✓', ' ');
        PlaylistFiltersLabel.Text = _playlistFilters.Count == 0 ? string.Empty : _playlistFilters.Count.ToString();
        PlaylistFiltersLabel.Visibility = _playlistFilters.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ClearPlaylistFiltersMenuItem.IsEnabled = showButton && _playlistFilters.Count > 0;
        PlaylistFiltersToggle.Foreground = (Brush)Application.Current.Resources[
            _playlistFilters.Count > 0 ? "SystemControlHighlightAccentBrush" : "TextFillColorPrimaryBrush"];
        var hint = _settings.PlaylistLayout.ShowFilters ? "Hide filter fields" : "Show filter fields";
        if (_playlistFilters.Count > 0)
            hint += "\nActive filters: " + string.Join("; ", _playlistFilters.Select(
                pair => $"{PlaylistColumns.Get(pair.Key).DisplayName}: {pair.Value}"));
        ToolTipService.SetToolTip(PlaylistFiltersToggle, hint);
    }

    private void OnPlaylistFilterChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { Tag: PlaylistColumn column } filter ||
            !_playlistHeaderContainers.TryGetValue(column, out var header) ||
            !ReferenceEquals(filter.Parent, header)) return;
        if (_playlistFilters.GetValueOrDefault(column, string.Empty) == filter.Text) return;
        if (string.IsNullOrWhiteSpace(filter.Text)) _playlistFilters.Remove(column);
        else _playlistFilters[column] = filter.Text;
        SavePlaylistLayout();
        UpdatePlaylistFilterControls();
        RefreshVisibleQueue();
    }

    private void UpdatePlaylistHeaderLabels()
    {
        var layout = _settings.PlaylistLayout;
        foreach (var (column, button) in _playlistHeaderButtons)
        {
            var indicator = column == layout.SortColumn
                ? layout.SortDirection == PlaylistSortDirection.Ascending ? " ▲" : " ▼"
                : string.Empty;
            button.Content = PlaylistColumns.Get(column).DisplayName + indicator;
        }
    }

    private void OnPlaylistHeaderClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PlaylistColumn column }) return;
        var layout = _settings.PlaylistLayout;
        if (layout.SortColumn == column)
        {
            layout.SortDirection = layout.SortDirection == PlaylistSortDirection.Ascending
                ? PlaylistSortDirection.Descending
                : PlaylistSortDirection.Ascending;
        }
        else
        {
            layout.SortColumn = column;
            layout.SortDirection = PlaylistSortDirection.Ascending;
        }

        UpdatePlaylistHeaderLabels();
        SortPlaylistAndRefresh();
        SavePlaylistLayout();
    }

    private void OnColumnResizeStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb { Tag: PlaylistColumn column }) return;
        _resizingColumn = column;
        _resizeStartWidth = _playlistHeaderContainers.TryGetValue(column, out var header)
            ? header.ActualWidth
            : _settings.PlaylistLayout.ColumnWidths[column];
    }

    private void OnColumnResizeDelta(object sender, DragDeltaEventArgs e)
    {
        if (_resizingColumn is not PlaylistColumn column) return;
        var definition = PlaylistColumns.Get(column);
        _resizeStartWidth = Math.Clamp(_resizeStartWidth + e.HorizontalChange, definition.MinimumWidth, 1200);
        var width = _resizeStartWidth;
        _settings.PlaylistLayout.ColumnWidths[column] = width;
        ApplyPlaylistWidthsToViewport();
    }

    private void OnColumnResizeCompleted(object sender, DragCompletedEventArgs e)
    {
        FinishColumnResize();
    }

    private void FinishColumnResize()
    {
        if (_resizingColumn is null) return;
        _resizingColumn = null;
        SavePlaylistLayout();
    }

    private void ApplyColumnWidth(PlaylistColumn column, double width)
    {
        if (_playlistHeaderContainers.TryGetValue(column, out var header)) header.Width = width;
        foreach (var item in _itemsByTrack.Values) item.SetColumnWidth(column, width);
    }

    private void OnPlaylistViewportSizeChanged(object sender, SizeChangedEventArgs e) =>
        ApplyPlaylistWidthsToViewport();

    private void ApplyPlaylistWidthsToViewport()
    {
        var columns = _settings.PlaylistLayout.Columns;
        if (columns.Count == 0) return;
        var configuredTotal = columns.Sum(column => _settings.PlaylistLayout.ColumnWidths[column]);
        var viewportWidth = Math.Max(0, PlaylistHeaderScrollViewer.ActualWidth - 2);
        var extra = Math.Max(0, viewportWidth - configuredTotal);
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            var width = _settings.PlaylistLayout.ColumnWidths[column];
            if (index == columns.Count - 1) width += extra;
            ApplyColumnWidth(column, width);
        }
    }

    private void SavePlaylistLayout()
    {
        try
        {
            _settingsStore.Save(_settings);
        }
        catch (Exception exception)
        {
            ShowNotice($"Could not save playlist layout: {exception.Message}");
        }
    }

    private void OnTrackListLoaded(object sender, RoutedEventArgs e)
    {
        var scrollViewer = FindDescendant<ScrollViewer>(TrackList);
        if (ReferenceEquals(scrollViewer, _trackListScrollViewer)) return;
        if (_trackListScrollViewer is not null) _trackListScrollViewer.ViewChanged -= OnTrackListViewChanged;
        _trackListScrollViewer = scrollViewer;
        if (_trackListScrollViewer is not null) _trackListScrollViewer.ViewChanged += OnTrackListViewChanged;
    }

    private void OnTrackListViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_trackListScrollViewer is null) return;
        PlaylistHeaderScrollViewer.ChangeView(_trackListScrollViewer.HorizontalOffset, null, null, true);
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) return match;
            var descendant = FindDescendant<T>(child);
            if (descendant is not null) return descendant;
        }
        return null;
    }

    private TrackListItemViewModel? FindItem(Track track) =>
        _itemsByTrack.GetValueOrDefault(track);

    private void OnPositionTimerTick(object? sender, object e)
    {
        UpdateCurrentCompletionStatus();
        UpdateTimeDisplay();
        HandleContinuePlayback();
    }

    private void UpdateTimeDisplay()
    {
        CurrentTimeText.Text = FormatPosition(_playback.Position);
        DurationText.Text = FormatPosition(_playback.Duration);
        UpdatePlayhead();
    }

    private void UpdatePlayhead()
    {
        if (_playheadLine is null || _playback.Duration <= TimeSpan.Zero) return;
        var fraction = Math.Clamp(_playback.Position.TotalSeconds / _playback.Duration.TotalSeconds, 0, 1);
        var x = fraction * Math.Max(1, WaveformCanvas.ActualWidth);
        _playheadLine.X1 = x;
        _playheadLine.X2 = x;
        _playheadLine.Y2 = Math.Max(1, WaveformCanvas.ActualHeight);
    }

    private bool IsEditableFocus()
    {
        var current = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as DependencyObject;
        while (current is not null)
        {
            if (current is TextBox or RichEditBox or PasswordBox or AutoSuggestBox or NumberBox or ComboBox)
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private bool IsMenuFocus()
    {
        var current = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as DependencyObject;
        while (current is not null)
        {
            if (current == Ribbon || current is MenuFlyoutItem or MenuFlyoutPresenter) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void FocusPlaybackSurface()
    {
        if (_playback.CurrentTrack is not null)
        {
            TrackList.Focus(FocusState.Programmatic);
            return;
        }

        RootGrid.Focus(FocusState.Programmatic);
    }

    private void SaveWorkspace()
    {
        _settings.Window = WindowPlacement.Capture(this) ?? _settings.Window;
        _settings.RibbonLayout = Ribbon.SaveStateToJson();
        _settings.QuickAccessToolbarVisible = Ribbon.IsQuickAccessVisible;
        _settings.CompactRibbon = Ribbon.DisplayMode == RibbonSpace.RibbonDisplayMode.Simplified;
        _settings.DockLayout = _layoutSerializer.SaveToString(Dock);
        _settingsStore.Save(_settings);
    }

    private void ShowNotice(string message)
    {
        Notice.Message = message;
        Notice.IsOpen = true;
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _activationStop.Cancel();
        _positionTimer.Stop();
        _metadataCancellation?.Cancel();
        _metadataCancellation?.Dispose();
        _waveformCancellation?.Cancel();
        _waveformCancellation?.Dispose();
        CancelWaveformPreload(clearCache: true);
        _updateHttpClient.Dispose();
        _player.Dispose();
    }

    private void SavePlaylistSession() =>
        _ = MonitorPlaylistSaveAsync(QueuePlaylistSave());

    private Task QueuePlaylistSave() =>
        _playlistSaveCoordinator.QueueSave(CapturePlaylistState());

    private PlaylistState CapturePlaylistState()
    {
        var playlist = new PlaylistState();
        var tracks = _queue.Tracks;
        if (string.IsNullOrWhiteSpace(_currentFolderPath) || tracks.Count == 0)
            return playlist;

        playlist.RootFolder = _currentFolderPath;
        playlist.CurrentTrack = _queue.Current?.FilePath;
        playlist.Tracks = tracks
            .Select(track => new PlaylistTrackState
            {
                Path = track.FilePath,
                Played = _queue.IsCompleted(track)
            })
            .ToList();
        return playlist;
    }

    private async Task MonitorPlaylistSaveAsync(Task saveTask)
    {
        var showedOverlay = false;
        try
        {
            if (await Task.WhenAny(saveTask, Task.Delay(300)) != saveTask)
            {
                showedOverlay = true;
                if (_playlistSaveOverlayUsers++ == 0)
                {
                    _playlistSaveOverlayShownAt = DateTimeOffset.UtcNow;
                    PlaylistSavingOverlay.Visibility = Visibility.Visible;
                }
            }

            await saveTask;
        }
        catch (Exception exception)
        {
            ShowNotice($"Could not save playlist: {exception.GetBaseException().Message}");
        }
        finally
        {
            if (showedOverlay && --_playlistSaveOverlayUsers == 0)
            {
                var visibleFor = DateTimeOffset.UtcNow - _playlistSaveOverlayShownAt;
                var remaining = TimeSpan.FromMilliseconds(400) - visibleFor;
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining);
                if (_playlistSaveOverlayUsers == 0)
                    PlaylistSavingOverlay.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static string FormatPosition(TimeSpan position) =>
        $"{(int)position.TotalMinutes:00}:{position.Seconds:00}";

}
