using AvalonDock.Layout;
using AvalonDock.Controls;
using AvalonDock.Serializer.Xml;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    string defaultLayout = "";

    void InitializeDocking()
    {
        PlayerPane.IsSelected = true;
        defaultLayout = CaptureDocking();
        if (appearance.WpfDockLayout is { Length: > 0 } saved)
        {
            try { RestoreDocking(saved); }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or
                System.Xml.XmlException or ArgumentException or FormatException or OverflowException)
            {
                RestoreDocking(defaultLayout);
                Status.Text = L.Get("LayoutError");
            }
        }
        Dock.Layout.Updated += DockUpdated;
        UpdateWindowCommands();
    }

    void DockUpdated(object? sender, EventArgs e) => UpdateWindowCommands();

    string CaptureDocking()
    {
        // AvalonDock can update the size before it commits the last window move.
        foreach (var window in Application.Current.Windows.OfType<LayoutFloatingWindowControl>())
        {
            if (window.Model.Root != Dock.Layout || !window.IsVisible) continue;
            var bounds = window.RestoreBounds;
            if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) continue;
            if (window.Model is LayoutAnchorableFloatingWindow { RootPanel: {} group })
            {
                group.FloatingLeft = bounds.Left;
                group.FloatingTop = bounds.Top;
                group.FloatingWidth = bounds.Width;
                group.FloatingHeight = bounds.Height;
            }
            foreach (var node in window.Model.Descendents().OfType<LayoutContent>())
            {
                node.FloatingLeft = bounds.Left;
                node.FloatingTop = bounds.Top;
                node.FloatingWidth = bounds.Width;
                node.FloatingHeight = bounds.Height;
            }
        }
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        new XmlLayoutSerializer(Dock).Serialize(output);
        return output.ToString();
    }

    void RestoreDocking(string xml)
    {
        var contents = new[] { PlayerPane, SearchPane, ListPane }.ToDictionary(p => p.ContentId, p => p.Content);
        var serializer = new XmlLayoutSerializer(Dock);
        serializer.LayoutSerializationCallback += (_, e) =>
        {
            if (e.Model is not LayoutAnchorable || !contents.Remove(e.Model.ContentId, out var content))
                throw new InvalidDataException("Okänd panel i fönsterlayouten.");
            e.Content = content;
        };
        using var input = new StringReader(xml);
        serializer.Deserialize(input);
        var panels = Dock.Layout.Descendents().OfType<LayoutAnchorable>().ToDictionary(p => p.ContentId);
        if (contents.Count != 0 || panels.Count != 3 || !panels.ContainsKey("player") ||
            !panels.ContainsKey("search") || !panels.ContainsKey("playlist"))
            throw new InvalidDataException("Ofullständig fönsterlayout.");
        PlayerPane = panels["player"];
        SearchPane = panels["search"];
        ListPane = panels["playlist"];
        PlayerPane.Title = PlayerTitle(CurrentRow()?.Metadata);
        ListPane.Title = L.Get("Playlist");
        SearchPane.Title = L.Get("Search");
    }

    static bool NeedsDock(LayoutAnchorable panel) =>
        panel.IsFloating || panel.Parent is LayoutDocumentPane;

    void DockFromMenu(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: AvalonDock.Controls.LayoutItem { LayoutElement: LayoutAnchorable panel } })
            PlacePanel(panel);
    }

    void TabFromMenu(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: AvalonDock.Controls.LayoutItem { LayoutElement: LayoutAnchorable panel } })
            return;
        var root = Dock.Layout.RootPanel;
        // A permanent empty document host consumes the available space in AvalonDock.
        if (!root.Descendents().OfType<LayoutDocumentPane>().Any())
        {
            var index = SearchPane.Parent is LayoutAnchorablePane search && search.Parent == root ? 1 : 0;
            root.InsertChildAt(index, new LayoutDocumentPane());
        }
        panel.DockAsDocument();
        panel.IsSelected = panel.IsActive = true;
    }

    void TogglePanel(object sender, RoutedEventArgs e)
    {
        var panel = sender == FloatSearch ? SearchPane : sender == FloatList ? ListPane : PlayerPane;
        if (panel.IsAutoHidden) panel.ToggleAutoHide();
        if (NeedsDock(panel)) PlacePanel(panel);
        else panel.Float();
    }

    void UpdateWindowCommands()
    {
        FloatSearch.Header = NeedsDock(SearchPane) ? L.Get("DockSearch") : L.Get("FloatSearch");
        FloatList.Header = NeedsDock(ListPane) ? L.Get("DockList") : L.Get("FloatList");
        FloatPlayer.Header = NeedsDock(PlayerPane) ? L.Get("DockPlayer") : L.Get("FloatPlayer");
        // AvalonDock may insert an empty document host when a tool window floats.
        // Wait until the drag/tab operation has finished before reclaiming its space.
        if (!cleanupPending && Dock.Layout.RootPanel.Children.OfType<LayoutDocumentPane>().Any(p => p.ChildrenCount == 0))
        {
            cleanupPending = true;
            Dispatcher.BeginInvoke(() =>
            {
                RemoveEmptyDocuments();
                cleanupPending = false;
            });
        }
    }

    bool cleanupPending;

    void RemoveEmptyDocuments()
    {
        var root = Dock.Layout.RootPanel;
        foreach (var pane in root.Children.OfType<LayoutDocumentPane>().Where(p => p.ChildrenCount == 0).ToArray())
            root.RemoveChild(pane);
    }

    void PlacePanel(LayoutAnchorable panel)
    {
        if (panel.IsAutoHidden) panel.ToggleAutoHide();
        var previous = panel.Parent;
        previous.RemoveChild(panel);
        if (previous is LayoutDocumentPane { ChildrenCount: 0 } empty)
            empty.Parent?.RemoveChild(empty);
        var root = Dock.Layout.RootPanel;
        var partner = panel == PlayerPane ? SearchPane : PlayerPane;
        if (panel != ListPane && !partner.IsFloating && partner.Parent is LayoutAnchorablePane group)
        {
            group.InsertChildAt(panel == PlayerPane ? 0 : group.ChildrenCount, panel);
        }
        else
        {
            root.Orientation = Orientation.Vertical;
            var pane = new LayoutAnchorablePane(panel)
            {
                DockHeight = new GridLength(panel == ListPane ? 3.2 : 1, GridUnitType.Star),
                DockMinHeight = panel == ListPane ? 100 : 112
            };
            root.InsertChildAt(panel == ListPane ? root.Children.Count : 0, pane);
        }
        Dock.Layout.CollectGarbage();
        RemoveEmptyDocuments();
        panel.IsSelected = panel.IsActive = true;
        UpdateWindowCommands();
    }

    void ResetPanels(object sender, RoutedEventArgs e)
    {
        Dock.Layout.Updated -= DockUpdated;
        RestoreDocking(defaultLayout);
        Dock.Layout.Updated += DockUpdated;
        PlayerPane.IsSelected = true;
        UpdateWindowCommands();
    }
}
