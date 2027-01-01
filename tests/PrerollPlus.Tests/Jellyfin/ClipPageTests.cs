using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>The page of a clip and the Calendar.</summary>
public sealed class ClipPageTests(JellyfinServer server) : IClassFixture<JellyfinServer>, IAsyncLifetime
{
    private const string File = "Everyday.webm";

    private JellyfinUser _admin = null!;
    private Pages _pages = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await server.SignInAsync("admin");
        await server.ResetAsync(_admin);
        _pages = await Pages.OpenAsync(server, _admin);
    }

    public async ValueTask DisposeAsync()
    {
        await _pages.Browser.Context.DisposeAsync();
        _admin.Dispose();
    }

    private Task OpenAsync() => _pages.GoAsync($"&view=clip&clip={File}", "Everyday");

    private Task StoredAsync(string rules) => Pages.StoredAsync(_admin, File, rules);

    private async Task AddDatesAsync(string name)
    {
        await _pages.Root.Locator("summary").ClickAsync();
        await _pages.Button(name).ClickAsync();
    }

    [Fact]
    public async Task Dates()
    {
        await OpenAsync();
        await Expect(_pages.Main).ToContainTextAsync("No rules, so this clip plays any time");
        await _pages.Root.Locator("summary").ClickAsync();
        await Expect(_pages.Root.Locator(".menu button")).ToHaveTextAsync(["Christmas", "New Year", "Easter", "Halloween", "Own dates"]);
        await _pages.Browser.Keyboard.PressAsync("Escape");
        await Expect(_pages.Button("Christmas")).ToBeHiddenAsync();

        await AddDatesAsync("Christmas");
        await StoredAsync("""{ "dates": [{ "from": "12-01", "to": "12-26" }] }""");
        await _pages.Root.GetByLabel("Last day").FillAsync("31");
        await _pages.Root.GetByLabel("Last day").PressAsync("Tab");
        await StoredAsync("""{ "dates": [{ "from": "12-01", "to": "12-31" }] }""");
        await _pages.Root.GetByLabel("Last month").SelectOptionAsync("February");
        await StoredAsync("""{ "dates": [{ "from": "12-01", "to": "02-29" }] }""");
        await Expect(_pages.Root.GetByLabel("Last day")).ToHaveValueAsync("29");

        await _pages.Button("Remove 1 Dec to 29 Feb").ClickAsync();
        await StoredAsync("{}");
        await AddDatesAsync("Easter");
        await _pages.Root.GetByLabel("Days before Easter").FillAsync("7");
        await _pages.Root.GetByLabel("Days before Easter").PressAsync("Tab");
        await StoredAsync("""{ "dates": [{ "easter": [-7, 1] }] }""");
        _pages.HasNoErrors();
    }

    [Fact]
    public async Task Switch_and_how_often()
    {
        await _admin.SetRulesAsync(File, new { dates = new[] { new { from = "01-01", to = "12-31" } } });
        await OpenAsync();
        await _pages.Root.GetByText("Often", new() { Exact = true }).ClickAsync();
        await StoredAsync("""{ "often": "often", "dates": [{ "from": "01-01", "to": "12-31" }] }""");
        await _pages.Root.Locator(".switch").ClickAsync();
        await Expect(_pages.Main).ToContainTextAsync("This clip is off and never plays");
        await StoredAsync("""{ "off": true, "often": "often", "dates": [{ "from": "01-01", "to": "12-31" }] }""");
        await _pages.Root.Locator(".switch").ClickAsync();
        await StoredAsync("""{ "often": "often", "dates": [{ "from": "01-01", "to": "12-31" }] }""");
        _pages.HasNoErrors();
    }

    [Fact]
    public async Task Poster_shows_why_and_can_be_left_out()
    {
        await _admin.SetRulesAsync(File, new { titles = new { match = new[] { new { genre = "Horror" } } } });
        await OpenAsync();
        await Expect(_pages.Main.GetByRole(AriaRole.Heading, new() { Name = "Plays before 1 film and 1 series" })).ToBeVisibleAsync();
        await _pages.Button("Insidious").ClickAsync();
        var details = _pages.Main.Locator(".full");
        await Expect(details).ToContainTextAsync("2010, Horror titles");
        await Expect(_pages.Button("Add genre Horror")).ToBeDisabledAsync();
        await Expect(details).ToContainTextAsync("Blumhouse Productions (1)");

        await _pages.Button("Add genre Thriller").ClickAsync();
        await StoredAsync("""{ "titles": { "match": [{ "genre": "Horror" }, { "genre": "Thriller" }] } }""");
        await Expect(_pages.Main.GetByRole(AriaRole.Heading, new() { Name = "Plays before 2 films and 1 series" })).ToBeVisibleAsync();

        await _pages.Button("Leave out Insidious").ClickAsync();
        await _pages.SaysAsync("Left out");
        await Expect(_pages.Button("Insidious")).ToHaveCountAsync(0);
        await _pages.Button("Put back Insidious").ClickAsync();
        await Expect(_pages.Button("Insidious")).ToBeVisibleAsync();
        await StoredAsync("""{ "titles": { "match": [{ "genre": "Horror" }, { "genre": "Thriller" }] } }""");
        _pages.HasNoErrors();
    }

    [Fact]
    public async Task Undo()
    {
        await _admin.SetRulesAsync(File, new { titles = new { match = new[] { new { genre = "Horror" } } } });
        await OpenAsync();
        await _pages.Button("Remove Horror titles").ClickAsync();
        await StoredAsync("{}");
        await _pages.Button("Undo").ClickAsync();
        await StoredAsync("""{ "titles": { "match": [{ "genre": "Horror" }] } }""");
        await Expect(_pages.Button("Remove Horror titles")).ToBeVisibleAsync();
        await _pages.SaysAsync("Undone");
    }

    [Fact]
    public async Task Failed_save_shows_what_is_stored()
    {
        await _admin.SetRulesAsync(File, new { titles = new { match = new[] { new { genre = "Horror" } } } });
        await OpenAsync();
        await server.RunAsync("echo '{ oops' > /clips/prerolls.json");
        await _pages.Button("Remove Horror titles").ClickAsync();
        await _pages.SaysAsync("Not saved.");
        await Expect(_pages.Button("Undo")).ToBeHiddenAsync();
        await Expect(_pages.Button("Remove Horror titles")).ToBeVisibleAsync();

        await _pages.Root.Locator(".switch").ClickAsync();
        await _pages.SaysAsync("line 1");
        await Expect(_pages.Root.GetByRole(AriaRole.Switch)).ToBeCheckedAsync();
        Assert.Equal("{ oops", await server.RunAsync("cat /clips/prerolls.json"));
        _pages.HasNoErrors();
    }

    [Fact]
    public async Task Calendar_across_new_year()
    {
        await server.RunAsync("for n in Party Bat; do cp /test/Short.webm /clips/$n.webm; done; touch -d '1 hour ago' /clips/*.webm");
        await _admin.ReadyAsync("Party.webm");
        await _admin.ReadyAsync("Bat.webm");
        await _admin.SetRulesAsync("Party.webm", new { dates = new[] { new { from = "12-30", to = "01-07" } } });
        await _admin.SetRulesAsync("Bat.webm", new { titles = new { match = new[] { new { franchise = "The Batman Collection" } } } });
        await _pages.Browser.GotoAsync(Pages.Address("&view=calendar"));
        var date = _pages.Root.GetByLabel("on", new() { Exact = true });
        var answer = _pages.Root.Locator(".answer");

        await date.FillAsync("2027-12-31");
        await _pages.SeeAsync("Calendar 2027");
        await Expect(answer).ToHaveTextAsync("Party plays");
        await Expect(_pages.Root.Locator(".why")).ToContainTextAsync("30 Dec to 7 Jan");
        await Expect(_pages.Link("Party, 1 Jan to 7 Jan")).ToBeVisibleAsync();
        await Expect(_pages.Link("Party, 30 Dec to 31 Dec")).ToBeVisibleAsync();
        await Expect(_pages.Root.Locator(".undated b")).ToHaveTextAsync(["Bat"]);

        await _pages.Root.GetByLabel("If someone starts").FillAsync("The Batman");
        await Expect(answer).ToHaveTextAsync("Bat plays");
        await Expect(_pages.Root.Locator(".why")).ToContainTextAsync("The Batman Collection");

        // The middle of the year, where only the everyday clip is left for other films.
        await _pages.Root.GetByLabel("If someone starts").FillAsync("Insidious");
        await Expect(answer).ToHaveTextAsync("Party plays");
        var track = (await _pages.Root.Locator(".track").First.BoundingBoxAsync())!;
        await _pages.Browser.Mouse.ClickAsync(track.X + (track.Width / 2), track.Y + (track.Height / 2));
        await Expect(date).ToHaveValueAsync("2027-07-02");
        await Expect(answer).ToHaveTextAsync("Everyday plays");

        await _pages.Link("Party, 1 Jan to 7 Jan").ClickAsync();
        await _pages.SeeAsync("Party");
        await Expect(_pages.Link("Back to calendar")).ToBeVisibleAsync();
        _pages.HasNoErrors();
    }
}
