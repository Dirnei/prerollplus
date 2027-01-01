using System.Text.RegularExpressions;
using PrerollPlus.Core;
using static PrerollPlus.Tests.Library;

namespace PrerollPlus.Tests;

public sealed class RulesStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("prerollplus").FullName;
    private readonly RulesStore _store;

    public RulesStoreTests() => _store = new(_folder);

    private string FilePath => Path.Combine(_folder, RulesStore.FileName);

    public void Dispose() => Directory.Delete(_folder, true);

    private void WriteByHand(string json)
    {
        File.WriteAllText(FilePath, json);
        _store.Refresh();
    }

    private static string Clips(string clips) => $$"""{ "version": 1, "clips": { {{clips}} } }""";

    [Fact]
    public void Without_a_file_there_are_no_rules()
    {
        _store.Refresh();
        Assert.Empty(_store.Rules!.Clips);
        Assert.Null(_store.Problem);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Saved_rules_are_read_again()
    {
        var rules = new ClipRules
        {
            Off = true,
            Often = Often.Rarely,
            Dates = [DateRule.Yearly(new(10, 24), new(11, 1)), DateRule.AroundEaster(-14, 1)],
            Titles = new() { Match = [new() { Genre = "Horror" }, new() { Franchise = "Jäger & Co", Tmdb = 5 }], Without = [TitleRule.For(Insidious)] }
        };
        _store.Update(f => f.With("Horror.mp4", rules));

        var other = new RulesStore(_folder);
        other.Refresh();
        var read = other.Rules!.For("Horror.mp4");
        Assert.True(read.Off);
        Assert.Equal(Often.Rarely, read.Often);
        Assert.Equal(new MonthDay(10, 24), read.Dates[0].From);
        Assert.Equal([-14, 1], read.Dates[1].Easter!);
        Assert.Equal(rules.Titles.Match, read.Titles.Match);
        Assert.True(read.Titles.Without[0].Covers(Insidious));
        Assert.Contains("Jäger & Co", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal([FilePath], Directory.GetFiles(_folder));
    }

    [Fact]
    public void Off_and_on_keeps_the_rules()
    {
        _store.Update(f => f.With("a.mp4", Clip(new TitleRule { Genre = "Horror" }, new TitleRule { Tag = "x" })));
        _store.Update(f => f.With("a.mp4", f.For("a.mp4") with { Off = true }));
        _store.Update(f => f.With("a.mp4", f.For("a.mp4") with { Off = false }));
        Assert.Equal(2, _store.Rules!.For("a.mp4").Titles.Match.Count);
    }

    [Fact]
    public void Clip_without_its_last_rule_is_an_everyday_clip()
    {
        _store.Update(f => f.With("a.mp4", new() { Titles = new() { Match = [new() { Genre = "Horror" }], Without = [TitleRule.For(Insidious)] } }));
        _store.Update(f => f.With("a.mp4", f.For("a.mp4") with { Titles = f.For("a.mp4").Titles with { Match = [] } }));
        Assert.True(_store.Rules!.For("a.mp4").Everyday);
        Assert.Empty(_store.Rules.Clips);
    }

    [Fact]
    public void New_clips_play_normally_often() => Assert.Equal(Often.Normal, ClipRules.None.Often);

    [Fact]
    public void Changes_by_hand_take_effect_and_are_not_lost()
    {
        _store.Update(f => f.With("a.mp4", new() { Off = true }));
        File.WriteAllText(FilePath, Clips("""  "by hand.mp4": { "off": true }  """));
        _store.Update(f => f.With("b.mp4", new() { Off = true }));
        Assert.Equal(["b.mp4", "by hand.mp4"], _store.Rules!.Clips.Keys.Order());
    }

    [Theory]
    [InlineData("""{ "version": 1, "clips": { """)]
    [InlineData("""{ "version": 2 }""")]
    [InlineData("""{ "clips": {} }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "ofen": "rarely" } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "often": "sometimes" } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "dates": null } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "dates": [{ "from": "10-24" }] } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "dates": [{ "from": "13-01", "to": "13-02" }] } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "dates": [{ "easter": [1] }] } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "titles": { "match": [{ "genre": "Horror", "tag": "x" }] } } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "titles": { "match": [{ "words": "..." }] } } } }""")]
    [InlineData("""{ "version": 1, "clips": { "a.mp4": { "titles": { "match": [{ "title": "Insidious" }] } } } }""")]
    [InlineData("")]
    public void Damaged_file_is_kept_and_the_last_rules_apply(string damaged)
    {
        _store.Update(f => f.With("a.mp4", new() { Off = true }));
        WriteByHand(damaged);

        Assert.Contains("error", _store.Problem, StringComparison.Ordinal);
        Assert.True(_store.Rules!.For("a.mp4").Off);
        Assert.Throws<RulesNotSavedException>(() => _store.Update(f => f.With("b.mp4", new() { Off = true })));
        Assert.Equal(damaged, File.ReadAllText(FilePath));

        WriteByHand(Clips(string.Empty));
        Assert.Null(_store.Problem);
        Assert.Empty(_store.Rules.Clips);
    }

    [Fact]
    public void The_problem_names_the_line()
    {
        WriteByHand("{\n  \"version\": 1,\n  \"clips\": {\n    \"a.mp4\": { \"often\": \"sometimes\" }\n  }\n}");
        Assert.Contains("line 4", _store.Problem, StringComparison.Ordinal);
        WriteByHand("{\n  \"version\": 1,\n  \"clips\": {\n    \"a.mp4\": {\n      \"dates\": [{ \"from\": \"10-24\" }]\n    }\n  }\n}");
        Assert.Contains("line 5", _store.Problem, StringComparison.Ordinal);
        Assert.Contains("\"from\" and \"to\"", _store.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Damaged_at_the_start_means_no_rules_at_all()
    {
        WriteByHand("{");
        Assert.Null(_store.Rules);
        Assert.NotNull(_store.Problem);
    }

    [Fact]
    public void Folder_that_is_gone_for_a_while()
    {
        _store.Update(f => f.With("a.mp4", new() { Off = true }));
        var away = _folder + "-away";
        Directory.Move(_folder, away);
        _store.Refresh();
        Assert.NotNull(_store.Problem);
        Assert.True(_store.Rules!.For("a.mp4").Off);

        Directory.Move(away, _folder);
        _store.Refresh();
        Assert.Null(_store.Problem);
        Assert.True(_store.Rules.For("a.mp4").Off);
    }

    [Fact]
    public void The_example_in_the_documentation_is_valid()
    {
        var example = Regex.Match(File.ReadAllText(Repository.File("docs", "prerolls-json.md")), "```json\r?\n(.*?)```", RegexOptions.Singleline).Groups[1].Value;
        WriteByHand(example);
        Assert.Null(_store.Problem);
        Assert.Equal(["Christmas.mp4", "Easter.mp4", "Horror.mp4"], _store.Rules!.Clips.Keys.Order());
        Assert.Equal(6, _store.Rules.For("Horror.mp4").Titles.Match.Count);
    }
}
