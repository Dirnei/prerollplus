namespace PrerollPlus.Core;

/// <summary>How many films and series something covers.</summary>
public readonly record struct Count(int Films, int Series)
{
    public static Count Of(IEnumerable<Title> titles)
    {
        var (films, series) = (0, 0);
        foreach (var title in titles)
        {
            _ = title.Series ? series++ : films++;
        }

        return new(films, series);
    }
}

/// <summary>Something that can be added to a clip as a rule. Id and year are set for single titles only.</summary>
public sealed record Choice(TitleRule Rule, string Name, Count Count, string? Id = null, int? Year = null);

public sealed record Choices(IReadOnlyList<Choice> Items, int Total);

public sealed record CoveredTitle(Title Title, IReadOnlyList<TitleRule> Rules);

public sealed record Value(string Name, TitleRule Rule, Count Count);

public sealed record TitleDetails(TitleRule Rule, IReadOnlyList<Value> Franchises, IReadOnlyList<Value> Genres, IReadOnlyList<Value> Studios, IReadOnlyList<Value> Tags);

/// <summary>All films and series of the library, for finding and previewing rules.</summary>
public sealed class Catalog(IReadOnlyList<Title> titles)
{
    private const int MaxListed = 60;

    private static readonly string[] Kinds = ["franchise", "title", "genre", "studio", "tag"];

    private readonly Lazy<IReadOnlyList<Choice>> _franchises = new(() => GroupFranchises(titles));
    private readonly Lazy<IReadOnlyList<Choice>> _genres = new(() => Group(titles, t => t.Genres, v => new() { Genre = v }));
    private readonly Lazy<IReadOnlyList<Choice>> _studios = new(() => Group(titles, t => t.Studios, v => new() { Studio = v }));
    private readonly Lazy<IReadOnlyList<Choice>> _tags = new(() => Group(titles, t => t.Tags, v => new() { Tag = v }));

    public IReadOnlyList<Title> Titles => titles;

    public static bool IsKind(string by) => by == "all" || Kinds.Contains(by);

    /// <summary>
    /// What the text could mean: of one kind, or of every kind with the narrowest first.
    /// Every word of the text has to begin a word of the name.
    /// </summary>
    public Choices Browse(string by, string? text)
    {
        var words = Title.Normalize(text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool Matches(string name) => words.All(w => $" {Title.Normalize(name)}".Contains($" {w}", StringComparison.Ordinal));
        bool MatchesTitle(Title t) => words.All(w => t.SearchNames.Any(n => $" {n}".Contains($" {w}", StringComparison.Ordinal)));
        IEnumerable<Choice> TitleChoices() => titles.Where(MatchesTitle).Select(t => new Choice(TitleRule.For(t), t.Name, Count.Of([t]), t.Id, t.Year));
        IEnumerable<Choice> Franchises()
        {
            if (words.Length == 0)
            {
                return _franchises.Value;
            }

            var found = titles.Where(MatchesTitle).ToList();
            return _franchises.Value.Where(f => Matches(f.Name) || found.Any(f.Rule.Covers));
        }

        if (by != "all")
        {
            // Text without a letter or digit finds nothing, rather than everything.
            IReadOnlyList<Choice> all = words.Length == 0 && !string.IsNullOrWhiteSpace(text) ? [] : by switch
            {
                "franchise" => [.. Franchises()],
                "title" => [.. TitleChoices()],
                "genre" => [.. _genres.Value.Where(c => Matches(c.Name))],
                "studio" => [.. _studios.Value.Where(c => Matches(c.Name))],
                _ => [.. _tags.Value.Where(c => Matches(c.Name))]
            };
            return new(by == "title" ? all : [.. all.Take(MaxListed)], all.Count);
        }

        if (words.Sum(w => w.Length) < 2)
        {
            return new([], 0);
        }

        var exact = new TitleRule { Words = text!.Trim() };
        IReadOnlyList<Choice> items =
        [
            .. Franchises().Where(f => f.Count.Films > 1).Take(4),
            .. TitleChoices().Take(8),
            .. _genres.Value.Where(c => Matches(c.Name)).Take(3),
            .. _studios.Value.Where(c => Matches(c.Name)).Take(3),
            .. _tags.Value.Where(c => Matches(c.Name)).Take(4),
            new(exact, exact.Words, Count.Of(titles.Where(exact.Covers)))
        ];
        return new(items, items.Count);
    }

    public IReadOnlyList<CoveredTitle> Covered(TitleRules rules) =>
        [.. titles.Select(t => new CoveredTitle(t, rules.Covering(t))).Where(c => c.Rules.Count > 0)];

    public Title? Find(string id) => titles.FirstOrDefault(t => t.Id == id);

    /// <summary>Everything a title could be added by.</summary>
    public TitleDetails Describe(Title title)
    {
        static IReadOnlyList<Value> Pick(Lazy<IReadOnlyList<Choice>> all, Title title) =>
            [.. all.Value.Where(c => c.Rule.Covers(title)).Select(c => new Value(c.Name, c.Rule, c.Count))];

        return new(TitleRule.For(title), Pick(_franchises, title), Pick(_genres, title), Pick(_studios, title), Pick(_tags, title));
    }

    private static List<Choice> Group(IEnumerable<Title> titles, Func<Title, IEnumerable<string>> values, Func<string, TitleRule> rule) =>
        Sort(titles
            .SelectMany(t => values(t).Distinct(StringComparer.OrdinalIgnoreCase).Select(v => (Value: v, Title: t)))
            .GroupBy(x => x.Value, x => x.Title, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Choice(rule(g.Key), g.Key, Count.Of(g))));

    private static List<Choice> GroupFranchises(IEnumerable<Title> titles) =>
        Sort(titles
            .Where(t => !string.IsNullOrEmpty(t.Franchise))
            .GroupBy(t => t.FranchiseTmdb is { } id ? $"#{id}" : t.Franchise!, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Choice(new() { Franchise = g.First().Franchise, Tmdb = g.First().FranchiseTmdb }, g.First().Franchise!, Count.Of(g))));

    private static List<Choice> Sort(IEnumerable<Choice> choices) =>
        [.. choices.OrderByDescending(c => c.Count.Films + c.Count.Series).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)];
}
