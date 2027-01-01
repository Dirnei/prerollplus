using System.Globalization;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using PrerollPlus.Core;

namespace PrerollPlus;

/// <summary>Jellyfin's films and series, kept in memory until one of them changes.</summary>
public sealed class TitleLibrary : IDisposable
{
    private readonly ILibraryManager _libraryManager;
    private volatile Catalog? _catalog;
    private int _version;
    private int _versionBefore = -1;

    public TitleLibrary(ILibraryManager libraryManager)
    {
        _libraryManager = libraryManager;
        _libraryManager.ItemAdded += OnChange;
        _libraryManager.ItemUpdated += OnChange;
        _libraryManager.ItemRemoved += OnChange;
    }

    public Catalog Catalog
    {
        get
        {
            if (_catalog is { } known)
            {
                return known;
            }

            var version = Volatile.Read(ref _version);
            var items = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                IsVirtualItem = false,
                Recursive = true
            });
            var catalog = new Catalog([.. items.Select(Read).OfType<Title>().OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)]);

            // A change while reading may be missing in the list, so it is not kept then.
            if (version == Volatile.Read(ref _version))
            {
                _catalog = catalog;
            }

            return catalog;
        }
    }

    /// <summary>Called regularly: reads the library ahead of the first question, once it has stopped changing.</summary>
    public void Prepare()
    {
        var version = Volatile.Read(ref _version);
        if (_catalog is null && version == _versionBefore)
        {
            _ = Catalog;
        }

        _versionBefore = version;
    }

    /// <summary>The film or the series of the episode; null for anything else.</summary>
    public static Title? Read(BaseItem item) => item switch
    {
        Movie movie => Read(movie, false, movie.CollectionName, movie.GetProviderId(MetadataProvider.TmdbCollection)),
        Series series => Read(series, true),
        Episode { Series: { } series } => Read(series, true),
        Episode episode => Read(episode, true),
        _ => null
    };

    public void Dispose()
    {
        _libraryManager.ItemAdded -= OnChange;
        _libraryManager.ItemUpdated -= OnChange;
        _libraryManager.ItemRemoved -= OnChange;
    }

    private static Title Read(BaseItem item, bool series, string? franchise = null, string? franchiseTmdb = null) => new()
    {
        Id = item.Id.ToString("N", CultureInfo.InvariantCulture),
        Name = item.Name ?? string.Empty,
        OriginalName = item.OriginalTitle,
        Series = series,
        Year = item.ProductionYear,
        Genres = item.Genres ?? [],
        Studios = item.Studios ?? [],
        Tags = item.Tags ?? [],
        Franchise = string.IsNullOrEmpty(franchise) ? null : franchise,
        FranchiseTmdb = int.TryParse(franchiseTmdb, CultureInfo.InvariantCulture, out var id) ? id : null,
        Ids = new[] { MetadataProvider.Tmdb, MetadataProvider.Imdb, MetadataProvider.Tvdb }
            .Select(p => (Name: p.ToString().ToLowerInvariant(), Id: item.GetProviderId(p)))
            .Where(p => !string.IsNullOrEmpty(p.Id))
            .ToDictionary(p => p.Name, p => p.Id!)
    };

    private void OnChange(object? sender, ItemChangeEventArgs e)
    {
        if (e.Item is Movie or Series)
        {
            Interlocked.Increment(ref _version);
            _catalog = null;
        }
    }
}
