using System.Globalization;
using System.Resources;
using System.Windows.Markup;

namespace QuickPlay.Desktop;

internal static class L
{
    static readonly ResourceManager Resources = new("QuickPlay.Wpf.Localization.Strings", typeof(L).Assembly);
    static CultureInfo culture = CultureInfo.GetCultureInfo("sv");
    internal static void Use(string language) => culture = CultureInfo.GetCultureInfo(language);
    internal static string Get(string id) => Resources.GetString(id, culture) ?? throw new MissingManifestResourceException(id);
}

public sealed class LocalizeExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => L.Get(key);
}
