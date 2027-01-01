using System.Globalization;
using System.Text;

namespace PrerollPlus.Core;

/// <summary>A film or a series with what Jellyfin knows about it. Episodes count as their series.</summary>
public sealed class Title
{
    private readonly Lazy<string[]> _searchNames;

    public Title() => _searchNames = new(() =>
        [.. new[] { Name, OriginalName }.Where(n => !string.IsNullOrEmpty(n)).Select(n => Normalize(n!)).Distinct()]);

    /// <summary>A film without any properties, to which no title rule applies.</summary>
    public static Title AnyFilm { get; } = new();

    /// <summary>Jellyfin's item ID, which changes when the file moves.</summary>
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? OriginalName { get; init; }

    public bool Series { get; init; }

    public int? Year { get; init; }

    public IReadOnlyList<string> Genres { get; init; } = [];

    public IReadOnlyList<string> Studios { get; init; } = [];

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Franchise { get; init; }

    public int? FranchiseTmdb { get; init; }

    /// <summary>IDs at metadata providers by "tmdb", "imdb" and "tvdb".</summary>
    public IReadOnlyDictionary<string, string> Ids { get; init; } = new Dictionary<string, string>();

    /// <summary>Title and original title, normalized.</summary>
    internal IReadOnlyList<string> SearchNames => _searchNames.Value;

    /// <summary>Lower case words separated by single spaces, without accents and punctuation.</summary>
    public static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                result.Append(char.ToLowerInvariant(c));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) is not UnicodeCategory.NonSpacingMark && result.Length > 0 && result[^1] != ' ')
            {
                result.Append(' ');
            }
        }

        return result.ToString().TrimEnd();
    }
}
