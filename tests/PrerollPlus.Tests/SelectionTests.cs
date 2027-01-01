using PrerollPlus.Core;
using static PrerollPlus.Tests.Library;

namespace PrerollPlus.Tests;

public sealed class SelectionTests
{
    private static readonly DateRule December = DateRule.Yearly(new(12, 1), new(12, 26));
    private static readonly DateOnly ChristmasEve = new(2026, 12, 24);
    private static readonly DateOnly May = new(2027, 5, 4);

    private static readonly (string, ClipRules)[] Clips =
    [
        ("Everyday.mp4", ClipRules.None),
        ("Christmas.mp4", Clip(December)),
        ("Batman.mp4", Clip(new TitleRule { Franchise = "The Batman Collection", Tmdb = 948485 })),
        ("Off.mp4", new() { Off = true }),
        ("Horror.mp4", Clip(new TitleRule { Genre = "Horror" }) with { Dates = [DateRule.Yearly(new(10, 1), new(10, 31))] }),
        ("Blumhouse.mp4", Clip(new TitleRule { Studio = "Blumhouse Productions" }))
    ];

    private static (Reason, string[]) Choose(Title title, DateOnly day, PlayBefore playBefore = PlayBefore.FilmsAndSeries)
    {
        var selection = Selection.For(Clips, playBefore, title, day);
        return (selection.Reason, [.. selection.Candidates.Select(c => c.File)]);
    }

    private static void AssertChoice(Reason reason, string[] files, (Reason, string[]) choice)
    {
        Assert.Equal(reason, choice.Item1);
        Assert.Equal(files, choice.Item2);
    }

    [Fact]
    public void Clip_for_the_title_wins_over_the_date() =>
        AssertChoice(Reason.Title, ["Batman.mp4"], Choose(Batman, ChristmasEve));

    [Fact]
    public void Clip_for_the_date_wins_over_everyday() =>
        AssertChoice(Reason.Date, ["Christmas.mp4"], Choose(BreakfastClub, ChristmasEve));

    [Fact]
    public void Everyday_clip_on_an_ordinary_day() =>
        AssertChoice(Reason.Everyday, ["Everyday.mp4"], Choose(BreakfastClub, May));

    [Fact]
    public void Clip_with_both_kinds_competes_with_those_for_the_title() =>
        AssertChoice(Reason.Title, ["Horror.mp4", "Blumhouse.mp4"], Choose(Insidious, new(2027, 10, 10)));

    [Fact]
    public void Either_rule_is_enough() =>
        AssertChoice(Reason.Title, ["Horror.mp4", "Blumhouse.mp4"], Choose(Insidious, May));

    [Fact]
    public void Films_only()
    {
        AssertChoice(Reason.FilmsOnly, [], Choose(StrangerThings, May, PlayBefore.Films));
        AssertChoice(Reason.Everyday, ["Everyday.mp4"], Choose(BreakfastClub, May, PlayBefore.Films));
    }

    [Fact]
    public void Nothing_to_play()
    {
        var selection = Selection.For([("Off.mp4", new() { Off = true })], PlayBefore.FilmsAndSeries, Batman, May);
        Assert.Null(selection.Pick(new Random(1)));
    }

    [Fact]
    public void Often_plays_four_times_as_often_as_rarely()
    {
        var selection = Selection.For(
            [("Often.mp4", new() { Often = Often.Often }), ("Rarely.mp4", new() { Often = Often.Rarely })],
            PlayBefore.FilmsAndSeries, BreakfastClub, May);
        var random = new Random(1);
        var often = Enumerable.Range(0, 10_000).Count(_ => selection.Pick(random)!.File == "Often.mp4");
        Assert.InRange(often, 7_800, 8_200);
    }

    [Fact]
    public void Calendar_shows_periods_within_the_year_and_everyday_clips_in_between()
    {
        var calendar = YearCalendar.For(
            [("Everyday.mp4", ClipRules.None), ("New Year.mp4", Clip(DateRule.Yearly(new(12, 30), new(1, 7)))), ("Christmas.mp4", Clip(December))],
            2027);
        Assert.Equal(["New Year.mp4", "Christmas.mp4"], calendar.Rows.Select(r => r.File));
        Assert.Equal([new(new(2027, 1, 1), new(2027, 1, 7)), new(new(2027, 12, 30), new(2027, 12, 31))], calendar.Rows[0].Periods);
        Assert.Equal([new(new(2027, 1, 8), new(2027, 11, 30)), new(new(2027, 12, 27), new(2027, 12, 29))], calendar.Everyday);
    }
}
