using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using QuickPlay.Audio;
using QuickPlay.Desktop.Theme;
using QuickPlay.WinUI;

namespace QuickPlay.Desktop;

public partial class App : Application
{
    Mutex? instance;
    readonly CancellationTokenSource stop = new();
    public App() : this(true) { }

    internal App(bool launchPlayer)
    {
        DisabledControls.Register();
        if (launchPlayer) Startup += StartPlayer;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCommandLineW();

    async void StartPlayer(object sender, StartupEventArgs e)
    {
        // Environment.CommandLine can be reconstructed from argv, losing the URI's inner quotes.
        var raw = Marshal.PtrToStringUni(GetCommandLineW()) ?? "";
        if (QuickPlay.Core.LaunchSource.ParseCommandLine(raw, e.Args) is not {} launch) { Shutdown(2); return; }
        try
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            // Give integration tests their own settings, mutex and pipe, including child processes.
            if (Environment.GetEnvironmentVariable("QUICKPLAY_DATA_ROOT") is { Length: > 0 } isolated)
            {
                if (!Path.IsPathFullyQualified(isolated)) throw new ArgumentException(nameof(isolated));
                local = Path.GetFullPath(isolated);
                FolderActivation.ProfileSuffix = "." + Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(local)))[..16];
            }
            // MyLibrary uses one channel per Windows user and session for both source types.
            instance = new Mutex(false, @"Local\" + FolderActivation.Name, out var first);
            var source = launch.PathName;
            if (!first)
            {
                FolderActivation.Forward(launch.ForwardArgument);
                Shutdown();
                return;
            }
            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "bass.dll")))
            {
                L.Use(Appearance.Load(Path.Combine(local, "QuickPlay", "settings.json")).Language);
                if (!await BassSetup.EnsureAsync(AppContext.BaseDirectory, BassSetup.Ask, BassSetup.InstallAsync))
                {
                    Shutdown(1);
                    return;
                }
            }
            var path = ProfileMigration.Prepare(local);
            var window = new MainWindow(path, new BassAudioBackend());
            MainWindow = window;
            window.Show();
            if (source.Length != 0) _ = window.OpenAsync(source, localOnly: launch.LocalOnly);
            else _ = window.RestoreSessionAsync();
            _ = FolderActivation.ListenAsync(window.ReceiveSourceAsync, stop.Token);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.Get("Startup"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        stop.Cancel();
        stop.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
