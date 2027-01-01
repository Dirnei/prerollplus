namespace PrerollPlus.Tests.Jellyfin;

/// <summary>Rules against Jellyfin's own library, asked through its intros.</summary>
public sealed class SelectionInJellyfinTests(JellyfinServer server) : IClassFixture<JellyfinServer>, IAsyncLifetime
{
    private static readonly string Today = DateTime.UtcNow.ToString("MM-dd");
    private JellyfinUser _admin = null!;
    private JellyfinUser _viewer = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await server.SignInAsync("admin");
        _viewer = await server.SignInAsync("viewer");
        await server.ResetAsync(_admin);
        await server.RunAsync("cp /test/Short.webm /clips/Special.webm");
        await _admin.ReadyAsync("Special.webm");
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        _viewer.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<string?> PlaysBeforeAsync(string type, string name) => await _viewer.IntroAsync(await _viewer.FindAsync(type, name));

    private Task SetMatchAsync(params object[] match) => _admin.SetRulesAsync("Special.webm", new { titles = new { match } });

    [Fact]
    public async Task Genre_covers_films_and_episodes_of_the_series()
    {
        await SetMatchAsync(new { genre = "horror" });
        Assert.Equal("Special.webm", await PlaysBeforeAsync("Movie", "Insidious"));
        Assert.Equal("Special.webm", await PlaysBeforeAsync("Episode", "Chapter One"));
        Assert.Equal("Everyday.webm", await PlaysBeforeAsync("Movie", "The Breakfast Club"));
    }

    [Theory]
    [InlineData("""{ "franchise": "any language", "tmdb": 9485 }""", "Fast & Furious Presents: Hobbs & Shaw")]
    [InlineData("""{ "studio": "Blumhouse Productions" }""", "Insidious")]
    [InlineData("""{ "tag": "SUPERHERO" }""", "The Batman")]
    [InlineData("""{ "words": "batman" }""", "The Batman")]
    [InlineData("""{ "title": "x", "ids": { "tmdb": "2108" } }""", "The Breakfast Club")]
    public async Task Every_other_kind_of_rule(string rule, string film)
    {
        await SetMatchAsync(System.Text.Json.Nodes.JsonNode.Parse(rule)!);
        Assert.Equal("Special.webm", await PlaysBeforeAsync("Movie", film));
        Assert.Equal("Everyday.webm", await PlaysBeforeAsync("Movie", film == "Insidious" ? "The Batman" : "Insidious"));
    }

    [Fact]
    public async Task Title_left_out()
    {
        await _admin.SetRulesAsync("Special.webm", new
        {
            titles = new { match = new[] { new { genre = "Thriller" } }, without = new[] { new { title = "Insidious", ids = new { tmdb = "49018" } } } }
        });
        Assert.Equal("Special.webm", await PlaysBeforeAsync("Movie", "The Batman"));
        Assert.Equal("Everyday.webm", await PlaysBeforeAsync("Movie", "Insidious"));
    }

    [Fact]
    public async Task Films_only()
    {
        await _admin.PutAsync("/PrerollPlus/settings", new { playBefore = "films" });
        Assert.Null(await PlaysBeforeAsync("Episode", "Chapter One"));
        Assert.NotNull(await PlaysBeforeAsync("Movie", "Insidious"));
    }

    [Fact]
    public async Task No_clip_before_a_song() => Assert.Null(await PlaysBeforeAsync("Audio", "Song"));

    [Fact]
    public async Task Dates_and_switching_off()
    {
        await _admin.SetRulesAsync("Special.webm", new { dates = new[] { new { from = Today, to = Today } } });
        Assert.Equal("Special.webm", await PlaysBeforeAsync("Movie", "Insidious"));
        await _admin.SetRulesAsync("Special.webm", new { off = true, dates = new[] { new { from = Today, to = Today } } });
        Assert.Equal("Everyday.webm", await PlaysBeforeAsync("Movie", "Insidious"));
    }

    [Fact]
    public async Task User_whose_parental_controls_block_the_clip()
    {
        var policy = (await _admin.GetAsync($"/Users/{_viewer.Id}"))["Policy"]!;
        policy["BlockUnratedItems"] = new System.Text.Json.Nodes.JsonArray("Other");
        await _admin.PostAsync($"/Users/{_viewer.Id}/Policy", policy);
        try
        {
            Assert.Null(await PlaysBeforeAsync("Movie", "Insidious"));
        }
        finally
        {
            policy["BlockUnratedItems"] = new System.Text.Json.Nodes.JsonArray();
            await _admin.PostAsync($"/Users/{_viewer.Id}/Policy", policy);
        }

        Assert.NotNull(await PlaysBeforeAsync("Movie", "Insidious"));
    }

    [Fact]
    public async Task File_that_vanished_a_moment_ago()
    {
        await SetMatchAsync(new { words = "batman" });
        await server.RunAsync("rm /clips/Special.webm");
        Assert.NotEqual("Special.webm", await PlaysBeforeAsync("Movie", "The Batman"));
        await server.RunAsync("rm /clips/Everyday.webm && cp /test/Short.webm /tmp/x");
        Assert.Null(await PlaysBeforeAsync("Movie", "The Batman"));
        await server.RunAsync("cp /test/Short.webm /clips/Everyday.webm");
        await _admin.ReadyAsync("Everyday.webm");
    }

    [Fact]
    public async Task Preview_gives_the_same_answer_as_playback()
    {
        foreach (var rules in new object[]
        {
            new { },
            new { off = true },
            new { dates = new[] { new { from = Today, to = Today } } },
            new { titles = new { match = new[] { new { genre = "Thriller" } } } }
        })
        {
            await _admin.SetRulesAsync("Special.webm", rules);
            foreach (var (type, name) in new[] { ("Movie", "Insidious"), ("Movie", "The Breakfast Club"), ("Series", "Stranger Things") })
            {
                var plays = await _admin.GetAsync($"/PrerollPlus/plays?title={await _admin.FindAsync(type, name)}");
                var expected = plays["clips"]!.AsArray().Select(c => (string)c!["file"]!).Order();
                var item = type == "Series" ? await _viewer.FindAsync("Episode", "Chapter One") : await _viewer.FindAsync(type, name);
                var seen = new HashSet<string>();
                for (var i = 0; i < 30; i++)
                {
                    seen.Add((await _viewer.IntroAsync(item))!);
                }

                Assert.Equal(expected, seen.Order());
            }
        }
    }

    [Fact]
    public async Task Film_added_later_is_covered()
    {
        var match = new { match = new[] { new { genre = "Western" } } };
        async Task<int> CoveredAsync()
        {
            using var response = await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(_admin.Http, "/PrerollPlus/titles", match);
            return System.Text.Json.Nodes.JsonNode.Parse(await response.Content.ReadAsStringAsync())!["titles"]!.AsArray().Count;
        }

        Assert.Equal(0, await CoveredAsync());
        await server.RunAsync("""
            d="/media/movies/Unforgiven (1992)"; mkdir "$d" && cp /test/Short.webm "$d/Unforgiven (1992).webm" &&
            echo "<movie><title>Unforgiven</title><genre>Western</genre></movie>" > "$d/Unforgiven (1992).nfo"
            """);
        await _admin.PostAsync("/Library/Refresh");
        await Eventually.TrueAsync(async () => await CoveredAsync() == 1);
    }
}
