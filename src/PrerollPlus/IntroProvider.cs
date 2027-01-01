using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using PrerollPlus.Core;

namespace PrerollPlus;

/// <summary>Names the clip that plays before a film or an episode. Jellyfin starts the title without one if this fails.</summary>
public sealed class IntroProvider(ClipLibrary clips) : IIntroProvider
{
    public string Name => "PrerollPlus";

    public async Task<IEnumerable<IntroInfo>> GetIntros(BaseItem item, User user)
    {
        if (TitleLibrary.Read(item) is not { } title)
        {
            return [];
        }

        var state = await clips.GetAsync(CancellationToken.None).ConfigureAwait(false);

        // A clip that is gone or that parental controls keep from the user would stop the film with an error.
        var selection = state.Select(title, Today(), c => File.Exists(c.Path) && c.Item!.IsVisibleStandalone(user));
        return selection.Pick(Random.Shared) is { } chosen
            ? [new IntroInfo { ItemId = state.Clips.First(c => c.File == chosen.File).Item!.Id }]
            : [];
    }

    /// <summary>Today in the server's time zone.</summary>
    public static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);
}
