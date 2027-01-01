using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>The frame, the folder question, Overview and Clips.</summary>
public sealed class PagesTests(JellyfinServer server) : IClassFixture<JellyfinServer>, IAsyncLifetime
{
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

    private async Task<FilePayload> FileAsync(string name) => new() { Name = name, MimeType = "video/webm", Buffer = await server.ReadFileAsync("/test/Short.webm") };

    [Fact]
    public async Task Views_have_their_own_address()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.Browser.GotoAsync("/web/#/dashboard");
        await pages.Browser.GetByRole(AriaRole.Link, new() { Name = "PrerollPlus" }).ClickAsync();
        await pages.SeeAsync("Overview");

        await pages.Link("Everyday").ClickAsync();
        await pages.SeeAsync("Everyday");
        await pages.Browser.ReloadAsync();
        await pages.SeeAsync("Everyday");
        await pages.Browser.GoBackAsync();
        await pages.SeeAsync("Overview");
        await pages.Link("Clips").ClickAsync();
        await pages.SeeAsync("Clips");
        await pages.Browser.GoBackAsync();
        await pages.SeeAsync("Overview");
        await pages.Browser.GoForwardAsync();
        await pages.SeeAsync("Clips");
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Plugin_list_shows_the_logo()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        var image = pages.Browser.WaitForResponseAsync(r => r.Url.Contains("/Plugins/6b0c3a527d0f4f0e9a3d2f6f4c1b8e57/", StringComparison.OrdinalIgnoreCase) && r.Url.EndsWith("/Image", StringComparison.Ordinal));
        await pages.Browser.GotoAsync("/web/#/dashboard/plugins");
        Assert.Equal(200, (await image).Status);
        Assert.Equal("image/png", (await image).Headers["content-type"]);
    }

    [Fact]
    public async Task Rest_of_the_dashboard_looks_the_same()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        var page = pages.Browser;
        async Task<byte[]> SettingsAsync()
        {
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Resume", Exact = true }).First).ToBeVisibleAsync();
            await page.Mouse.MoveAsync(0, 0);
            await page.EvaluateAsync("() => document.activeElement?.blur()");
            await page.WaitForTimeoutAsync(1000);
            return await page.ScreenshotAsync(new() { Animations = ScreenshotAnimations.Disabled });
        }

        await page.GotoAsync("/web/#/dashboard/playback/resume");
        var before = await SettingsAsync();
        await pages.GoAsync("", "Overview");
        await page.GoBackAsync();
        Assert.Equal(before, await SettingsAsync());
    }

    [Fact]
    public async Task First_visit_asks_for_the_folder()
    {
        await _admin.PostAsync("/Plugins/6b0c3a527d0f4f0e9a3d2f6f4c1b8e57/Configuration", new { ClipsFolder = "" });
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync("", "Choose the folder with your clips");
        var field = pages.Root.GetByLabel("Folder with the clips, as Jellyfin sees it");

        await field.FillAsync("/nowhere");
        await field.PressAsync("Enter");
        await Expect(pages.Root.Locator(".result")).ToContainTextAsync("/nowhere");
        await Expect(pages.Button("Use this folder")).ToBeDisabledAsync();

        await field.FillAsync("/clips");
        await pages.Button("Look inside").ClickAsync();
        await Expect(pages.Root.Locator(".result")).ToHaveTextAsync("1 clip found.");
        Assert.Equal("", (string?)(await _admin.GetAsync("/PrerollPlus/clips"))["folder"]);

        await pages.Button("Use this folder").ClickAsync();
        await pages.SeeAsync("Overview");
        await Expect(pages.Link("Everyday")).ToBeVisibleAsync();
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Overview_groups_clips_by_their_rules()
    {
        await server.RunAsync("for n in A B C; do cp -p /test/Short.webm /clips/$n.webm; done; touch -d '1 hour ago' /clips/*.webm");
        foreach (var name in new[] { "A.webm", "B.webm", "C.webm" })
        {
            await _admin.ReadyAsync(name);
        }

        await _admin.SetRulesAsync("A.webm", new { dates = new[] { new { from = "01-01", to = "12-31" } }, titles = new { match = new[] { new { genre = "Horror" } } } });
        await _admin.SetRulesAsync("B.webm", new { off = true, titles = new { match = new[] { new { genre = "Horror" } } } });
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync("", "Overview");

        ILocator Group(string name) => pages.Main.Locator("section", new() { Has = pages.Browser.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true }) }).Locator(".clip > b");
        await Expect(Group("Any time")).ToHaveTextAsync(["C", "Everyday"]);
        await Expect(Group("Calendar")).ToHaveTextAsync(["A"]);
        await Expect(Group("Genres")).ToHaveTextAsync(["A"]);
        await Expect(Group("Off")).ToHaveTextAsync(["B"]);
        await Expect(pages.Main).ToContainTextAsync("Today: A plays.");
        await Expect(pages.Main.GetByText("Plays today")).ToHaveCountAsync(2);

        await pages.Root.GetByLabel("Play clips before").SelectOptionAsync("films only");
        await pages.SaysAsync("Saved");
        Assert.Equal("films", (string?)(await _admin.GetAsync("/PrerollPlus/clips"))["playBefore"]);
        await pages.Button("Undo").ClickAsync();
        await Expect(pages.Root.GetByLabel("Play clips before")).ToHaveValueAsync("filmsAndSeries");
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Adding_one_clip_opens_it_and_several_are_listed()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync("&view=clips", "Clips");
        var input = pages.Root.Locator("input[type=file]");
        await input.SetInputFilesAsync(await FileAsync("01 Brand - Fest & Öl.webm"));
        await pages.SeeAsync("Fest & Öl");

        await pages.Link("Back to clips").ClickAsync();
        await input.SetInputFilesAsync([await FileAsync("X.webm"), await FileAsync("Y.webm"), await FileAsync("X.webm")]);
        await pages.SaysAsync("2 clips added. ");
        await pages.SaysAsync("X.webm");
        await Expect(pages.Main.Locator("tbody tr")).ToHaveCountAsync(4);
        await Expect(pages.Main).ToContainTextAsync("4 files");
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Dropping_a_file_adds_it()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync("&view=clips", "Clips");
        var transfer = await pages.Browser.EvaluateHandleAsync("""
            text => { const data = new DataTransfer(); data.items.add(new File([Uint8Array.from(atob(text), c => c.charCodeAt(0))], 'Dropped.webm')); return data; }
            """, Convert.ToBase64String(await server.ReadFileAsync("/test/Short.webm")));
        await pages.Main.DispatchEventAsync("dragenter", new { dataTransfer = transfer });
        await Expect(pages.Root).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("drop"));
        await pages.Main.DispatchEventAsync("drop", new { dataTransfer = transfer });
        await pages.SeeAsync("Dropped");
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Deleting_asks_first()
    {
        await server.RunAsync("cp /test/Short.webm /clips/Gone.webm; touch -d '1 hour ago' /clips/Gone.webm");
        await _admin.ReadyAsync("Gone.webm");
        var pages = await Pages.OpenAsync(server, _admin);
        await pages.GoAsync("&view=clips", "Clips");

        await pages.Button("Delete Gone.webm").ClickAsync();
        await pages.Button("Cancel").ClickAsync();
        await Expect(pages.Root.Locator("dialog")).ToHaveCountAsync(0);
        Assert.NotNull(await _admin.ClipAsync("Gone.webm"));

        await pages.Button("Delete Gone.webm").ClickAsync();
        await pages.Button("Delete").ClickAsync();
        await pages.SaysAsync("Gone deleted");
        await Expect(pages.Main.Locator("tbody tr")).ToHaveCountAsync(1);
        Assert.Equal("Everyday.webm", await server.RunAsync("cd /clips; ls *.webm"));
        pages.HasNoErrors();
    }

    [Fact]
    public async Task Problems_are_named()
    {
        var pages = await Pages.OpenAsync(server, _admin);
        await server.RunAsync("echo '{ oops' > /clips/prerolls.json");
        foreach (var (query, heading) in new[] { ("", "Overview"), ("&view=clips", "Clips") })
        {
            await pages.GoAsync(query, heading);
            await Expect(pages.Root.GetByRole(AriaRole.Alert)).ToContainTextAsync("line 1");
        }

        await File.WriteAllBytesAsync(Path.Combine(server.ReadOnlyFolder, "A.webm"), await server.ReadFileAsync("/test/Short.webm"), TestContext.Current.CancellationToken);
        await _admin.PutAsync("/PrerollPlus/settings", new { folder = "/readonly" });
        await pages.GoAsync("", "Overview");
        await Expect(pages.Root.GetByRole(AriaRole.Alert)).ToContainTextAsync("cannot write to /readonly");
        await pages.GoAsync("&view=clips", "Clips");
        await Expect(pages.Button("Add clips")).ToBeDisabledAsync();
    }
}
