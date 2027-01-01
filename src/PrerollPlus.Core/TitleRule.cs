using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrerollPlus.Core;

/// <summary>Names one kind of titles. Exactly one of genre, studio, tag, words, franchise and title is set.</summary>
public sealed record TitleRule : IJsonOnDeserialized
{
    public string? Genre { get; init; }

    public string? Studio { get; init; }

    public string? Tag { get; init; }

    /// <summary>Whole words in the title or the original title.</summary>
    public string? Words { get; init; }

    public string? Franchise { get; init; }

    /// <summary>The TMDB number of the franchise, whose name depends on the metadata language.</summary>
    public int? Tmdb { get; init; }

    /// <summary>The name of a single film or series, for display; it is recognised by its IDs.</summary>
    public string? Title { get; init; }

    public bool Series { get; init; }

    public IReadOnlyDictionary<string, string>? Ids { get; init; }

    /// <summary>Jellyfin's item ID, only for a title without IDs at a metadata provider.</summary>
    public string? Item { get; init; }

    public static TitleRule For(Title title) => new()
    {
        Title = title.Name,
        Series = title.Series,
        Ids = title.Ids.Count > 0 ? title.Ids : null,
        Item = title.Ids.Count > 0 ? null : title.Id
    };

    public bool Covers(Title title)
    {
        if (Genre is not null)
        {
            return title.Genres.Contains(Genre, StringComparer.OrdinalIgnoreCase);
        }

        if (Studio is not null)
        {
            return title.Studios.Contains(Studio, StringComparer.OrdinalIgnoreCase);
        }

        if (Tag is not null)
        {
            return title.Tags.Contains(Tag, StringComparer.OrdinalIgnoreCase);
        }

        if (Words is not null)
        {
            var words = $" {Core.Title.Normalize(Words)} ";
            return title.SearchNames.Any(n => $" {n} ".Contains(words, StringComparison.Ordinal));
        }

        if (Franchise is not null)
        {
            return Tmdb is not null && title.FranchiseTmdb is not null
                ? Tmdb == title.FranchiseTmdb
                : string.Equals(Franchise, title.Franchise, StringComparison.OrdinalIgnoreCase);
        }

        return Series == title.Series
            && (Ids?.Any(id => title.Ids.TryGetValue(id.Key, out var other) && other == id.Value) ?? Item == title.Id);
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        string?[] kinds = [Genre, Studio, Tag, Words, Franchise, Title];
        if (kinds.Count(k => k is not null) != 1 || kinds.Any(k => k is not null && string.IsNullOrWhiteSpace(k)))
        {
            throw new JsonException("A title rule needs exactly one of \"genre\", \"studio\", \"tag\", \"words\", \"franchise\" and \"title\".");
        }

        if (Words is not null && Core.Title.Normalize(Words).Length == 0)
        {
            throw new JsonException("\"words\" needs at least one letter or digit.");
        }

        if (Title is not null && Ids is not { Count: > 0 } && string.IsNullOrEmpty(Item))
        {
            throw new JsonException("A single title needs \"ids\", for example { \"tmdb\": \"49018\" }.");
        }
    }
}
