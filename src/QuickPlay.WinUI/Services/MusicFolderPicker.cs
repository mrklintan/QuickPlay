using System.Runtime.InteropServices;

namespace QuickPlay.WinUI.Services;

internal static class MusicFolderPicker
{
    private const int Cancelled = unchecked((int)0x800704C7);
    private const uint PickFolders = 0x20;
    private const uint ForceFileSystem = 0x40;
    private const uint NoChangeDirectory = 0x08;
    private const uint FileSystemPath = 0x80058000;

    internal static Task<string?> PickAsync(nint owner, string? currentPath)
    {
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { result.SetResult(Pick(owner, currentPath)); }
            catch (Exception ex) { result.SetException(ex); }
        }) { IsBackground = true, Name = "Windows folder picker" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }

    private static string? Pick(nint owner, string? currentPath)
    {
        var instance = new FileOpenDialog();
        try
        {
            var dialog = (IFileDialog)instance;
            dialog.GetOptions(out var options);
            dialog.SetOptions(options | PickFolders | ForceFileSystem | NoChangeDirectory);
            dialog.SetTitle("Open Folder");

            var hasCurrentFolder = Directory.Exists(currentPath);
            var startPath = hasCurrentFolder ? currentPath! : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrEmpty(startPath))
            {
                var iid = typeof(IShellItem).GUID;
                if (SHCreateItemFromParsingName(startPath, 0, in iid, out var start) >= 0)
                {
                    try
                    {
                        if (hasCurrentFolder)
                        {
                            dialog.SetFolder(start);
                            dialog.SetFileName(startPath);
                        }
                        else dialog.SetDefaultFolder(start);
                    }
                    finally { Marshal.ReleaseComObject(start); }
                }
            }

            var status = dialog.Show(owner);
            if (status == Cancelled) return null;
            Marshal.ThrowExceptionForHR(status);
            dialog.GetResult(out var folder);
            try
            {
                folder.GetDisplayName(FileSystemPath, out var name);
                try { return Marshal.PtrToStringUni(name); }
                finally { Marshal.FreeCoTaskMem(name); }
            }
            finally { Marshal.ReleaseComObject(folder); }
        }
        finally { Marshal.ReleaseComObject(instance); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid iid, out IShellItem item);

    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    private class FileOpenDialog { }

    // Unused entries preserve the native vtable order.
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(nint owner);
        void SetFileTypes();
        void SetFileTypeIndex();
        void GetFileTypeIndex();
        void Advise();
        void Unadvise();
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem folder);
        void SetFolder(IShellItem folder);
        void GetFolder();
        void GetCurrentSelection();
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel();
        void SetFileNameLabel();
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler();
        void GetParent();
        void GetDisplayName(uint format, out nint name);
    }
}
