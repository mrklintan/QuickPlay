using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class PortableLauncher
{
    [STAThread]
    private static int Main(string[] args)
    {
        var directory = Path.Combine(Path.GetTempPath(), "QuickPlay-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("application.zip"))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                archive.ExtractToDirectory(directory);
            var start = new ProcessStartInfo(Path.Combine(directory, "QuickPlay.WinUI.exe")) { WorkingDirectory = directory, UseShellExecute = false };
            if (args.Length == 1 && args[0].StartsWith("quickplay:", StringComparison.OrdinalIgnoreCase))
            {
                var uri = args[0];
                if (uri.StartsWith("quickplay:\"", StringComparison.OrdinalIgnoreCase) && uri.EndsWith("\"") && uri.Length >= 12)
                    uri = "quickplay:" + uri.Substring(11, uri.Length - 12);
                if (uri.Contains("\"")) return 2;
                start.Arguments = "\"" + uri + new string('\\', uri.Length - uri.TrimEnd('\\').Length) + "\"";
            }
            else if (args.Length == 1 && Directory.Exists(args[0]))
                start.Arguments = "\"" + Path.Combine(Path.GetFullPath(args[0]), ".") + "\"";
            else if (args.Length == 1 && File.Exists(args[0]) &&
                (Path.GetExtension(args[0]).Equals(".m3u", StringComparison.OrdinalIgnoreCase) ||
                 Path.GetExtension(args[0]).Equals(".m3u8", StringComparison.OrdinalIgnoreCase)))
                start.Arguments = "\"" + Path.GetFullPath(args[0]) + "\"";
            else if (args.Length != 0) return 2;
            using (var app = Process.Start(start))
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
