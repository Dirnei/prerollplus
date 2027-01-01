using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>The page for adding titles, and every page with the keyboard alone and on a phone.</summary>
public sealed class TitlesPageTests(JellyfinServer server) : IClassFixture<JellyfinServer>, IAsyncLifetime
{
    private const string File = "Everyday.webm";
    private const string Titles = $"&view=titles&clip={File}";

    private JellyfinUser _admin = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await server.SignInAsync("admin");
        await server.ResetAsync(_admin);
    }

    public ValueTask DisposeAsync()
    {
        _admin.Dispose();
        return ValueTask.CompletedTask;
    }

    private static ILocator Results(Pages pages) => pages.Root.Locator(".names button span");

    private static Task ChooseAsync(Pages pages, string name) => pages.Root.Locator(".names button").Filter(new() { Has = pages.Browser.GetByText(name, new() { Exact = true }) }).ClickAsync();

    [Fact]
    public async Task Looking_changes_nothing_and_adding_does()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync($"&view=clip&clip={File}", "Everyday");
        await pages.Link("Add titles").ClickAsync();
        await pages.SeeAsync("Titles for Everyday");
        await ChooseAsync(pages, "Thriller");
        await Expect(pages.Root.Locator(".preview .cover")).ToHaveCountAsync(2);
        await pages.Link("Back to Everyday").ClickAsync();
        await pages.SeeAsync("Everyday");
        await Expect(pages.Main).ToContainTextAsync("No rules, so this clip plays any time");
        await Pages.StoredAsync(_admin, File, "{}");

        await pages.Link("Add titles").ClickAsync();
        await ChooseAsync(pages, "Thriller");
        await pages.Button("Add").ClickAsync();
        await Expect(pages.Button("Remove")).ToBeVisibleAsync();
        await Expect(pages.Root.Locator(".together")).ToContainTextAsync("Together: 2 films");
        await Pages.StoredAsync(_admin, File, """{ "titles": { "match": [{ "genre": "Thriller" }] } }""");
        await pages.Button("Remove").ClickAsync();
        await Expect(pages.Button("Add")).ToBeVisibleAsync();
        await Pages.StoredAsync(_admin, File, "{}");
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Searching_finds_every_kind()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync(Titles, "Titles for Everyday");
        await pages.Root.GetByLabel("Find titles to add").FillAsync("fast");
        await Expect(Results(pages)).ToContainTextAsync(["The Fast and the Furious Collection", "Anything with \"fast\" in the title"]);
        await Pages.StoredAsync(_admin, File, "{}");

        await pages.Root.GetByLabel("Find titles to add").FillAsync("batman");
        await ChooseAsync(pages, "The Batman");
        await pages.Button("Add").ClickAsync();
        await Expect(pages.Button("Remove The Batman")).ToBeVisibleAsync();
        var rule = (await _admin.ClipAsync(File))!["rules"]!["titles"]!["match"]![0]!;
        Assert.Equal("The Batman", (string?)rule["title"]);
        Assert.NotNull(rule["ids"]);
        pages.HasNoErrors();
    }

    [Fact]
    public async Task List_and_posters_scroll_on_their_own()
    {
        await server.RunAsync("""
            for i in $(seq 1 40); do d="/media/movies/Many $i (2000)"; mkdir -p "$d"; cp /test/Short.webm "$d/Many $i (2000).webm"
            echo "<movie><title>Many $i</title><tag>many</tag><genre>Genre $i</genre></movie>" > "$d/Many $i (2000).nfo"; done
            """);
        try
        {
            await _admin.PostAsync("/Library/Refresh");
            await Eventually.TrueAsync(async () => (int)(await _admin.GetAsync("/PrerollPlus/browse?by=tag&q=many"))["items"]!.AsArray().Select(i => i!["count"]!["films"]!).FirstOrDefault(0)! == 40);

            var pages = await Pages.OpenAsync(server, _admin, 1100, 600);
            await pages.GoAsync(Titles, "Titles for Everyday");
            await pages.Root.Locator(".names").EvaluateAsync("e => e.scrollTop = 100");
            await pages.Button("Tags").ClickAsync();
            await ChooseAsync(pages, "many");
            await Expect(pages.Root.Locator(".preview .cover")).ToHaveCountAsync(40);
            await pages.Button("Genres").ClickAsync();
            await Expect(Results(pages)).ToHaveCountAsync(46);
            await pages.Root.Locator(".names").EvaluateAsync("e => e.scrollTop = 100");

            await pages.Root.Locator(".preview .cover").First.HoverAsync();
            await pages.Browser.Mouse.WheelAsync(0, 300);
            await Expect(pages.Root.Locator(".preview .cover").First).Not.ToBeInViewportAsync();
            await Expect(pages.Button("Add")).ToBeInViewportAsync(new() { Ratio = 1 });
            Assert.Equal(100, await pages.Root.Locator(".names").EvaluateAsync<int>("e => e.scrollTop"));
            Assert.Equal(0, await pages.Browser.EvaluateAsync<int>("() => scrollY"));
            pages.HasNoErrors();
        }
        finally
        {
            await server.RunAsync("rm -r /media/movies/Many*");
            await _admin.PostAsync("/Library/Refresh");
            await Eventually.TrueAsync(async () => (int)(await _admin.GetAsync("/PrerollPlus/browse?by=tag&q=many"))["total"]! == 0);
        }
    }

    [Fact]
    public async Task Keyboard_alone()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        var keyboard = pages.Browser.Keyboard;

        // Presses Tab until the element has the focus, which must then be visible.
        async Task TabToAsync(ILocator target)
        {
            await Expect(target).ToBeVisibleAsync();
            for (var i = 0; i < 80 && !await target.EvaluateAsync<bool>("e => e === document.activeElement"); i++)
            {
                await keyboard.PressAsync("Tab");
            }

            await Expect(target).ToBeFocusedAsync();
            Assert.NotEqual("none", await target.EvaluateAsync<string>("e => getComputedStyle(e.matches('.seg input, .switch input') ? e.parentElement.querySelector('i') ?? e.parentElement : e).outlineStyle"));
        }

        await pages.GoAsync("", "Overview");
        await TabToAsync(pages.Link("Everyday"));
        await keyboard.PressAsync("Enter");
        await pages.SeeAsync("Everyday");

        await TabToAsync(pages.Root.GetByRole(AriaRole.Switch));
        await keyboard.PressAsync("Space");
        await Pages.StoredAsync(_admin, File, """{ "off": true }""");
        await keyboard.PressAsync("Space");
        await Pages.StoredAsync(_admin, File, "{}");

        await TabToAsync(pages.Root.Locator("summary"));
        await keyboard.PressAsync("Enter");
        await TabToAsync(pages.Button("New Year"));
        await keyboard.PressAsync("Enter");
        await Pages.StoredAsync(_admin, File, """{ "dates": [{ "from": "12-30", "to": "01-07" }] }""");
        await TabToAsync(pages.Root.GetByLabel("Last day"));
        await keyboard.PressAsync("ArrowUp");
        await Pages.StoredAsync(_admin, File, """{ "dates": [{ "from": "12-30", "to": "01-08" }] }""");
        await TabToAsync(pages.Root.GetByRole(AriaRole.Radio, new() { Name = "Normal" }));
        await keyboard.PressAsync("ArrowRight");
        await Pages.StoredAsync(_admin, File, """{ "often": "often", "dates": [{ "from": "12-30", "to": "01-08" }] }""");

        await pages.Browser.ReloadAsync();
        await pages.SeeAsync("Everyday");
        await TabToAsync(pages.Link("Add titles"));
        await keyboard.PressAsync("Enter");
        await pages.SeeAsync("Titles for Everyday");
        await TabToAsync(pages.Root.Locator(".names button").Filter(new() { HasText = "Horror" }));
        await keyboard.PressAsync("Enter");
        await TabToAsync(pages.Button("Add"));
        await keyboard.PressAsync("Enter");
        await Expect(pages.Button("Remove")).ToBeFocusedAsync();
        await TabToAsync(pages.Button("Insidious"));
        await keyboard.PressAsync("Enter");
        await TabToAsync(pages.Button("Leave out Insidious"));
        await keyboard.PressAsync("Enter");
        await pages.SaysAsync("Left out");
        await TabToAsync(pages.Button("Undo"));

        await pages.GoAsync("&view=clips", "Clips");
        await TabToAsync(pages.Button("Add clips"));
        await TabToAsync(pages.Button($"Delete {File}"));
        await keyboard.PressAsync("Enter");
        await Expect(pages.Button("Cancel")).ToBeFocusedAsync();
        await keyboard.PressAsync("Escape");
        await Expect(pages.Button($"Delete {File}")).ToBeFocusedAsync();

        await pages.Browser.GotoAsync(Pages.Address("&view=calendar"));
        await TabToAsync(pages.Root.Locator("a.bar").First);
        await TabToAsync(pages.Root.GetByLabel("If someone starts"));
        await TabToAsync(pages.Button("Today"));
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Nothing_is_cut_off_on_a_phone()
    {
        await _admin.SetRulesAsync(File, new
        {
            dates = new object[] { new { from = "09-30", to = "12-26" }, new { easter = new[] { -14, 1 } } },
            titles = new { match = new object[] { new { genre = "Horror" }, new { franchise = "The Fast and the Furious Collection" }, new { studio = "Blumhouse Productions" } } }
        });
        var pages = await Pages.OpenAsync(server, _admin, 400, 800);
        foreach (var (query, heading) in new[]
        {
            ("", "Overview"), ("&view=clips", "Clips"), ($"&view=clip&clip={File}", "Everyday"), (Titles, "Titles for Everyday"),
            ("&view=calendar", $"Calendar {DateTime.Now.Year}")
        })
        {
            await pages.GoAsync(query, heading);
            await pages.Browser.WaitForLoadStateAsync(LoadState.NetworkIdle);
            if (query == Titles)
            {
                await ChooseAsync(pages, "Thriller");
                await pages.Button("Insidious").ClickAsync();
                await Expect(pages.Root.Locator(".full")).ToBeVisibleAsync();
            }

            // Only the year of the calendar may be wider, it scrolls.
            var cutOff = await pages.Root.EvaluateAsync<string[]>("""
                root => [...root.querySelectorAll('*')]
                    .filter(e => e.checkVisibility() && !e.closest('.cal, .unseen, thead, option, datalist, svg') && !e.matches('input[type=radio], input[type=checkbox]'))
                    .filter(e => { const box = e.getBoundingClientRect(); return box.width && (box.left < 0 || box.right > innerWidth + 0.5); })
                    .map(e => e.outerHTML.slice(0, 120))
                """);
            Assert.Empty(cutOff);
            Assert.True(await pages.Browser.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), query);
        }

        pages.HasNoErrors();
    }
}
