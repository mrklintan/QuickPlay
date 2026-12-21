using QuickPlay.Core;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    Dictionary<QuickPlay.Core.Track, TrackRow> rows = [];
    PlaylistLayoutSettings Layout => appearance.Layout;
    internal readonly Dictionary<PlaylistColumn, TextBox> FilterFields = [];

    void StyleRow(DataGridRow row)
    {
        if (row.Item is not TrackRow item) return;
        row.FontWeight = queue.IsCompleted(item.Track) ? FontWeights.Normal : FontWeights.Bold;
        row.FontStyle = item.Track == playback.CurrentTrack ? FontStyles.Italic : FontStyles.Normal;
    }
    readonly string[] Names = new string[16];

    void CaptureColumns()
    {
        Layout.Columns = Tracks.Columns.OrderBy(c => c.DisplayIndex).Select(Id).ToList();
        foreach (var column in Tracks.Columns)
            if (column.ActualWidth > 0) Layout.ColumnWidths[Id(column)] = column.ActualWidth;
        Layout.EnsureValid();
    }

    static PlaylistColumn Id(DataGridColumn column) => Enum.Parse<PlaylistColumn>(column.SortMemberPath);

    void BuildColumns()
    {
        Tracks.FrozenColumnCount = 0;
        Tracks.Columns.Clear();
        FilterFields.Clear();
        var text = new Style(typeof(TextBlock));
        text.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        text.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
        text.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(8,0,8,0)));
        text.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,
            new Binding("Text") { RelativeSource = RelativeSource.Self }));
        text.Setters.Add(new EventSetter(FrameworkElement.ToolTipOpeningEvent,
            new ToolTipEventHandler((sender,e) => e.Handled = !IsClipped((TextBlock)sender))));
        foreach (var id in Layout.Columns)
        {
            var definition = PlaylistColumns.Get(id);
            var menu = new ContextMenu();
            menu.Opened += (_, _) => PopulateMenu(menu);
            var header = new Style(typeof(DataGridColumnHeader), Tracks.ColumnHeaderStyle);
            header.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("CardBackgroundFillColorDefaultBrush")));
            header.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextFillColorPrimaryBrush")));
            header.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("DividerStrokeColorDefaultBrush")));
            header.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0,0,1,1)));
            header.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0)));
            header.Resources.Add("ControlCornerRadius", new CornerRadius(0));
            header.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            header.Setters.Add(new Setter(FrameworkElement.HeightProperty, double.NaN));
            header.Setters.Add(new Setter(FrameworkElement.ContextMenuProperty, menu));
            Tracks.Columns.Add(new DataGridTextColumn
            {
                Header = ColumnHeading(id), HeaderStyle = header, SortMemberPath = id.ToString(),
                Binding = new Binding($"[{id}]") { Mode = BindingMode.OneWay },
                ElementStyle = text, Width = Layout.ColumnWidths[id], MinWidth = definition.MinimumWidth,
                CanUserReorder = !definition.IsFixed
            });
        }
        Tracks.FrozenColumnCount = 2;
        UpdateFilterButtons();
    }

    StackPanel ColumnHeading(PlaylistColumn id)
    {
        var title = Names[(int)id];
        var label = new TextBlock { Text = title, ToolTip = title, TextTrimming = TextTrimming.CharacterEllipsis };
        label.ToolTipOpening += (_, e) => e.Handled = !IsClipped(label);
        var input = new TextBox
        {
            Text = Layout.Filters.GetValueOrDefault(id, ""),
            Margin = new Thickness(0,4,0,2), Padding = new Thickness(3,2,3,2),
            MinWidth = 0, FontWeight = FontWeights.Normal, ToolTip = L.Get("Filter") + " " + title,
            Visibility = Layout.ShowFilters ? Visibility.Visible : Visibility.Collapsed
        };
        System.Windows.Automation.AutomationProperties.SetName(input, L.Get("Filter") + " " + title);
        input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            input.Clear();
            e.Handled = true;
        };
        input.TextChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text)) Layout.Filters.Remove(id);
            else Layout.Filters[id] = input.Text;
            UpdateFilterButtons();
            RefreshList();
        };
        FilterFields[id] = input;
        return new StackPanel { Children = { label, input } };
    }

    void UpdateFilterButtons()
    {
        ToggleFilters.Visibility = ClearFilters.Visibility = Layout.ShowFilterButton ? Visibility.Visible : Visibility.Collapsed;
        var count = Layout.Filters.Count;
        var title = Layout.ShowFilters ? L.Get("HideFilters") : L.Get("ShowFilters");
        ToggleFilters.Header = count == 0 ? title : $"{title} ({count})";
        ClearFilters.IsEnabled = count > 0;
    }

    void ToggleColumnFilters(object sender, RoutedEventArgs e)
    {
        Layout.ShowFilters = !Layout.ShowFilters;
        foreach (var box in FilterFields.Values)
            box.Visibility = Layout.ShowFilters ? Visibility.Visible : Visibility.Collapsed;
        UpdateFilterButtons();
    }

    void ClearColumnFilters(object sender, RoutedEventArgs e)
    {
        foreach (var box in FilterFields.Values) box.Clear();
    }

    static bool IsClipped(TextBlock text)
    {
        if (string.IsNullOrEmpty(text.Text)) return false;
        var line = new FormattedText(text.Text, CultureInfo.CurrentCulture, text.FlowDirection,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
            text.FontSize, text.Foreground, VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return line.Width + text.Padding.Left + text.Padding.Right > text.ActualWidth;
    }

    IEnumerable<PlaylistColumn> ColumnChoices() =>
        Layout.Columns.Concat(PlaylistColumns.All.Select(c => c.Column)).Distinct();

    void PopulateMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        foreach (var id in ColumnChoices())
        {
            var item = new MenuItem { Header = Names[(int)id], IsCheckable = true,
                IsChecked = Layout.Columns.Contains(id), IsEnabled = PlaylistColumns.IsOptional(id) };
            ExplainFixedColumn(item);
            item.Click += (_, _) =>
            {
                CaptureColumns();
                if (item.IsChecked) Layout.Columns.Add(id);
                else Layout.Columns.Remove(id);
                Layout.EnsureValid();
                BuildColumns();
                RefreshList();
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var reset = new MenuItem { Header = L.Get("ResetColumns") };
        reset.Click += (_, _) =>
        {
            appearance.Layout = Theme.Appearance.DefaultColumns();
            HidePlayed.IsChecked = false;
            BuildColumns();
            ApplyOrder();
            ChangedQueue();
            RefreshList();
        };
        menu.Items.Add(reset);
        var filter = new MenuItem { Header = L.Get("FilterButton"), IsCheckable = true, IsChecked = Layout.ShowFilterButton };
        filter.Click += (_, _) =>
        {
            CaptureColumns();
            Layout.ShowFilterButton = filter.IsChecked;
            Layout.EnsureValid();
            BuildColumns();
            RefreshList();
        };
        menu.Items.Add(filter);
    }

    void ShowColumns(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom };
        PopulateMenu(menu);
        menu.Closed += (_, _) => Tracks.Focus();
        menu.IsOpen = true;
    }

    void SortTracks(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var column = Id(e.Column);
        Layout.SortDirection = Layout.SortColumn == column && Layout.SortDirection == PlaylistSortDirection.Ascending
            ? PlaylistSortDirection.Descending : PlaylistSortDirection.Ascending;
        Layout.SortColumn = column;
        ApplyOrder();
        ChangedQueue();
        RefreshList();
    }

    void ApplyOrder()
    {
        var comparer = new PlaylistSorter(Layout.SortColumn, Layout.SortDirection);
        queue.ReorderTracks(queue.VisibleTracks.OrderBy(t => rows[t].Metadata, comparer));
        foreach (var col in Tracks.Columns)
            col.SortDirection = Id(col) != Layout.SortColumn ? null :
                Layout.SortDirection == PlaylistSortDirection.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending;
    }

    void ExplainFixedColumn(Control item)
    {
        if (item.IsEnabled) return;
        var template = (DataTemplate)FindResource("FixedColumnTemplate");
        if (item is MenuItem menu) menu.HeaderTemplate = template;
        if (item is CheckBox check) check.ContentTemplate = template;
        item.ToolTip = L.Get("FixedColumn");
        ToolTipService.SetShowOnDisabled(item, true);
    }

    internal static string PlayerTitle(TrackMetadata? metadata)
    {
        var player = L.Get("Player");
        if (metadata == null) return player;
        var artist = metadata.Artist.Trim();
        var title = metadata.TitleFromFileName ? "" : metadata.Title.Trim();
        var name = (artist, title) switch
        {
            ("", "") => metadata.FileName,
            ("", _) => title,
            (_, "") => artist,
            _ => $"{artist} - {title}"
        };
        return $"{player} - {name}";
    }

    TrackRow? CurrentRow() =>
        playback.CurrentTrack is {} active && rows.TryGetValue(active, out var current) ? current :
        queue.Current is {} restored ? rows.GetValueOrDefault(restored) : null;

    void RefreshList()
    {
        var query = Search.Text.Trim();
        var all = queue.VisibleTracks;
        var list = all.Select(t => rows[t]).Where(row =>
            (!Layout.HidePlayed || row.Track == queue.Current || !queue.IsCompleted(row.Track)) &&
            (Layout.Filters.Count == 0 || PlaylistFilter.Matches(row.GetDisplayText, Layout.Filters)) &&
            (query.Length == 0 || Layout.Columns.Any(id => row[id].Contains(query, StringComparison.OrdinalIgnoreCase)))).ToList();
        Tracks.ItemsSource = list;
        CountLabel.Text = string.Format(L.Get("Count"), list.Count, all.Count);
        var current = CurrentRow();
        Tracks.SelectedItem = current;
        PlayerPane.Title = PlayerTitle(current?.Metadata);
        if (Tracks.SelectedItem is TrackRow selected &&
            Tracks.ItemContainerGenerator.ContainerFromItem(selected) is DataGridRow visual)
            StyleRow(visual);
    }

    void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (Tracks != null) RefreshList();
    }

    void RowClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject hit ||
            ItemsControl.ContainerFromElement(Tracks, hit) is not DataGridRow { Item: TrackRow row }) return;
        if (row.Track == playback.CurrentTrack && playback.IsPlaying) return;
        StartTrack(() => playback.SelectAndPlay(row.Track, settings.RemovePlayedTracks));
    }
}
