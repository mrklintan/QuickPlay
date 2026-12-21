using Microsoft.Win32;
using System;
using System.IO;

// Per-user WiX custom action. Remove only the values still owned by this installation.
internal static class Protocol
{
    const string Name = "quickplay";
    const string Description = "URL:QuickPlay";
    const string Command = @"shell\open\command";
    const string Owner = "QuickPlay.D8E0B540";

    static int Main(string[] args)
    {
        if (args.Length != 2 || (args[0] != "add" && args[0] != "remove") ||
            !Path.IsPathRooted(args[1]) || Path.GetFileName(args[1]) != "QuickPlay.WinUI.exe") return 2;
        using (var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes"))
            Apply(classes, args[1], args[0] == "add");
        return 0;
    }

    internal static void Apply(RegistryKey classes, string path, bool install)
    {
        string command = "\"" + path + "\" \"%1\"";
        using (var key = classes.OpenSubKey(Name, true))
        {
            if (key == null && !install) return;
            if (key != null)
            {
                if (!String.Equals(key.GetValue(Owner) as string, path, StringComparison.OrdinalIgnoreCase)) return;
                using (var open = key.OpenSubKey(Command, true))
                {
                    if (open != null && open.GetValue(null) != null &&
                        !String.Equals(open.GetValue(null) as string, command, StringComparison.OrdinalIgnoreCase)) return;
                    if (!install && open != null) open.DeleteValue("", false);
                }
                if (!install)
                {
                    if (Equals(key.GetValue(null), Description)) key.DeleteValue("", false);
                    if (Equals(key.GetValue("URL Protocol"), "")) key.DeleteValue("URL Protocol", false);
                    key.DeleteValue(Owner, false);
                }
            }
        }
        if (install)
        {
            using (var key = classes.CreateSubKey(Name))
            {
                key.SetValue(Owner, path);
                key.SetValue("", Description);
                key.SetValue("URL Protocol", "");
                using (var open = key.CreateSubKey(Command)) open.SetValue("", command);
            }
        }
        else
        {
            foreach (var subkey in new[] { Name + @"\" + Command, Name + @"\shell\open", Name + @"\shell", Name })
            {
                using (var empty = classes.OpenSubKey(subkey))
                    if (empty == null || empty.ValueCount != 0 || empty.SubKeyCount != 0) continue;
                classes.DeleteSubKey(subkey, false);
            }
        }
    }
}
