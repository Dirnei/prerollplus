using MediaBrowser.Model.Plugins;

namespace PrerollPlus;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>The folder with the clips, as Jellyfin sees it.</summary>
    public string ClipsFolder { get; set; } = string.Empty;
}
