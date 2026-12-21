using QuickPlay.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    static StackPanel KeyboardPage(Window dialog, Dictionary<ApplicationCommand, ShortcutGesture> assignments)
    {
        var panel = new StackPanel { MaxWidth = 390, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(new TextBlock { Text = L.Get("KeyHint"), TextWrapping = TextWrapping.Wrap });
        var fields = new Dictionary<ApplicationCommand, TextBox>();
        void Refresh()
        {
            foreach (var (command, box) in fields)
                box.Text = assignments[command].IsAssigned ? assignments[command].DisplayText : L.Get("None");
        }
        foreach (var command in ShortcutDefaults.Create().Keys)
        {
            var line = new DockPanel { Margin = new Thickness(0,5,0,0) };
            var box = fields[command] = new TextBox { IsReadOnly = true, Width = 132, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(box, System.Windows.Controls.Dock.Right);
            line.Children.Add(box);
            line.Children.Add(FieldLabel(L.Get(command.ToString()), box));
            box.PreviewKeyDown += (_, e) =>
            {
                if (e.Key is Key.Tab or Key.Escape) return;
                e.Handled = true;
                var gesture = Gesture(e);
                if (e.IsRepeat || gesture.Key is 0 or 16 or 17 or 18 or 91 or 92 or >= 160 and <= 165) return;
                if (gesture == new ShortcutGesture(8)) gesture = ShortcutGesture.Unassigned;
                if (gesture == new ShortcutGesture(79, ShortcutModifiers.Control) || gesture.Key == 13 ||
                    gesture == new ShortcutGesture(115, ShortcutModifiers.Alt))
                {
                    MessageBox.Show(dialog, L.Get("Reserved"), gesture.DisplayText);
                    return;
                }
                var existing = new ShortcutManager(new ApplicationSettings { Shortcuts = assignments }).Resolve(gesture);
                if (existing is {} other && other != command)
                {
                    if (MessageBox.Show(dialog, string.Format(L.Get("Conflict"), L.Get(other.ToString())),
                        gesture.DisplayText, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                        != MessageBoxResult.Yes) return;
                    assignments[other] = ShortcutGesture.Unassigned;
                }
                assignments[command] = gesture;
                Refresh();
            };
            panel.Children.Add(line);
        }
        var reset = new Wpf.Ui.Controls.Button { Content = L.Get("ResetKeys"), Margin = new Thickness(0,10,0,0) };
        reset.Click += (_, _) =>
        {
            foreach (var (key, value) in ShortcutDefaults.Create()) assignments[key] = value;
            Refresh();
        };
        panel.Children.Add(reset);
        Refresh();
        return panel;
    }
}
