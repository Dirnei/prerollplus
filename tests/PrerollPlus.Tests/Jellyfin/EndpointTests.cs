using System.Text.Json.Nodes;

namespace PrerollPlus.Tests.Jellyfin;

public sealed class EndpointTests(JellyfinServer server) : IClassFixture<JellyfinServer>
{
    public static TheoryData<string, string> Endpoints { get; } = new()
    {
        { "GET", "clips" }, { "PUT", "clips/Everyday.webm" }, { "POST", "clips?name=x.webm" }, { "DELETE", "clips/Everyday.webm" },
        { "GET", "browse" }, { "POST", "titles" }, { "GET", "titles/x" }, { "GET", "calendar" }, { "GET", "plays" },
        { "GET", "folder?path=/clips" }, { "PUT", "settings" }
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Only_administrators_are_let_in(string method, string path)
    {
        using var viewer = await server.SignInAsync("viewer");
        Assert.Equal(403, (await viewer.SendAsync(new(method), $"/PrerollPlus/{path}", new StringContent("{}"))).Status);
        using var nobody = new HttpClient { BaseAddress = server.Url };
        using var request = new HttpRequestMessage(new(method), $"/PrerollPlus/{path}") { Content = new StringContent("{}") };
        using var response = await nobody.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(401, (int)response.StatusCode);
    }

    [Fact]
    public async Task Settings_and_folder_check()
    {
        using var admin = await server.SignInAsync("admin");
        Assert.Equal("""{"clips":1,"writable":true}""", (await admin.GetAsync("/PrerollPlus/folder?path=/clips")).ToJsonString());
        Assert.Equal(400, (await admin.SendAsync(HttpMethod.Get, "/PrerollPlus/folder?path=/nowhere")).Status);
        Assert.Equal(400, (await admin.SendAsync(HttpMethod.Get, "/PrerollPlus/folder?path=clips")).Status);
        Assert.Equal(400, (await admin.SendAsync(HttpMethod.Put, "/PrerollPlus/settings", new StringContent("""{ "folder": "/nowhere" }"""))).Status);
        await admin.PutAsync("/PrerollPlus/settings", new { playBefore = "films" });
        Assert.Equal("films", (string)(await admin.GetAsync("/PrerollPlus/clips"))["playBefore"]!);
        await admin.PutAsync("/PrerollPlus/settings", new { playBefore = "filmsAndSeries" });
        Assert.Equal("/clips", (string)(await admin.GetAsync("/PrerollPlus/clips"))["folder"]!);
    }

    [Fact]
    public async Task Invalid_rules_are_refused()
    {
        using var admin = await server.SignInAsync("admin");
        Assert.Equal(400, (await admin.SendAsync(HttpMethod.Put, "/PrerollPlus/clips/Everyday.webm", new StringContent("""{ "dates": [{ "from": "99-99", "to": "01-01" }] }"""))).Status);
        Assert.Equal(404, (await admin.SendAsync(HttpMethod.Put, "/PrerollPlus/clips/Other.webm", new StringContent("{}"))).Status);
    }

    [Fact]
    public async Task Browse_preview_and_details()
    {
        using var admin = await server.SignInAsync("admin");
        var franchise = (await admin.GetAsync("/PrerollPlus/browse?by=franchise"))["items"]![0]!;
        Assert.Equal("""{"franchise":"The Fast and the Furious Collection","tmdb":9485}""", franchise["rule"]!.ToJsonString());
        Assert.Equal(2, (int)franchise["count"]!["films"]!);

        var found = (await admin.GetAsync("/PrerollPlus/browse?q=horror"))["items"]!.AsArray();
        Assert.Equal(["""{"genre":"Horror"}""", """{"words":"horror"}"""], found.Select(i => i!["rule"]!.ToJsonString()));

        using var response = await admin.Http.PostAsync("/PrerollPlus/titles", new StringContent("""{ "match": [{ "genre": "Horror" }, { "genre": "Thriller" }] }"""), TestContext.Current.CancellationToken);
        var covered = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.Equal(["Insidious", "Stranger Things", "The Batman"], covered["titles"]!.AsArray().Select(t => (string)t!["name"]!));
        Assert.Equal(2, covered["titles"]![0]!["rules"]!.AsArray().Count);
        Assert.Equal([1, 2], covered["counts"]!.AsArray().Select(c => (int)c!["films"]!));

        var details = await admin.GetAsync($"/PrerollPlus/titles/{(string)covered["titles"]![2]!["id"]!}");
        Assert.Equal("""{"title":"The Batman","ids":{"tmdb":"414906"}}""", details["rule"]!.ToJsonString());
        Assert.Equal("The Batman Collection", (string)details["franchises"]![0]!["name"]!);
        Assert.Equal(404, (await admin.SendAsync(HttpMethod.Get, "/PrerollPlus/titles/unknown")).Status);
    }

    [Fact]
    public async Task Calendar_and_what_plays()
    {
        using var admin = await server.SignInAsync("admin");
        var batman = await admin.FindAsync("Movie", "The Batman");
        await admin.SetRulesAsync("Everyday.webm", new { dates = new[] { new { from = "12-30", to = "01-07" } }, titles = new { match = new[] { new { words = "batman" } } } });
        try
        {
            var calendar = (await admin.GetAsync("/PrerollPlus/calendar?year=2027"))["calendar"]!;
            Assert.Equal("""[{"from":"2027-01-01","to":"2027-01-07"},{"from":"2027-12-30","to":"2027-12-31"}]""", calendar["rows"]![0]!["periods"]!.ToJsonString());

            async Task<string> ReasonAsync(string query) => (string)(await admin.GetAsync($"/PrerollPlus/plays?{query}"))["reason"]!;
            Assert.Equal("title", await ReasonAsync($"title={batman}&date=2027-06-01"));
            Assert.Equal("date", await ReasonAsync("date=2027-01-03"));
            Assert.Equal("everyday", await ReasonAsync("date=2027-06-01"));
        }
        finally
        {
            await admin.SetRulesAsync("Everyday.webm", new { });
        }
    }
}
