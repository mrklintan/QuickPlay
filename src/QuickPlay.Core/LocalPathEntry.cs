using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace QuickPlay.Core;

internal static partial class LocalPathEntry
{
    // IO_REPARSE_TAG_CLOUD and CLOUD_1 through CLOUD_F are sync-provider
    // placeholders. Junctions, symlinks and unknown tags stay excluded.
    internal static bool IsCloudTag(uint tag) => (tag & 0xFFFF0FFFu) == 0x9000001Au;

    internal static bool IsAllowed(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0) return true;
            if (!OperatingSystem.IsWindows()) return false;
            const uint openExisting = 3, openReparsePoint = 0x00200000, backupSemantics = 0x02000000;
            const int fileAttributeTagInfo = 9;
            // Query the entry itself, without following a link or reading audio data.
            using var handle = CreateFileW(path, 0, FileShare.ReadWrite | FileShare.Delete,
                0, openExisting, openReparsePoint | backupSemantics, 0);
            return !handle.IsInvalid &&
                GetFileInformationByHandleEx(handle, fileAttributeTagInfo, out var info, (uint)Marshal.SizeOf<TagInfo>()) &&
                IsCloudTag(info.Tag);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TagInfo { public uint Attributes, Tag; }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int type,
        out TagInfo info, uint size);
}
