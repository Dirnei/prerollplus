namespace PrerollPlus.Core;

public sealed record CalendarRow(string File, IReadOnlyList<Period> Periods);

/// <summary>When clips play in one year by their dates; the everyday clips have the days in between.</summary>
public sealed record YearCalendar(int Year, IReadOnlyList<CalendarRow> Rows, IReadOnlyList<Period> Everyday)
{
    public static YearCalendar For(IEnumerable<(string File, ClipRules Rules)> clips, int year)
    {
        var first = new DateOnly(year, 1, 1);
        var last = new DateOnly(year, 12, 31);
        var active = clips.Where(c => !c.Rules.Off).ToList();
        var rows = active
            .Select(c => new CalendarRow(c.File, [.. c.Rules.Dates
                .SelectMany(d => d.PeriodsIn(year))
                .Where(p => p.To >= first && p.From <= last)
                .Select(p => new Period(p.From < first ? first : p.From, p.To > last ? last : p.To))
                .OrderBy(p => p.From)]))
            .Where(r => r.Periods.Count > 0)
            .ToList();

        var free = new List<Period>();
        var next = first;
        foreach (var period in rows.SelectMany(r => r.Periods).OrderBy(p => p.From))
        {
            if (period.From > next)
            {
                free.Add(new(next, period.From.AddDays(-1)));
            }

            next = period.To >= next ? period.To.AddDays(1) : next;
        }

        if (next <= last)
        {
            free.Add(new(next, last));
        }

        return new(year, rows, active.Any(c => c.Rules.Everyday) ? free : []);
    }
}
