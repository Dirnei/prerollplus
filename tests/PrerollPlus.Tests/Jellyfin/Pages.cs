using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>The plugin's pages in a browser. Jellyfin keeps the last pages in the document, so everything is looked up in the visible one.</summary>
public sealed class Pages(IPage page)
{
    private readonly List<string> _errors = [];

    public IPage Browser => page;

    public ILocator Root => page.Locator(".prerollplus:visible");

    public ILocator Main => Root.Locator("main");

    public ILocator Toast => Root.Locator(".toast");

    public static async Task<Pages> OpenAsync(JellyfinServer server, JellyfinUser user, int width = 1300, int height = 850)
    {
        var pages = new Pages(await server.OpenBrowserAsync(user, width, height));
        pages.Browser.PageError += (_, error) => pages._errors.Add(error);
        return pages;
    }

    public static string Address(string query) => "/web/#/configurationpage?name=PrerollPlus" + query;

    public async Task GoAsync(string query, string heading)
    {
        await page.GotoAsync(Address(query));
        await SeeAsync(heading);
    }

    public Task SeeAsync(string heading) => Expect(Main.GetByRole(AriaRole.Heading, new() { Level = 1, Name = heading, Exact = true })).ToBeVisibleAsync();

    public ILocator Button(string name) => Root.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    public ILocator Link(string name) => Root.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    public async Task SaysAsync(string text) => await Expect(Toast).ToContainTextAsync(text);

    public void HasNoErrors() => Assert.Empty(_errors);

    /// <summary>Waits until the stored rules of the clip are exactly these.</summary>
    public static async Task StoredAsync(JellyfinUser admin, string file, string rules)
    {
        var expected = JsonNode.Parse(rules);
        JsonNode? stored = null;
        try
        {
            await Eventually.TrueAsync(async () => JsonNode.DeepEquals(stored = (await admin.ClipAsync(file))!["rules"], expected));
        }
        catch (OperationCanceledException)
        {
            Assert.Equal(expected!.ToJsonString(), stored?.ToJsonString());
        }
    }
}
