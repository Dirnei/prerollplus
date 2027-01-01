using PrerollPlus.Core;
using static PrerollPlus.Tests.Library;

namespace PrerollPlus.Tests;

public sealed class TitleRuleTests
{
    private static string[] Covered(params TitleRule[] match) =>
        [.. new Catalog(All).Covered(new() { Match = match }).Select(c => c.Title.Name)];

    [Fact]
    public void Franchise_covers_films_whatever_their_title() =>
        Assert.Equal([HobbsAndShaw.Name, FastFive.Name], Covered(new TitleRule { Franchise = "The Fast and the Furious", Tmdb = 9485 }));

    [Fact]
    public void Franchise_is_recognised_in_another_metadata_language() =>
        Assert.Equal([Batman.Name], Covered(new TitleRule { Franchise = "The Batman Filmreihe", Tmdb = 948485 }));

    [Fact]
    public void Franchise_without_a_number_goes_by_its_name() =>
        Assert.Equal([Batman.Name], Covered(new TitleRule { Franchise = "the batman collection" }));

    [Fact]
    public void Genre_covers_films_and_series() =>
        Assert.Equal([Insidious.Name, StrangerThings.Name], Covered(new TitleRule { Genre = "Horror" }));

    [Fact]
    public void Title_added_later_is_covered()
    {
        var rules = new TitleRules { Match = [new() { Genre = "Horror" }] };
        var added = new Title { Id = "8", Name = "Weapons", Genres = ["Horror"] };
        Assert.Contains(new Catalog([.. All, added]).Covered(rules), c => c.Title == added);
    }

    [Fact]
    public void Case_makes_no_difference()
    {
        Assert.Equal([Insidious.Name], Covered(new TitleRule { Tag = "horror" }));
        Assert.Equal([Insidious.Name], Covered(new TitleRule { Studio = "blumhouse productions" }));
        Assert.Equal([Insidious.Name, StrangerThings.Name], Covered(new TitleRule { Genre = "HORROR" }));
    }

    [Theory]
    [InlineData("Breakfast Club", "Fast", false)]
    [InlineData("Fast Five", "fast", true)]
    [InlineData("Fast & Furious", "fast furious", true)]
    [InlineData("Furious and Fast", "fast furious", false)]
    [InlineData("Amélie", "amelie", true)]
    [InlineData("Spider-Man: Homecoming", "spider man", true)]
    [InlineData("WALL·E", "wall-e", true)]
    public void Words_match_whole_words_in_order(string title, string words, bool covers) =>
        Assert.Equal(covers, new TitleRule { Words = words }.Covers(new Title { Name = title }));

    [Fact]
    public void Words_also_match_the_original_title() =>
        Assert.True(new TitleRule { Words = "boot" }.Covers(new Title { Name = "The Submarine", OriginalName = "Das Boot" }));

    [Fact]
    public void Title_left_out()
    {
        var rules = new TitleRules { Match = [new() { Genre = "Horror" }], Without = [TitleRule.For(Insidious)] };
        Assert.Equal([StrangerThings.Name], new Catalog(All).Covered(rules).Select(c => c.Title.Name));
    }

    [Fact]
    public void Title_left_out_still_plays_by_date()
    {
        var clip = new ClipRules
        {
            Dates = [DateRule.Yearly(new(10, 24), new(11, 1))],
            Titles = new() { Match = [new() { Genre = "Horror" }], Without = [TitleRule.For(Insidious)] }
        };
        var selection = Selection.For([("Horror.mp4", clip)], PlayBefore.FilmsAndSeries, Insidious, new(2027, 10, 31));
        Assert.Equal(Reason.Date, selection.Reason);
        Assert.Single(selection.Candidates);
    }

    [Fact]
    public void Single_title_survives_a_new_item_id()
    {
        var moved = new Title { Id = "other", Name = "The Batman (2022)", Ids = Ids("tmdb", "414906") };
        Assert.True(TitleRule.For(Batman).Covers(moved));
    }

    [Fact]
    public void Single_title_is_a_film_or_a_series_not_both()
    {
        var sameNumber = new Title { Id = "9", Name = "A film", Ids = Ids("tmdb", "66732") };
        Assert.False(TitleRule.For(StrangerThings).Covers(sameNumber));
    }

    [Fact]
    public void Single_title_without_provider_ids_goes_by_its_item()
    {
        Assert.True(TitleRule.For(HomeVideo).Covers(HomeVideo));
        Assert.False(TitleRule.For(HomeVideo).Covers(new Title { Id = "10", Name = HomeVideo.Name }));
    }

    [Fact]
    public void Covered_titles_come_with_their_rules()
    {
        var genre = new TitleRule { Genre = "Horror" };
        var tag = new TitleRule { Tag = "horror" };
        var covered = new Catalog(All).Covered(new() { Match = [genre, tag] });
        Assert.Equal([genre, tag], covered.Single(c => c.Title == Insidious).Rules);
        Assert.Equal([genre], covered.Single(c => c.Title == StrangerThings).Rules);
    }
}
