using System.Diagnostics;
using System.Text.Json;
using PrerollPlus.Core;
using static PrerollPlus.Tests.Library;

namespace PrerollPlus.Tests;

public sealed class CatalogTests
{
    private readonly Catalog _catalog = new(All);

    [Fact]
    public void Kinds_are_listed_by_how_much_they_cover()
    {
        Assert.Equal(["Action", "Horror", "Thriller", "Comedy", "Crime"], _catalog.Browse("genre", null).Items.Select(c => c.Name));
        Assert.Equal(new Count(1, 1), _catalog.Browse("genre", "horror").Items.Single().Count);
        Assert.Equal(All.Length, _catalog.Browse("title", "").Total);
    }

    [Fact]
    public void Search_finds_every_kind_and_offers_the_words_last()
    {
        var found = _catalog.Browse("all", "fast").Items;
        Assert.Equal("The Fast and the Furious", found[0].Rule.Franchise);
        Assert.Contains(found, c => c.Rule.Title == FastFive.Name);
        Assert.DoesNotContain(found, c => c.Rule.Title == BreakfastClub.Name);
        Assert.Equal(new TitleRule { Words = "fast" }, found[^1].Rule);
        Assert.Equal(new Count(2, 0), found[^1].Count);
    }

    [Fact]
    public void Franchise_is_found_by_the_name_of_a_film() =>
        Assert.Equal("The Fast and the Furious", _catalog.Browse("franchise", "hobbs").Items.Single().Name);

    [Theory]
    [InlineData("all", "f")]
    [InlineData("genre", "&")]
    public void Too_little_to_search_for(string by, string text) => Assert.Empty(_catalog.Browse(by, text).Items);

    [Fact]
    public void A_title_is_described_by_all_it_can_be_added_by()
    {
        var details = _catalog.Describe(Insidious);
        Assert.Equal(["Horror", "Thriller"], details.Genres.Select(v => v.Name));
        Assert.Equal(new Count(1, 1), details.Genres[0].Count);
        Assert.Empty(details.Franchises);
    }

    [Fact]
    public void Five_thousand_titles_are_quick()
    {
        var titles = Enumerable.Range(0, 5000).Select(i => new Title
        {
            Id = $"{i}", Name = $"Title number {i}", OriginalName = $"Títle {i}", Genres = [$"Genre {i % 20}", "Drama"],
            Studios = [$"Studio {i % 700}"], Tags = [.. Enumerable.Range(0, 15).Select(t => $"Tag {(i * 7 + t * 131) % 4000}")],
            Franchise = i % 5 == 0 ? $"Franchise {i / 20}" : null, Ids = Ids("tmdb", $"{i}")
        }).ToList();
        var watch = Stopwatch.StartNew();
        var catalog = new Catalog(titles);
        JsonSerializer.SerializeToUtf8Bytes(catalog.Browse("all", "title 12"), RulesJson.Options);
        JsonSerializer.SerializeToUtf8Bytes(catalog.Covered(new() { Match = [new() { Genre = "Drama" }, new() { Words = "number" }] }), RulesJson.Options);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 1000);
    }
}
