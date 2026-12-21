using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using QuickPlay.Core;
using WinRT.Interop;

namespace QuickPlay.WinUI;

internal static partial class WindowPlacement
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        internal int Length, Flags, Show, MinX, MinY, MaxX, MaxY, Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetWindowPlacement(nint window, ref Placement placement);


    internal static WindowGeometry? Capture(Window window)
    {
        var data = new Placement { Length = Marshal.SizeOf<Placement>() };
        if (GetWindowPlacement(WindowNative.GetWindowHandle(window), ref data) == 0) return null;
        return new(data.Right - data.Left, data.Bottom - data.Top,
            data.Show == 3 || (data.Show == 2 && (data.Flags & 2) != 0));
    }

    internal static void Restore(Window window, WindowGeometry? saved)
    {
        if (saved is not { Width: > 0, Height: > 0 }) return;
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(window.AppWindow.Id,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min(saved.Width, area.Width), Math.Min(saved.Height, area.Height)));
        if (saved.Maximized && window.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            presenter.Maximize();
    }
}