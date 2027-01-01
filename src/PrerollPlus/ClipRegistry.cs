using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;

namespace PrerollPlus;

/// <summary>Makes clips known to Jellyfin, which only plays intros that are in its database.</summary>
public sealed class ClipRegistry(ILibraryManager libraryManager, IFileSystem fileSystem)
{
    private const string Marker = "PrerollPlus";

    /// <summary>Whether Jellyfin has read exactly this file before.</summary>
    public bool IsKnown(FileInfo file) => IsCurrent(Find(file), file);

    /// <summary>Adds the clip to the database, or reads it again if its file has changed.</summary>
    public async Task<Video> RegisterAsync(FileInfo file, CancellationToken cancellationToken)
    {
        var clip = Find(file);
        if (IsCurrent(clip, file))
        {
            return clip!;
        }

        var isNew = clip is null;
        if (clip is null)
        {
            // Without a parent the clip belongs to no library: queries for a user never return it,
            // and a scan, which removes items whose parent is gone, leaves it alone. As an extra it is
            // not looked up online. IsVirtualItem must stay off, or Jellyfin never reads length and streams.
            clip = new Video
            {
                Id = IdOf(file),
                Path = file.FullName,
                Name = Path.GetFileNameWithoutExtension(file.Name),
                ExtraType = ExtraType.Clip
            };
            clip.SetProviderId(Marker, Marker);
            libraryManager.CreateItem(clip, null);
        }

        await clip.RefreshMetadata(
            new MetadataRefreshOptions(new DirectoryService(fileSystem))
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.FullRefresh,
                ReplaceAllImages = !isNew
            },
            cancellationToken).ConfigureAwait(false);
        return clip;
    }

    /// <summary>Whether Jellyfin found a picture stream in the file.</summary>
    public static bool IsPlayable(Video clip) => clip.GetMediaStreams().Any(s => s.Type == MediaStreamType.Video);

    /// <summary>Removes the database entries of all clips but those at the given paths. Files are not touched.</summary>
    public void RemoveAllExcept(IReadOnlySet<string> paths)
    {
        var clips = libraryManager.GetItemList(new InternalItemsQuery { ExtraTypes = [ExtraType.Clip] });
        foreach (var clip in clips.Where(c => c.HasProviderId(Marker) && !paths.Contains(c.Path)))
        {
            libraryManager.DeleteItem(clip, new DeleteOptions { DeleteFileLocation = false });
        }
    }

    private static bool IsCurrent(Video? clip, FileInfo file) => clip is not null && !clip.HasChanged(file.LastWriteTimeUtc) && IsPlayable(clip);

    private Guid IdOf(FileInfo file) => libraryManager.GetNewItemId(file.FullName, typeof(Video));

    private Video? Find(FileInfo file) => libraryManager.GetItemById(IdOf(file)) as Video;
}
