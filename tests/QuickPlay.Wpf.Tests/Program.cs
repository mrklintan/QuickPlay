using System.IO;
using AvalonDock.Layout;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QuickPlay.Audio;
using QuickPlay.Core;
using QuickPlay.Desktop;
using QuickPlay.Desktop.Theme;
using QuickPlay.Desktop.Player;
using QuickPlay.Waveform;
using Mode = QuickPlay.Desktop.Theme.ThemeMode;

internal static partial class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int GetWindowLongW(nint hwnd, int index);

    [STAThread]
    static int Main(string[] args)
    {
        var temp = Directory.CreateTempSubdirectory("QuickPlayWpf-");
        try
        {
            var app = new App(launchPlayer: false);
            app.InitializeComponent();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            if (args is ["--wave", var outputPath])
            {
                CheckWaveShape();
                var sample = new WaveView { Playhead = .493 };
                sample.SetData(new TestAnalyzer().AnalyzeAsync("", MainWindow.DetailedPeaks).GetAwaiter().GetResult());
                var panel = new Border { Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(28, 28, 28)), Child = sample };
                panel.Measure(new Size(1900, 164));
                panel.Arrange(new Rect(0, 0, 1900, 164));
                panel.Measure(new Size(990, 164));
                panel.Arrange(new Rect(0, 0, 990, 164));
                var bitmap = new RenderTargetBitmap(990, 164, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(panel);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(outputPath);
                png.Save(stream);
                return 0;
            }
            if (args is ["--verify-restart", var path])
            {
                var reopened = new MainWindow(path, new TestAudio(), new TestAnalyzer())
                    { ShowActivated = false, ShowInTaskbar = false, Left = -16000, Top = -16000 };
                reopened.Show();
                Pump();
                Check(reopened.SearchPane.IsSelected && reopened.ListPane.IsFloating && reopened.Search.IsVisible &&
                    reopened.FilterFields[PlaylistColumn.Genre].Text == "Eurodance" &&
                    reopened.Tracks.Columns[2].SortMemberPath == "Key" &&
                    Math.Abs(reopened.Tracks.Columns[3].ActualWidth - 196) < 2, "fresh process restores docking, filters and column layout");
                reopened.Close();
                return 0;
            }
            var profile = Path.Combine(temp.FullName, "settings.json");
            CheckWaveShape();
            CheckRestart(Path.Combine(temp.FullName, "layout.json"));
            if (args.Contains("--layout")) return 0;
            var audio = new TestAudio();
            var view = new MainWindow(profile, audio, new TestAnalyzer())
            {
                ShowInTaskbar = false, ShowActivated = false, Left = -16000, Top = -16000
            };
            view.Show();
            Pump();
            Check(view.Transport.Opacity == .55 && !view.PlayButton.IsEnabled, "empty queue and dimmed controls");
            Check(view.PlayerPane.Title == "Spelare", "empty player has no placeholder");
            var tags = TrackMetadata.FromFileName("Song.mp3");
            Check(MainWindow.PlayerTitle(tags) == "Spelare - Song.mp3" &&
                MainWindow.PlayerTitle(tags with { Artist = "Band" }) == "Spelare - Band" &&
                MainWindow.PlayerTitle(tags with { TitleFromFileName = false }) == "Spelare - Song" &&
                MainWindow.PlayerTitle(tags with { Artist = "Band", Title = "Hit", TitleFromFileName = false }) == "Spelare - Band - Hit",
                "player caption handles both tags, either tag and file name");
            string[] names = ["After Hours", "City Lights", "Echoes (Club Mix)"];
            foreach (var name in names) File.WriteAllBytes(Path.Combine(temp.FullName, name + ".wav"), []);
            var task = view.OpenAsync(temp.FullName);
            var timeout = DateTime.UtcNow.AddSeconds(15);
            while (!task.IsCompleted && DateTime.UtcNow < timeout) Pump();
            Check(task.IsCompleted, "folder loaded within timeout");
            task.GetAwaiter().GetResult();
            Pump();
            Check(view.Tracks.Items.Count == 3 && audio.IsPlaying && audio.Position.TotalSeconds == 60, "audition from 01:00");
            Check(view.Wave.Peaks.Length == 300 && view.Transport.Opacity == 1, "waveform and enabled controls");
            var cell = view.Tracks.Columns[1].GetCellContent(view.Tracks.Items[0]) as TextBlock;
            Check(cell?.Text == names[0], "title binding");
            void ClickTrack(string name)
            {
                var row = view.Tracks.Items.Cast<TrackRow>().Single(r => r.Metadata.Title == name);
                view.Tracks.ScrollIntoView(row);
                view.Tracks.UpdateLayout();
                var target = view.Tracks.Columns[1].GetCellContent(row) ?? throw new Exception($"Missing cell for {name}");
                view.Tracks.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent, Source = target
                });
                Pump();
            }
            audio.Seek(TimeSpan.FromSeconds(93));
            ClickTrack(names[0]);
            Check(audio.IsPlaying && audio.Position.TotalSeconds == 93, "clicking playing row preserves position");
            view.ToggleFilters.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            var title = view.FilterFields[PlaylistColumn.Title];
            Check(title.IsVisible && title.ActualHeight > 15, "column filter input visible");
            title.Text = "ECHOES";
            view.FilterFields[PlaylistColumn.Genre].Text = "pop";
            Check(view.Tracks.Items.Count == 0 && audio.IsPlaying, "combine filters without interrupting playback");
            view.FilterFields[PlaylistColumn.Genre].Clear();
            view.ToggleFilters.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(view.Tracks.Items.Count == 1 && !title.IsVisible && view.ClearFilters.IsEnabled, "collapsed filter remains active");
            view.ClearFilters.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(view.Tracks.Items.Count == 3 && !view.ClearFilters.IsEnabled, "clear collapsed filters");
            view.PlayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!audio.IsPlaying, "pause");
            view.Search.Text = "echoes";
            Check(view.Tracks.Items.Count == 1, "filter visible rows");
            view.Search.Clear();
            foreach (var mode in new[] { Mode.System, Mode.Light, Mode.Dark })
            foreach (var accent in ThemeService.Accents)
            {
                view.Themes.Apply(mode, accent.Value);
                Pump();
                if (view.Themes.Mode != mode || view.Themes.Accent != accent.Value || audio.IsPlaying)
                    throw new Exception("Theme or playback changed unexpectedly");
            }
            Check(true, "21 theme and accent combinations");
            foreach (var mode in new[] { Mode.Light, Mode.Dark })
            {
                view.Themes.Apply(mode, "#0078D4");
                Pump();
                if (args.Length == 0) continue;
                var image = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(view);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var output = File.Create(Path.ChangeExtension(args[0], mode + ".png"));
                encoder.Save(output);
            }
            var next = (Fluent.Button)view.Transport.Items[2];
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(audio.IsPlaying && view.PlayerPane.Title == $"Spelare - {names[1]}.wav", "next track");
            Pump();
            ClickTrack(names[2]);
            Check(audio.IsPlaying && view.PlayerPane.Title == $"Spelare - {names[2]}.wav", "clicking another row starts that track");
            var m3u = Path.Combine(temp.FullName, "Åäö & #.m3u8");
            File.WriteAllLines(m3u, ["#EXTM3U", names[2]+".wav", names[0]+".wav"]);
            var load = view.OpenAsync(m3u);
            while (!load.IsCompleted && DateTime.UtcNow < timeout.AddSeconds(25)) Pump();
            Check(load.IsCompletedSuccessfully && view.PlayerPane.Title == $"Spelare - {names[2]}.wav" && view.Tracks.Items.Count == 2, "relative M3U8 paths");
            Pump();
            var column = view.Tracks.Columns[2];
            var menu = column.HeaderStyle.Setters.OfType<Setter>()
                .Single(s => s.Property == FrameworkElement.ContextMenuProperty).Value as ContextMenu;
            menu!.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
            Check(menu.Items.OfType<MenuItem>().Take(3).Select(item => item.Header)
                .SequenceEqual(new[] { "Artist", "Titel", "Genre" }), "column menu follows playlist order");
            var album = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header,"Album"));
            album.IsChecked = true;
            album.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            Check(view.Tracks.Columns.Count == 8 && audio.IsPlaying, "column menu preserves playback");
            CheckDocking(view, audio);
            CheckSettings(view, args.FirstOrDefault());
            view.Close();
            var saved = Appearance.Load(profile);
            Check(saved.Theme == Mode.Dark && saved.Accent == "#0078D4" && saved.Layout.Columns.Count == 8, "isolated profile saved");
            if (args.Contains("--bass")) CheckBass(temp.FullName);
            CheckLargeList(temp.FullName, profile);
            CheckMigration(temp.FullName);
            CheckBassPrompt(temp.FullName);
            CheckProtocol();
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { temp.Delete(true); }
    }

    static void CheckLargeList(string root, string profile)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "large")).FullName;
        for (int i = 0; i < 600; i++) File.WriteAllBytes(Path.Combine(folder, $"Song {i:000}.wav"), []);
        var view = new MainWindow(profile, new TestAudio(), new TestAnalyzer())
            { ShowActivated = false, ShowInTaskbar = false, Left = -16000, Top = -16000, Width = 820 };
        view.Show();
        var load = view.OpenAsync(folder);
        var end = DateTime.UtcNow.AddSeconds(25);
        while (!load.IsCompleted && DateTime.UtcNow < end) Pump();
        Pump();
        Check(load.IsCompletedSuccessfully && view.Tracks.Items.Count == 600, "large queue");
        var last = view.Tracks.Items[599];
        view.Tracks.ScrollIntoView(last, view.Tracks.Columns.Last());
        Pump();
        Check(view.Tracks.ItemContainerGenerator.ContainerFromItem(last) is DataGridRow &&
            view.Tracks.Columns.Last().GetCellContent(last) != null, "horizontal scroll and recycled rows");
        view.FilterFields[PlaylistColumn.Title].Text = "Song 59";
        Check(view.Tracks.Items.Count == 10 && view.PlayerPane.Title == "Spelare - Song 000.wav", "filter retains active track");
        view.Close();
    }

    static void CheckRestart(string profile)
    {
        MainWindow Open()
        {
            var window = new MainWindow(profile, new TestAudio(), new TestAnalyzer())
                { ShowActivated = false, ShowInTaskbar = false, Left = -16000, Top = -16000 };
            window.Show();
            Pump();
            return window;
        }
        static Window FloatWindow(LayoutAnchorable panel) =>
            Application.Current.Windows.OfType<AvalonDock.Controls.LayoutAnchorableFloatingWindowControl>()
                .Single(w => w.IsVisible && w.Model.Descendents().Contains(panel));
        var view = Open();
        Check(view.PlayerPane.Parent == view.SearchPane.Parent && view.PlayerPane.IsSelected &&
            view.PlayButton.IsVisible && view.Tracks.IsVisible, "player and search share top pane");
        view.SearchPane.IsSelected = true;
        view.FilterFields[PlaylistColumn.Genre].Text = "Eurodance";
        view.Tracks.Columns[2].DisplayIndex = 3;
        view.Tracks.Columns[2].Width = 196;
        view.ListPane.Float();
        Pump();
        var list = FloatWindow(view.ListPane);
        list.Left = 80; list.Top = 94; list.Width = 680; list.Height = 390;
        Pump();
        var expected = list.RestoreBounds;
        view.Close();
        Pump();
        using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!)
        {
            ArgumentList = { "--verify-restart", profile }, UseShellExecute = false, CreateNoWindow = true
        })!;
        Check(child.WaitForExit(20000) && child.ExitCode == 0, "restart in separate WPF process");
        view = Open();
        Check(view.SearchPane.IsSelected && view.Search.IsVisible, "selected search tab restored");
        Check(view.FilterFields[PlaylistColumn.Genre].Text == "Eurodance", "filter survives restart");
        var restored = FloatWindow(view.ListPane).RestoreBounds;
        Console.WriteLine($"Bounds {expected} -> {restored}");
        Check(Math.Abs(expected.X-restored.X) < 3 && Math.Abs(expected.Y-restored.Y) < 3 &&
            Math.Abs(expected.Width-restored.Width) < 3 && Math.Abs(expected.Height-restored.Height) < 3,
            "floating playlist bounds restored");
        view.SearchPane.Float();
        Pump();
        var search = FloatWindow(view.SearchPane);
        search.Left = 114; search.Top = 158; search.Width = 485; search.Height = 205;
        Pump();
        var searchBounds = search.RestoreBounds;
        view.Close();
        Pump();
        view = Open();
        var newSearch = FloatWindow(view.SearchPane).RestoreBounds;
        var newList = FloatWindow(view.ListPane).RestoreBounds;
        Check(Math.Abs(newSearch.X-searchBounds.X) < 3 && Math.Abs(newSearch.Y-searchBounds.Y) < 3 &&
            Math.Abs(newSearch.Width-searchBounds.Width) < 3 && Math.Abs(newSearch.Height-searchBounds.Height) < 3 &&
            Math.Abs(newList.X-expected.X) < 3 && Math.Abs(newList.Y-expected.Y) < 3 && view.PlayButton.IsVisible,
            "independent floating search and playlist positions survive restart");
        view.RestorePanels.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();
        view.Close();
        Pump();
        view = Open();
        Check(view.PlayerPane.IsSelected && view.PlayerPane.Parent == view.SearchPane.Parent &&
            view.Dock.Layout.FloatingWindows.Count == 0 && view.Tracks.IsVisible, "reset persists across restart");
        view.Close();
        var damaged = Appearance.Load(profile);
        damaged.WpfDockLayout = "<broken";
        damaged.StartSeconds = 43;
        damaged.Save(profile);
        view = Open();
        Check(view.PlayerPane.IsSelected && view.Tracks.IsVisible, "bad layout falls back to default");
        view.Close();
        Check(Appearance.Load(profile).StartSeconds == 43, "other preferences survive bad layout");
    }

    static void CheckButtonContrast(Window dialog, Button button)
    {
        // Sample inside the rendered button, away from the border and focus ring.
        // Button.Foreground alone misses a TextBlock style overriding the template.
        var bitmap = new RenderTargetBitmap((int)dialog.ActualWidth, (int)dialog.ActualHeight, 96, 96,
            System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(dialog);
        var origin = button.TranslatePoint(new Point(), dialog);
        int width = (int)button.ActualWidth - 12, height = (int)button.ActualHeight - 12;
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(new Int32Rect((int)origin.X + 6, (int)origin.Y + 6, width, height), pixels, width * 4, 0);
        static double Linear(byte value)
        {
            double v = value / 255d;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }
        double Luminance(int i) => .2126 * Linear(pixels[i+2]) + .7152 * Linear(pixels[i+1]) + .0722 * Linear(pixels[i]);
        var background = Luminance(0);
        var ink = Enumerable.Range(0, width * height).Select(i => Luminance(i * 4))
            .MaxBy(l => Math.Abs(l - background));
        var ratio = (Math.Max(ink, background) + .05) / (Math.Min(ink, background) + .05);
        if (ratio < (button.IsEnabled ? 4.5 : 1.5))
            throw new Exception($"Low contrast {button.Content}: {ratio:F2}, background {background:F2}, text {ink:F2}");
    }

    static void CheckSettings(MainWindow view, string? output)
    {
        foreach (var save in new[]{ false, true })
        {
            view.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                var dialog = view.OwnedWindows.OfType<Window>().Single(w => w.Title == "Inställningar");
                var style = GetWindowLongW(new System.Windows.Interop.WindowInteropHelper(dialog).Handle, -16);
                Check((style & 0x70000) == 0x40000, "settings has resize border without minimize or maximize");
                var root = (DockPanel)dialog.Content;
                var categories = root.Children.OfType<ListView>().Single();
                var body = ((DockPanel)root.Children[2]).Children.OfType<ScrollViewer>().Single();
                var appearance = (StackPanel)body.Content;
                var colors = appearance.Children.OfType<ComboBox>().Single();
                var radios = appearance.Children.OfType<RadioButton>().ToArray();
                if (!save)
                {
                    var buttons = ((StackPanel)root.Children[0]).Children.OfType<Button>().ToList();
                    Check(buttons.Count == 2, "settings action buttons");
                    foreach (var mode in new[] { Mode.Dark, Mode.Light, Mode.System })
                    foreach (var accent in ThemeService.Accents)
                    {
                        radios[mode switch { Mode.Light => 0, Mode.Dark => 1, _ => 2 }].IsChecked = true;
                        colors.SelectedValue = accent.Value;
                        Pump();
                        if (view.Themes.Mode != mode || view.Themes.Accent != accent.Value)
                            throw new Exception($"Theme selection failed for {mode} {accent.Name}");
                        if (output != null && accent.Value == "")
                        {
                            var bitmap = new RenderTargetBitmap((int)dialog.ActualWidth, (int)dialog.ActualHeight, 96, 96,
                                System.Windows.Media.PixelFormats.Pbgra32);
                            bitmap.Render(dialog);
                            var png = new PngBitmapEncoder();
                            png.Frames.Add(BitmapFrame.Create(bitmap));
                            using var file = File.Create(Path.ChangeExtension(output, $"settings.{mode}.png"));
                            png.Save(file);
                        }
                        foreach (var button in buttons) CheckButtonContrast(dialog, button);
                        buttons[0].IsEnabled = false;
                        Pump();
                        CheckButtonContrast(dialog, buttons[0]);
                        buttons[0].IsEnabled = true;
                    }
                    Check(true, "rendered button contrast in 21 combinations including disabled Save");
                }
                Check(categories.SelectedItem as string == "Utseende" && appearance.Children.OfType<ComboBox>().Single().Items.Count == 7,
                    "settings opens with appearance and accent");
                appearance.Children.OfType<RadioButton>().First().IsChecked = true;
                Check(view.Themes.Mode == Mode.Light, "live theme change");
                categories.SelectedIndex = 1;
                ((StackPanel)body.Content).Children.OfType<TextBox>().First().Text = "35";
                categories.SelectedIndex = 2;
                Check(((StackPanel)body.Content).Children.OfType<CheckBox>().Count() == 16, "settings lists columns");
                dialog.DialogResult = save;
            });
            view.SettingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(view.Themes.Mode == (save ? Mode.Light : Mode.Dark), "settings save or cancel");
        }
        view.Themes.Apply(Mode.Dark, "#0078D4");
    }

    static void CheckDocking(MainWindow view, TestAudio audio)
    {
        void Click(Fluent.Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            var until = DateTime.UtcNow.AddSeconds(2);
            while (DateTime.UtcNow < until &&
                (!view.Tracks.IsVisible ||
                 Application.Current.Windows.OfType<Window>().Count(w => w.IsVisible) != 1 + view.Dock.Layout.FloatingWindows.Count))
            {
                Thread.Sleep(10);
                Pump();
            }
        }
        bool Detached(FrameworkElement element) => element.IsVisible &&
            PresentationSource.FromVisual(element) is {} source && source != PresentationSource.FromVisual(view) &&
            Application.Current.Windows.OfType<Window>().Any(w => w.IsVisible && w != view);
        bool DefaultLayout() => view.PlayerPane.Parent is LayoutAnchorablePane &&
            view.ListPane.Parent is LayoutAnchorablePane && view.SearchPane.Parent is LayoutAnchorablePane &&
            !view.SearchPane.IsFloating && !view.PlayerPane.IsFloating &&
            !view.ListPane.IsFloating && view.Dock.Layout.FloatingWindows.Count == 0;
        Check(view.Title == "Quickplay" && view.Search.PlaceholderText == "Sök", "title and search");
        view.SearchPane.IsSelected = true; Pump(); PanelMenu(view.SearchPane, "Frigör");
        Check(view.SearchPane.IsFloating && Detached(view.Search), "floating search");
        view.Search.Text = "Echoes";
        Check(view.Tracks.Items.Count == 1, "search filters across windows");
        Click(view.FloatSearch);
        Check(DefaultLayout() && view.Search.Text == "Echoes", "dock search with text intact");
        view.Search.Clear();
        Click(view.FloatPlayer);
        Check(view.PlayerPane.IsFloating && Detached(view.PlayButton),
            "player in separate window");
        var floating = Application.Current.Windows.OfType<AvalonDock.Controls.LayoutAnchorableFloatingWindowControl>()
            .Single(w => w.IsVisible);
        var originalMode = view.Themes.Mode;
        foreach (var mode in new[] { Mode.Light, Mode.Dark })
        {
            view.Themes.Apply(mode, view.Themes.Accent);
            view.PlayerPane.IsActive = true;
            Pump();
            foreach (var name in new[] { "PART_ImgPinMenu", "PART_ImgPinMaximize", "PART_ImgPinRestore" })
            {
                var icon = (System.Windows.Shapes.Path)floating.Template.FindName(name, floating);
                Check(icon.Fill is System.Windows.Media.SolidColorBrush brush &&
                    brush.Color.Equals(floating.FindResource("TextFillColorPrimary")), $"{mode} floating {name}");
            }
        }
        view.Themes.Apply(originalMode, view.Themes.Accent);
        Pump();
        Click(view.FloatPlayer);
        Check(DefaultLayout(), "dock player");
        void PanelMenu(LayoutAnchorable panel, string title)
        {
            static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
            {
                for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); ++i)
                {
                    var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                    yield return child;
                    foreach (var nested in Descendants(child)) yield return nested;
                }
            }
            var owner = PresentationSource.FromVisual((FrameworkElement)panel.Content)!.RootVisual;
            var button = Descendants(owner).OfType<AvalonDock.Controls.DropDownButton>()
                .First(b => b.IsVisible && b.DropDownContextMenuDataContext == view.Dock.GetLayoutItemFromModel(panel));
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            button.GetType().GetMethod("OnClick", flags)!.Invoke(button, null);
            Pump();
            var menu = button.DropDownContextMenu;
            var item = menu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, title));
            Check(menu.IsOpen && item.IsEnabled && item.IsVisible, title + " available for " + panel.Title);
            item.GetType().GetMethod("OnClick", flags)!.Invoke(item, null);
            Pump();
        }
        PanelMenu(view.PlayerPane, "Docka som dokumentflik");
        Pump();
        Check(view.PlayerPane.Parent is LayoutDocumentPane, "player as document tab");
        Check(Equals(view.FloatPlayer.Header, "Docka spelare"), "return command visible for player tab");
        Click(view.FloatPlayer);
        Check(DefaultLayout() && view.PlayButton.TranslatePoint(new Point(), view).Y <
            view.Tracks.TranslatePoint(new Point(), view).Y, "dock document tab above playlist");
        PanelMenu(view.PlayerPane, "Docka som dokumentflik");
        Pump();
        Click(view.RestorePanels);
        Check(DefaultLayout() && view.PlayerPane.Title == "Spelare - Echoes (Club Mix).wav",
            "restore from document tab preserves player title");
        PanelMenu(view.ListPane, "Frigör");
        Check(view.ListPane.IsFloating && Detached(view.Tracks),
            "playlist in separate window");
        Click(view.FloatList);
        Check(DefaultLayout(), "dock playlist");
        Click(view.FloatList);
        Click(view.FloatPlayer);
        Click(view.FloatSearch);
        Check(view.PlayerPane.IsFloating && view.ListPane.IsFloating && view.SearchPane.IsFloating, "all panels float");
        Click(view.RestorePanels);
        Check(DefaultLayout() && view.Tracks.IsVisible && view.PlayButton.IsVisible && view.SearchPane.Parent == view.PlayerPane.Parent && audio.IsPlaying &&
            view.Tracks.Items.Count == 2 && view.PlayButton.TranslatePoint(new Point(), view).Y < view.Tracks.TranslatePoint(new Point(), view).Y,
            "restore three windows with playback and playlist intact");
        Check(view.Tracks.ActualHeight > view.Dock.ActualHeight * .45, "playlist has usable height after reset");
    }

    static void CheckBassPrompt(string root)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "bass-test")).FullName;
        var path = Path.Combine(folder, "bass.dll");
        Task Install(string dir) { File.Copy(Path.Combine(AppContext.BaseDirectory, "bass.dll"), path); return Task.CompletedTask; }
        Check(!BassSetup.EnsureAsync(folder, _ => false, Install).GetAwaiter().GetResult() && !File.Exists(path),
            "declining BASS does not install");
        Check(BassSetup.EnsureAsync(folder, _ => true, Install).GetAwaiter().GetResult() && File.Exists(path),
            "accept BASS and continue");
        Check(BassSetup.EnsureAsync(folder, _ => throw new Exception("unexpected prompt"), Install).GetAwaiter().GetResult(),
            "installed BASS skips prompt");
    }

    static void CheckBass(string directory)
    {
        var path = Path.Combine(directory, "Silence.wav");
        using (var file = new BinaryWriter(File.Create(path)))
        {
            const int bytes = 44100 * 2 * 3;
            file.Write("RIFF"u8); file.Write(bytes + 36); file.Write("WAVEfmt "u8);
            file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(44100); file.Write(88200); file.Write((short)2); file.Write((short)16);
            file.Write("data"u8); file.Write(bytes); file.Write(new byte[bytes]);
        }
        using var backend = new BassAudioBackend();
        Check(backend.Open(path).TotalSeconds == 3, "BASS opens PCM WAV");
        backend.Play();
        Thread.Sleep(250);
        Check(backend.IsPlaying && backend.Position > TimeSpan.Zero, "BASS playback clock advances");
        backend.Pause();
        Check(!backend.IsPlaying, "BASS pauses");
        foreach (var count in new[] { MainWindow.PreviewPeaks, MainWindow.DetailedPeaks })
        {
            var peaks = new BassWaveformAnalyzer().AnalyzeAsync(path, count).GetAwaiter().GetResult();
            Check(peaks.Peaks.Count == count, $"BASS waveform {count} points");
        }
    }

    static void CheckWaveShape()
    {
        var wave = new WaveView { Playhead = .5 };
        wave.SetData(new WaveformData([0f, 1f, 0f]));
        foreach (int width in new[] { 400, 1600 })
        {
            wave.Measure(new Size(width, 100));
            wave.Arrange(new Rect(0, 0, width, 100));
            var image = new RenderTargetBitmap(width, 100, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            image.Render(wave);
            var pixels = new uint[width * 100];
            image.CopyPixels(pixels, width * 4, 0);
            uint At(int x, int y) => pixels[y * width + x];
            Check(At(width / 4, 20) == 0 && At(width / 4, 30) == 0xff0099ff &&
                At(width / 4, 69) == 0xff0099ff && At(width / 4, 79) == 0 &&
                At(width / 2, 50) == 0xffffffff && At(width / 2 - 2, 50) == 0xff0099ff,
                $"original blue polygon, mirrored slopes and white playhead at {width}px");
        }
    }

    static void Check(bool success, string name)
    {
        if (!success) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    sealed class TestAnalyzer : IWaveformAnalyzer
    {
        public Task<WaveformData> AnalyzeAsync(string filePath, int peakCount, CancellationToken cancellationToken = default)
        {
            var random = new Random(42);
            return Task.FromResult(new WaveformData(Enumerable.Range(0, peakCount)
                .Select(i => (float)(.45 + .5 * random.NextDouble())).ToArray()));
        }
    }

    sealed class TestAudio : IAudioBackend
    {
        public TimeSpan Position { get; private set; }
        public bool IsPlaying { get; private set; }
        public TimeSpan Open(string filePath) => TimeSpan.FromMinutes(4);
        public void Seek(TimeSpan position) => Position = position;
        public void Play() => IsPlaying = true;
        public void Pause() => IsPlaying = false;
        public void Stop() => IsPlaying = false;
        public void Close() => Stop();
        public void Dispose() => Close();
    }
}
