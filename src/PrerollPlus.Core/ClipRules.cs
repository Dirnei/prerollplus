using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrerollPlus.Core;

/// <summary>How often a clip plays compared to the clips it takes turns with.</summary>
public enum Often
{
    Normal,
    Rarely,
    Often
}

public enum PlayBefore
{
    FilmsAndSeries,
    Films
}

/// <summary>The title rules of a clip, and the titles left out of them.</summary>
public sealed record TitleRules : IJsonOnDeserialized
{
    public IReadOnlyList<TitleRule> Match { get; init; } = [];

    public IReadOnlyList<TitleRule> Without { get; init; } = [];

    /// <summary>The rules that cover the title; none if it is left out.</summary>
    public IReadOnlyList<TitleRule> Covering(Title title) =>
        Without.Any(r => r.Covers(title)) ? [] : [.. Match.Where(r => r.Covers(title))];

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Without.Any(r => r.Title is null))
        {
            throw new JsonException("Only single titles can be left out.");
        }
    }
}

/// <summary>When one clip plays. A clip without rules is an everyday clip.</summary>
public sealed record ClipRules
{
    public static ClipRules None { get; } = new();

    public bool Off { get; init; }

    public Often Often { get; init; }

    public IReadOnlyList<DateRule> Dates { get; init; } = [];

    public TitleRules Titles { get; init; } = new();

    [JsonIgnore]
    public bool Everyday => Dates.Count == 0 && Titles.Match.Count == 0;

    [JsonIgnore]
    public int Weight => Often switch { Often.Rarely => 1, Often.Often => 4, _ => 2 };
}

/// <summary>Everything in prerolls.json.</summary>
public sealed record RulesFile : IJsonOnDeserialized
{
    public const int CurrentVersion = 1;

    [JsonRequired]
    public int Version { get; init; } = CurrentVersion;

    public PlayBefore PlayBefore { get; init; }

    /// <summary>Rules by file name. A clip that is not listed has none.</summary>
    public IReadOnlyDictionary<string, ClipRules> Clips { get; init; } = new Dictionary<string, ClipRules>();

    public ClipRules For(string file) => Clips.GetValueOrDefault(file, ClipRules.None);

    /// <summary>A copy in which the clip has these rules, or is not listed if they are null or say nothing.</summary>
    public RulesFile With(string file, ClipRules? rules)
    {
        var clips = new SortedDictionary<string, ClipRules>(Clips.ToDictionary(), StringComparer.Ordinal);
        clips.Remove(file);

        // Titles are left out of title rules; without any, leaving out has no meaning.
        if (rules is { Titles.Match.Count: 0 })
        {
            rules = rules with { Titles = new() };
        }

        if (rules is not null && !(rules.Everyday && !rules.Off && rules.Often == Often.Normal))
        {
            clips[file] = rules;
        }

        return this with { Clips = clips };
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Version != CurrentVersion)
        {
            throw new JsonException($"This plugin reads version {CurrentVersion} of the file, not {Version}.");
        }
    }
}
