using System.Diagnostics;
using System.Windows;

namespace QuickPlay.Desktop;

internal static class BassSetup
{
    internal static bool Ask(string directory) =>
        MessageBox.Show(string.Format(L.Get("BassQuestion"), directory), "Quickplay – BASS",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    internal static async Task<bool> EnsureAsync(string directory, Func<string, bool> ask, Func<string, Task> install)
    {
        var path = Path.Combine(directory, "bass.dll");
        if (File.Exists(path)) return true;
        if (!ask(directory)) return false;
        try { await install(directory); }
        catch (OperationCanceledException) { return false; }
        if (!File.Exists(path)) throw new FileNotFoundException(L.Get("BassFailed"), path);
        return true;
    }

    internal static async Task InstallAsync(string directory)
    {
        var app = Application.Current;
        var mode = app.ShutdownMode;
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var progress = new Window
        {
            Title = "Quickplay – BASS", SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize,
            Content = new System.Windows.Controls.TextBlock { Text = L.Get("BassProgress"), Margin = new Thickness(32) }
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        progress.Closed += (_, _) => timeout.Cancel();
        try
        {
            progress.Show();
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
                ArgumentList = { "-NoProfile", "-NonInteractive", "-File", Path.Combine(directory, "scripts", "Install-Bass.ps1"),
                    "-Destination", directory }
            };
            using var process = Process.Start(info) ?? throw new IOException(L.Get("BassFailed"));
            var errors = process.StandardError.ReadToEndAsync();
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill();
                if (!progress.IsVisible) throw;
                throw new TimeoutException(L.Get("BassFailed"));
            }
            if (process.ExitCode != 0)
                throw new IOException(L.Get("BassFailed") + Environment.NewLine + (await errors).Trim());
        }
        finally
        {
            if (progress.IsVisible) progress.Close();
            app.ShutdownMode = mode;
        }
    }
}
