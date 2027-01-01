using System.Text.Json.Nodes;
using Microsoft.Playwright;

namespace PrerollPlus.Tests.Jellyfin;

public sealed class PlaybackTests(JellyfinServer server) : IClassFixture<JellyfinServer>
{
    private const long ThreeMinutes = 3 * TimeSpan.TicksPerMinute;

    [Fact]
    public async Task Plugin_is_active()
    {
        using var admin = await server.SignInAsync("admin");
        var plugins = (await admin.GetAsync("/Plugins")).AsArray();
        Assert.Equal("Active", (string)plugins.Single(p => (string)p!["Name"]! == "PrerollPlus")!["Status"]!);
    }

    [Theory]
    [InlineData("Movie", "Insidious")]
    [InlineData("Episode", "Chapter One")]
    public async Task Clip_is_the_intro_and_Jellyfin_knows_its_streams(string type, string name)
    {
        using var viewer = await server.SignInAsync("viewer");
        var intro = await IntroAsync(viewer, await viewer.FindAsync(type, name));

        Assert.Equal("/clips/Everyday.webm", (string)intro["MediaSources"]![0]!["Path"]!);
        Assert.NotEmpty(intro["MediaSources"]![0]!["MediaStreams"]!.AsArray());
        Assert.InRange((long)intro["RunTimeTicks"]!, 2 * ThreeMinutes, 2 * ThreeMinutes + TimeSpan.TicksPerSecond);
        Assert.NotNull(intro["ImageTags"]!["Primary"]);
    }

    [Fact]
    public async Task Clip_is_hidden_and_survives_a_scan_and_a_restart()
    {
        string clip;
        using (var admin = await server.SignInAsync("admin"))
        using (var viewer = await server.SignInAsync("viewer"))
        {
            var film = await admin.FindAsync("Movie", "Insidious");
            clip = (string)(await IntroAsync(admin, film))["Id"]!;
            foreach (var user in new[] { admin, viewer })
            {
                await WatchHalfAsync(user, clip);
                await WatchHalfAsync(user, film);
                await AssertHiddenAsync(user, clip, film);
            }

            await ScanAsync(admin);
            await AssertHiddenAsync(viewer, clip, film);
        }

        // A file this new would otherwise count as still being copied.
        await server.RunAsync("touch /clips/Everyday.webm");
        using (var admin = await server.SignInAsync("admin"))
        {
            await admin.GetAsync("/PrerollPlus/clips");
            await admin.ReadyAsync("Everyday.webm");
        }

        await server.RestartAsync();

        foreach (var name in new[] { "admin", "viewer" })
        {
            using var user = await server.SignInAsync(name);
            var film = await user.FindAsync("Movie", "Insidious");
            await AssertHiddenAsync(user, clip, film);
            Assert.Equal(clip, (string)(await IntroAsync(user, film))["Id"]!);
            using var stream = await user.Http.GetAsync($"/Videos/{clip}/stream?static=true", HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
            Assert.True(stream.IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task Web_client_plays_the_clip_and_then_the_film()
    {
        using var viewer = await server.SignInAsync("viewer");
        var film = await viewer.FindAsync("Movie", "The Breakfast Club");
        var clip = (string)(await IntroAsync(viewer, film))["Id"]!;
        var page = await server.OpenBrowserAsync(viewer);

        await page.GotoAsync($"/web/#/details?id={film}&serverId={viewer.ServerId}");
        await page.Locator(".btnPlay:visible").First.ClickAsync();

        await PlaysAsync(page, clip);
        await page.EvaluateAsync("() => { const v = document.querySelector('video'); v.currentTime = v.duration - 1; }");
        await PlaysAsync(page, film);
    }

    private static Task PlaysAsync(IPage page, string id) => page.WaitForFunctionAsync(
        "id => { const v = document.querySelector('video'); return v && v.currentSrc.replaceAll('-', '').includes(id) && v.currentTime > 0 && !v.paused; }",
        id);

    private static async Task<JsonNode> IntroAsync(JellyfinUser user, string item) =>
        Assert.Single((await user.GetAsync($"/Items/{item}/Intros"))["Items"]!.AsArray())!;

    private static async Task WatchHalfAsync(JellyfinUser user, string item)
    {
        await user.PostAsync("/Sessions/Playing", new { ItemId = item });
        await user.PostAsync("/Sessions/Playing/Stopped", new { ItemId = item, PositionTicks = ThreeMinutes });
    }

    /// <summary>Checks every list a user sees; the half-watched film shows that the list works.</summary>
    private static async Task AssertHiddenAsync(JellyfinUser user, string clip, string film)
    {
        var resume = await user.GetIdsAsync("/UserItems/Resume");
        Assert.Contains(film, resume);
        Assert.DoesNotContain(clip, resume);

        var latest = await user.GetIdsAsync("/Items/Latest?groupItems=false&limit=50");
        Assert.Contains(film, latest);
        Assert.DoesNotContain(clip, latest);

        var all = await user.GetIdsAsync("/Items?recursive=true");
        Assert.Contains(film, all);
        Assert.DoesNotContain(clip, all);

        foreach (var search in new[] { "/Items?recursive=true&searchTerm=", "/Items?recursive=true&mediaTypes=Video&searchTerm=", "/Search/Hints?searchTerm=" })
        {
            Assert.Contains(film, await user.GetIdsAsync(search + "Insidious"));
            Assert.Empty(await user.GetIdsAsync(search + "Everyday"));
        }
    }

    private static async Task ScanAsync(JellyfinUser admin)
    {
        async Task<JsonNode> TaskAsync() => (await admin.GetAsync("/ScheduledTasks")).AsArray().Single(t => (string)t!["Key"]! == "RefreshLibrary")!;
        static string? End(JsonNode task) => (string?)task["LastExecutionResult"]?["EndTimeUtc"];

        var before = End(await TaskAsync());
        await admin.PostAsync("/Library/Refresh");
        await Eventually.TrueAsync(async () => End(await TaskAsync()) is { } end && end != before);
    }
}
