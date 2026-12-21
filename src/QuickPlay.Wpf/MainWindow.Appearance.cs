using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using QuickPlay.Desktop.Theme;
using QuickPlay.Core;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    void ApplyPlaybackSettings()
    {
        settings.AuditionStartPosition = TimeSpan.FromSeconds(appearance.StartSeconds);
        settings.PlayedThresholdSeconds = appearance.PlayedSeconds;
        settings.ContinuePlay = appearance.ContinuePlay;
        settings.Shortcuts = appearance.Shortcuts;
        settings.ShortSeekSeconds = appearance.ShortSeek;
        settings.LongSeekSeconds = appearance.LongSeek;
        settings.DjMode = appearance.DjMode;
        settings.ContinuePlayStartPosition = TimeSpan.FromSeconds(appearance.DjStart);
        settings.AdvanceBeforeTrackEnd = TimeSpan.FromSeconds(appearance.Advance);
        if (Continuous != null)
        {
            Continuous.IsChecked = settings.ContinuePlay;
            Dj.IsChecked = settings.DjMode;
            Dj.IsEnabled = settings.ContinuePlay;
        }
        settings.RemovePlayedTracks = appearance.RemovePlayed;
    }

    [DllImport("user32.dll")]
    static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll")]
    static extern int SetWindowLongW(nint hwnd, int index, int value);

    static Label FieldLabel(string title, Control target, bool section = false)
    {
        var label = new Label
        {
            Content = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap },
            Target = target, VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            FontWeight = section ? FontWeights.SemiBold : FontWeights.Normal,
            Margin = section ? new Thickness(0,14,0,6) : new Thickness(0,3,8,3),
            Padding = new Thickness(0)
        };
        label.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
        System.Windows.Automation.AutomationProperties.SetName(target, title);
        return label;
    }

    void ShowSettings(object sender, RoutedEventArgs e)
    {
        CaptureColumns();
        var original = (theme.Mode, theme.Accent);
        var panel = new StackPanel();
        var root = new DockPanel { Margin = new Thickness(20) };
        var dialog = new Window
        {
            Owner = this, Title = L.Get("Settings"), Content = root, Width = 760, Height = 560,
            MinWidth = 560, MinHeight = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false
        };
        dialog.SourceInitialized += (_, _) =>
        {
            theme.ApplyWindow(dialog);
            FitWorkArea(dialog);
            // Windows displays the two caption buttons as a pair. Keep the resize border.
            const int style = -16, minimizeBox = 0x20000, maximizeBox = 0x10000;
            var handle = new System.Windows.Interop.WindowInteropHelper(dialog).Handle;
            SetWindowLongW(handle, style, GetWindowLongW(handle, style) & ~(minimizeBox | maximizeBox));
        };
        panel.Children.Add(new TextBlock { Text = L.Get("Theme"), FontWeight = FontWeights.SemiBold });
        foreach (var (mode, name) in new[] { (QuickPlay.Desktop.Theme.ThemeMode.Light,L.Get("Light")), (QuickPlay.Desktop.Theme.ThemeMode.Dark,L.Get("Dark")), (QuickPlay.Desktop.Theme.ThemeMode.System,L.Get("System")) })
        {
            var radio = new RadioButton { Content = name, GroupName = "Theme", IsChecked = theme.Mode == mode, Margin = new Thickness(0,5,0,0) };
            radio.Checked += (_, _) => theme.Apply(mode, theme.Accent);
            panel.Children.Add(radio);
        }
        var colors = new ComboBox
        {
            ItemsSource = ThemeService.Accents, SelectedValuePath = nameof(AccentChoice.Value),
            SelectedValue = theme.Accent, ItemTemplate = (DataTemplate)FindResource("AccentTemplate"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        TextSearch.SetTextPath(colors, nameof(AccentChoice.Name));
        colors.SelectionChanged += (_, _) =>
        {
            if (colors.SelectedItem is AccentChoice accent) theme.Apply(theme.Mode, accent.Value);
        };
        panel.Children.Add(FieldLabel(L.Get("Accent"), colors, true));
        panel.Children.Add(colors);
        string[] languages = ["sv", "en", "es"];
        var language = new ComboBox { ItemsSource = new[] { "Svenska", "English", "Español" },
            SelectedIndex = Array.IndexOf(languages, appearance.Language) };
        panel.Children.Add(FieldLabel(L.Get("Language"), language, true));
        panel.Children.Add(new Border { Child = language });
        panel.Children.Add(new TextBlock { Text = L.Get("RestartLanguage"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,4,0,0) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,20,0,0) };
        var save = new Wpf.Ui.Controls.Button { Content = L.Get("Save"), Appearance = Wpf.Ui.Controls.ControlAppearance.Primary, IsDefault = true };
        save.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(save);
        buttons.Children.Add(new Wpf.Ui.Controls.Button { Content = L.Get("Cancel"), IsCancel = true, Margin = new Thickness(8,0,0,0) });
        DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Bottom);
        root.Children.Add(buttons);
        var categories = new Wpf.Ui.Controls.ListView
        {
            Width = 190, Margin = new Thickness(0,0,20,0),
            ItemsSource = new[] { L.Get("Appearance"), L.Get("Playback"), L.Get("Columns"), L.Get("Keyboard") },
            SelectionMode = SelectionMode.Single
        };
        System.Windows.Automation.AutomationProperties.SetName(categories, L.Get("Categories"));
        root.Children.Add(categories);
        var page = new DockPanel();
        var heading = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,2,0,16) };
        DockPanel.SetDock(heading, System.Windows.Controls.Dock.Top);
        page.Children.Add(heading);
        var body = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        body.ScrollChanged += (_, e) =>
        {
            if (e.OriginalSource == body && body.Content is StackPanel content)
                content.Margin = body.ComputedVerticalScrollBarVisibility == Visibility.Visible
                    ? new Thickness(0,0,18,0) : new Thickness(0);
        };
        page.Children.Add(body);
        root.Children.Add(page);

        var playbackPage = new StackPanel();
        TextBox Seconds(string title, double value)
        {
            var input = new TextBox { Text = value.ToString(), Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
            var label = FieldLabel(title, input);
            label.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(IsEnabled)) { Source = input });
            playbackPage.Children.Add(label);
            playbackPage.Children.Add(input);
            return input;
        }
        var start = Seconds(L.Get("Start"), appearance.StartSeconds);
        var threshold = Seconds(L.Get("Threshold"), appearance.PlayedSeconds);
        static TextBlock Option(string key) => new() { Text = L.Get(key), TextWrapping = TextWrapping.Wrap };
        var continuous = new CheckBox { Content = Option("Continue"), HorizontalContentAlignment = HorizontalAlignment.Stretch, IsChecked = appearance.ContinuePlay, Margin = new Thickness(0,16,0,8) };
        var remove = new CheckBox { Content = Option("RemovePlayed"), HorizontalContentAlignment = HorizontalAlignment.Stretch, IsChecked = appearance.RemovePlayed };
        playbackPage.Children.Add(continuous);
        playbackPage.Children.Add(remove);
        var dj = new CheckBox { Content = Option("Dj"), HorizontalContentAlignment = HorizontalAlignment.Stretch, IsChecked = appearance.DjMode };
        playbackPage.Children.Add(dj);
        var djStart = Seconds(L.Get("DjStart"), appearance.DjStart);
        var advance = Seconds(L.Get("Advance"), appearance.Advance);
        var shortSeek = Seconds(L.Get("Short"), appearance.ShortSeek);
        var longSeek = Seconds(L.Get("Long"), appearance.LongSeek);
        void EnableDj()
        {
            dj.IsEnabled = continuous.IsChecked == true;
            djStart.IsEnabled = advance.IsEnabled = dj.IsEnabled && dj.IsChecked == true;
        }
        continuous.Click += (_, _) => EnableDj();
        dj.Click += (_, _) => EnableDj();
        EnableDj();
        var inputs = playbackPage.Children.OfType<TextBox>().ToList();
        foreach (var input in inputs)
            input.TextChanged += (_, _) => save.IsEnabled = inputs.All(box =>
                double.TryParse(box.Text, System.Globalization.NumberStyles.Float, null, out double value) &&
                value is >= 0 and <= 922337203685 && (value > 0 || (box != shortSeek && box != longSeek)));
        var shortcuts = new Dictionary<ApplicationCommand, ShortcutGesture>(settings.Shortcuts);
        var keyboard = KeyboardPage(dialog, shortcuts);

        var columns = new StackPanel();
        var choices = new Dictionary<PlaylistColumn,CheckBox>();
        foreach (var id in ColumnChoices())
        {
            var check = new CheckBox { Content = Names[(int)id], IsChecked = Layout.Columns.Contains(id),
                IsEnabled = PlaylistColumns.IsOptional(id), Margin = new Thickness(0,3,0,3) };
            ExplainFixedColumn(check);
            choices.Add(id, check);
            columns.Children.Add(check);
        }
        categories.SelectionChanged += (_, args) =>
        {
            heading.Text = categories.SelectedItem as string;
            body.Content = categories.SelectedIndex switch { 1 => playbackPage, 2 => columns, 3 => keyboard, _ => panel };
            body.ScrollToTop();
        };
        categories.SelectedIndex = 0;
        if (dialog.ShowDialog() != true)
        {
            theme.Apply(original.Mode, original.Accent);
            return;
        }
        appearance.Language = languages[language.SelectedIndex];
        appearance.Shortcuts = shortcuts;
        appearance.ShortSeek = double.Parse(shortSeek.Text);
        appearance.LongSeek = double.Parse(longSeek.Text);
        appearance.DjMode = dj.IsChecked == true;
        appearance.DjStart = double.Parse(djStart.Text);
        appearance.Advance = double.Parse(advance.Text);
        appearance.StartSeconds = double.Parse(start.Text);
        appearance.PlayedSeconds = double.Parse(threshold.Text);
        appearance.ContinuePlay = continuous.IsChecked == true;
        appearance.RemovePlayed = remove.IsChecked == true;
        ApplyPlaybackSettings();
        var selected = choices.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToList();
        if (!Layout.Columns.SequenceEqual(selected))
        {
            Layout.Columns = selected;
            Layout.EnsureValid();
            BuildColumns();
            RefreshList();
        }
        try { appearance.Save(profile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show(this, ex.Message, L.Get("SaveError")); }
    }
}
