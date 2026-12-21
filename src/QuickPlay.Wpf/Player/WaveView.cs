using SW = System.Windows;
using Controls = System.Windows.Controls;
using Media = System.Windows.Media;
using Input = System.Windows.Input;

namespace QuickPlay.Desktop.Player;

internal static class InputFocus
{
    internal static bool ArrowsBelongTo(SW.DependencyObject? source)
    {
        for(var node=source;node!=null;node=node is Media.Visual?Media.VisualTreeHelper.GetParent(node):SW.LogicalTreeHelper.GetParent(node))
            if(node is Controls.Primitives.TextBoxBase or Controls.PasswordBox or Controls.ComboBox or Controls.TreeView or Controls.Slider
                or Controls.Primitives.MenuBase or Fluent.Ribbon)return true;
        return false;
    }
}

// Match the original QuickPlay polygon. Only rebuild when the track or panel size changes.
internal sealed class WaveView : SW.FrameworkElement
{
    static readonly Media.SolidColorBrush Fill = new(Media.Color.FromRgb(0, 153, 255));
    Media.StreamGeometry? geometry;
    SW.Size cachedSize;
    double? playhead;

    internal float[] Peaks { get; private set; } = [];

    internal void SetData(QuickPlay.Waveform.WaveformData? data)
    {
        Peaks = data?.Peaks.ToArray() ?? [];
        geometry = null;
        InvalidateVisual();
    }

    internal double? Playhead
    {
        get => playhead;
        set
        {
            if (playhead == value) return;
            playhead = value;
            InvalidateVisual();
        }
    }

    public WaveView()
    {
        Cursor = Input.Cursors.Hand;
        MinHeight = 40;
        SW.Automation.AutomationProperties.SetName(this, L.Get("Wave"));
        ToolTip = L.Get("SeekHint");
    }

    Media.StreamGeometry BuildGeometry()
    {
        var shape = new Media.StreamGeometry();
        double mid = ActualHeight / 2;
        double step = ActualWidth / Math.Max(1, Peaks.Length - 1);
        SW.Point Point(int index, int side) =>
            new(index * step, mid + side * mid * Math.Clamp(Peaks[index], 0, 1));
        using (var draw = shape.Open())
        {
            draw.BeginFigure(Point(0, -1), true, true);
            for (int i = 1; i < Peaks.Length; i++) draw.LineTo(Point(i, -1), false, false);
            for (int i = Peaks.Length - 1; i >= 0; i--) draw.LineTo(Point(i, 1), false, false);
        }
        shape.Freeze();
        return shape;
    }

    protected override void OnRender(Media.DrawingContext context)
    {
        context.DrawRectangle(Media.Brushes.Transparent, null, new SW.Rect(RenderSize));
        if (Peaks.Length > 0 && ActualWidth > 0)
        {
            if (geometry == null || cachedSize != RenderSize)
            {
                geometry = BuildGeometry();
                cachedSize = RenderSize;
            }
            context.DrawGeometry(Fill, null, geometry);
        }
        if (playhead is double head)
            context.DrawRectangle(Media.Brushes.White, null,
                new SW.Rect(Math.Clamp(head * ActualWidth - 1, 0, Math.Max(0, ActualWidth - 2)), 0, 2, ActualHeight));
    }
}
