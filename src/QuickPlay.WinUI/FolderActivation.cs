using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;

namespace QuickPlay.WinUI;

internal static class FolderActivation
{
    internal static string ProfileSuffix { get; set; } = "";
    internal static string Name => $"QuickPlay.Folder.v1.{WindowsIdentity.GetCurrent().User!.Value}.{Process.GetCurrentProcess().SessionId}{ProfileSuffix}";
    internal static void Forward(string folder)
    {
        using var client = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect(30000);
        using var writer = new StreamWriter(client);
        writer.WriteLine(folder);
    }

    internal static async Task ListenAsync(Func<string,Task> open, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                string? folder;
                using (var pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
                {
                    await pipe.WaitForConnectionAsync(stop);
                    using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    readTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                    using var reader = new StreamReader(pipe);
                    folder = await reader.ReadLineAsync(readTimeout.Token);
                }
                if (folder is not null && !stop.IsCancellationRequested) await open(folder);
            }
            catch (OperationCanceledException) { }
            catch (IOException ex) { Debug.WriteLine(ex); }
        }
    }
}
