using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace PrerollPlus;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    private const string PagesPrefix = "PrerollPlus.Pages.";

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "PrerollPlus";

    public override Guid Id { get; } = new("6b0c3a52-7d0f-4f0e-9a3d-2f6f4c1b8e57");

    /// <summary>The page and its files. Jellyfin serves each under web/configurationpage?name=….</summary>
    public IEnumerable<PluginPageInfo> GetPages() => GetType().Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(PagesPrefix, StringComparison.Ordinal))
        .Select(name => name == PagesPrefix + "page.html"
            ? new PluginPageInfo
            {
                Name = Name,
                DisplayName = Name,
                EmbeddedResourcePath = name,
                EnableInMainMenu = true,
                MenuIcon = "movie_filter"
            }
            : new PluginPageInfo { Name = $"{Name}.{name[PagesPrefix.Length..]}", EmbeddedResourcePath = name });
}
