namespace PrerollPlus.Core;

public enum Reason
{
    /// <summary>Clips play before films only, and this is a series.</summary>
    FilmsOnly,
    Everyday,
    Date,
    Title
}

/// <summary>A clip that may play, and the rules that say so.</summary>
public sealed record Candidate(string File, int Weight, IReadOnlyList<DateRule> Dates, IReadOnlyList<TitleRule> Titles);

/// <summary>The clips that take turns before one title on one day.</summary>
public sealed record Selection(Reason Reason, IReadOnlyList<Candidate> Candidates)
{
    public static Selection For(IEnumerable<(string File, ClipRules Rules)> clips, PlayBefore playBefore, Title title, DateOnly day)
    {
        if (playBefore == PlayBefore.Films && title.Series)
        {
            return new(Reason.FilmsOnly, []);
        }

        var active = clips.Where(c => !c.Rules.Off).ToList();
        var forTitle = active
            .Select(c => new Candidate(c.File, c.Rules.Weight, [], c.Rules.Titles.Covering(title)))
            .Where(c => c.Titles.Count > 0)
            .ToList();
        if (forTitle.Count > 0)
        {
            return new(Reason.Title, forTitle);
        }

        var forDate = active
            .Select(c => new Candidate(c.File, c.Rules.Weight, [.. c.Rules.Dates.Where(d => d.Includes(day))], []))
            .Where(c => c.Dates.Count > 0)
            .ToList();
        return forDate.Count > 0
            ? new(Reason.Date, forDate)
            : new(Reason.Everyday, [.. active.Where(c => c.Rules.Everyday).Select(c => new Candidate(c.File, c.Rules.Weight, [], []))]);
    }

    /// <summary>One of the clips at random, by weight; null if there is none.</summary>
    public Candidate? Pick(Random random)
    {
        if (Candidates.Count == 0)
        {
            return null;
        }

        var at = random.Next(Candidates.Sum(c => c.Weight));
        return Candidates.First(c => (at -= c.Weight) < 0);
    }
}
