using QuickPlay.Core;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    readonly DispatcherTimer persist = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly CancellationTokenSource lifetime = new();
    readonly JsonPlaylistStore sessions;
    readonly PlaylistSaveCoordinator saves;
    bool sessionChanged;

    internal Task RestoreSessionAsync()
    {
        var saved = sessions.Load();
        return saved.HasSavedPlaylist ? OpenAsync(saved.RootFolder!, saved: saved) : Task.CompletedTask;
    }

    void ChangedQueue()
    {
        sessionChanged = true;
        persist.Stop();
        persist.Start();
    }

    Task SaveQueue()
    {
        persist.Stop();
        if (!sessionChanged) return saves.FlushAsync();
        return saves.QueueSave(new PlaylistState
        {
            RootFolder = source,
            CurrentTrack = queue.Current?.FilePath,
            Tracks = queue.Tracks.Select(t => new PlaylistTrackState { Path = t.FilePath, Played = queue.IsCompleted(t) }).ToList()
        });
    }

    static void FitWorkArea(Window window)
    {
        var area = SystemParameters.WorkArea;
        window.MinWidth = Math.Min(window.MinWidth, area.Width);
        window.MinHeight = Math.Min(window.MinHeight, area.Height);
        window.Width = Math.Min(window.Width, area.Width);
        window.Height = Math.Min(window.Height, area.Height);
    }

    void RestoreWindow()
    {
        FitWorkArea(this);
        if (appearance.Window is not { Width: > 0, Height: > 0 } saved) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        Width = Math.Min(SystemParameters.WorkArea.Width, saved.Width / dpi.DpiScaleX);
        Height = Math.Min(SystemParameters.WorkArea.Height, saved.Height / dpi.DpiScaleY);
        if (saved.Maximized) WindowState = WindowState.Maximized;
    }

    void SaveWindow()
    {
        var bounds = RestoreBounds;
        var dpi = VisualTreeHelper.GetDpi(this);
        if (!bounds.IsEmpty)
            appearance.Window = new((int)Math.Round(bounds.Width * dpi.DpiScaleX),
                (int)Math.Round(bounds.Height * dpi.DpiScaleY), WindowState == WindowState.Maximized);
        appearance.QuickAccess = RibbonBar.IsQuickAccessToolBarVisible;
        appearance.Compact = RibbonBar.IsSimplified;
        appearance.WpfDockLayout = CaptureDocking();
        CaptureColumns();
        appearance.Save(profile);
    }

    void ExitApplication(object sender, RoutedEventArgs e) => Close();

    public static string ProductVersion => typeof(App).Assembly.GetName().Version!.ToString();

    async void CheckUpdates(object sender, RoutedEventArgs e)
    {
        Updates.IsEnabled = false;
        using var client = new HttpClient();
        var service = new GitHubUpdateService(client);
        var token = lifetime.Token;
        try
        {
            var version = ReleaseVersion.Parse(ProductVersion);
            var result = await service.CheckAsync(version, token);
            token.ThrowIfCancellationRequested();
            if (!result.IsUpdateAvailable || result.MsiAsset == null)
            {
                MessageBox.Show(this, L.Get(result.IsUpdateAvailable ? "MissingMsi" : "Latest"), "Quickplay " + version);
                return;
            }
            if (MessageBox.Show(this, L.Get("Install"), "Quickplay " + result.AvailableVersion,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            Status.Text = L.Get("Download");
            var file = await service.DownloadMsiAsync(result.MsiAsset, cancellationToken: token);
            token.ThrowIfCancellationRequested();
            SaveWindow();
            SaveQueue().GetAwaiter().GetResult();
            using var installer = MsiInstallerLauncher.Start(file);
            Close();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { if (!token.IsCancellationRequested) MessageBox.Show(this, ex.Message, L.Get("Updates")); }
        finally { Updates.IsEnabled = true; Status.Text = source; }
    }
}
