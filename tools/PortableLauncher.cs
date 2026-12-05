using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class PortableLauncher
{
    [STAThread]
    private static int Main()
    {
        var directory = Path.Combine(Path.GetTempPath(), "QuickPlay-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("application.zip"))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                archive.ExtractToDirectory(directory);
            using (var app = Process.Start(new ProcessStartInfo(Path.Combine(directory, "QuickPlay.WinUI.exe")) { WorkingDirectory = directory, UseShellExecute = false }))
            {
                app.WaitForExit();
                return app.ExitCode;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "QuickPlay", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
