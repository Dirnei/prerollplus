using System.Net.Sockets;
using System.Text;

namespace PrerollPlus.Tests.Jellyfin;

public sealed class ClipFilesTests(JellyfinServer server) : IClassFixture<JellyfinServer>, IAsyncLifetime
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

    private Task<string> FolderAsync() => server.RunAsync("ls -A /clips | sort | tr '\\n' ' '");

    private Task<(int Status, string Message)> AddAsync(string name, HttpContent content) =>
        _admin.SendAsync(HttpMethod.Post, $"/PrerollPlus/clips?name={Uri.EscapeDataString(name)}", content);

    private async Task<HttpContent> ShortAsync() => new ByteArrayContent(await server.ReadFileAsync("/test/Short.webm"));

    [Fact]
    public async Task File_and_rules_put_into_the_folder_by_hand_play_within_a_minute()
    {
        var film = await _admin.FindAsync("Movie", "The Breakfast Club");
        await server.RunAsync("""
            cp /test/Short.webm /clips/New.webm
            echo '{ "version": 1, "clips": { "New.webm": { "titles": { "match": [{ "words": "breakfast" }] } } } }' > /clips/prerolls.json
            """);

        // Only the film is asked for, no page is opened. Gives up after a minute.
        await Eventually.TrueAsync(async () => await _admin.IntroAsync(film) == "New.webm");
    }

    [Fact]
    public async Task File_that_is_still_being_copied_waits()
    {
        var copying = server.RunAsync("for i in $(seq 9); do head -c $((i * 3000)) /test/Short.webm | tail -c 3000 >> /clips/Slow.webm; sleep 1; done; cat /test/Short.webm > /clips/Slow.webm");
        await Eventually.TrueAsync(async () => await _admin.ClipAsync("Slow.webm") is not null);
        while (!copying.IsCompleted)
        {
            var state = (string)(await _admin.ClipAsync("Slow.webm"))!["state"]!;
            Assert.True(state == "waiting" || copying.IsCompleted, state);
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }

        await copying;
        await _admin.ReadyAsync("Slow.webm");
    }

    [Fact]
    public async Task Added_clip_is_ready_at_once()
    {
        Assert.Equal(204, (await AddAsync("Tür & Tor #1.webm", await ShortAsync())).Status);
        Assert.Equal("ready", (string)(await _admin.ClipAsync("Tür & Tor #1.webm"))!["state"]!);
        await _admin.SetRulesAsync("Tür & Tor #1.webm", new { off = true });
        Assert.True((bool)(await _admin.ClipAsync("Tür & Tor #1.webm"))!["rules"]!["off"]!);
    }

    [Fact]
    public async Task Large_clip()
    {
        const int Size = 500 * 1024 * 1024;
        var content = new byte[Size];
        (await server.ReadFileAsync("/test/Short.webm")).CopyTo(content, 0);
        Assert.Equal((204, string.Empty), await AddAsync("Large.webm", new ByteArrayContent(content)));
        Assert.Equal($"{Size}", await server.RunAsync("stat -c %s /clips/Large.webm"));
    }

    [Fact]
    public async Task Name_that_is_taken_keeps_the_file()
    {
        var before = await server.RunAsync("md5sum /clips/Everyday.webm");
        var (status, message) = await AddAsync("Everyday.webm", await ShortAsync());
        Assert.Equal(409, status);
        Assert.Contains("already", message, StringComparison.Ordinal);
        Assert.Equal(before, await server.RunAsync("md5sum /clips/Everyday.webm"));
    }

    [Theory]
    [InlineData("../other.webm")]
    [InlineData("/tmp/other.webm")]
    [InlineData("..\\other.webm")]
    [InlineData(".hidden.webm")]
    [InlineData("notes.txt")]
    public async Task Name_that_is_refused(string name)
    {
        Assert.Equal(400, (await AddAsync(name, await ShortAsync())).Status);
        Assert.Equal("Everyday.webm", await FolderAsync());
        Assert.Empty(await server.RunAsync("find / -name 'other.webm' -not -path '/proc/*' 2>/dev/null; true"));
    }

    [Fact]
    public async Task Text_that_is_named_like_a_video()
    {
        var (status, message) = await AddAsync("Fake.mp4", new StringContent("This is no video."));
        Assert.Equal(400, status);
        Assert.Contains("no video", message, StringComparison.Ordinal);
        Assert.Equal("Everyday.webm", await FolderAsync());
    }

    [Fact]
    public async Task Upload_that_breaks_off_leaves_nothing()
    {
        using (var tcp = new TcpClient(server.Url.Host, server.Url.Port))
        {
            var stream = tcp.GetStream();
            var head = $"POST /PrerollPlus/clips?name=Broken.webm HTTP/1.1\r\nHost: x\r\nAuthorization: MediaBrowser Token=\"{_admin.Token}\"\r\nContent-Length: 1000000\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), TestContext.Current.CancellationToken);
            await stream.WriteAsync(new byte[50_000], TestContext.Current.CancellationToken);
            await Eventually.TrueAsync(async () => (await FolderAsync()).Contains(".tmp", StringComparison.Ordinal));
        }

        await Eventually.TrueAsync(async () => await FolderAsync() == "Everyday.webm");
    }

    [Fact]
    public async Task Deleted_clip_is_gone_everywhere()
    {
        await AddAsync("Old.webm", await ShortAsync());
        await _admin.SetRulesAsync("Old.webm", new { off = true });
        var id = (string)(await _admin.ClipAsync("Old.webm"))!["id"]!;

        Assert.Equal(204, (await _admin.SendAsync(HttpMethod.Delete, "/PrerollPlus/clips/Old.webm")).Status);
        Assert.Null(await _admin.ClipAsync("Old.webm"));
        Assert.DoesNotContain("Old", await server.RunAsync("ls /clips; cat /clips/prerolls.json"), StringComparison.Ordinal);
        Assert.Equal(404, (await _admin.SendAsync(HttpMethod.Get, $"/Items/{id}")).Status);
        Assert.Equal(404, (await _admin.SendAsync(HttpMethod.Delete, "/PrerollPlus/clips/Old.webm")).Status);
    }

    [Fact]
    public async Task Clip_missing_for_a_while_keeps_its_rules()
    {
        await AddAsync("Away.webm", await ShortAsync());
        await _admin.SetRulesAsync("Away.webm", new { off = true });
        var id = (string)(await _admin.ClipAsync("Away.webm"))!["id"]!;
        await server.RunAsync("mv /clips/Away.webm /tmp/");
        Assert.Null(await _admin.ClipAsync("Away.webm"));
        Assert.Equal(404, (await _admin.SendAsync(HttpMethod.Get, $"/Items/{id}")).Status);

        await server.RunAsync("mv /tmp/Away.webm /clips/");
        await _admin.ReadyAsync("Away.webm");
        Assert.True((bool)(await _admin.ClipAsync("Away.webm"))!["rules"]!["off"]!);
    }

    [Fact]
    public async Task Damaged_rules_are_reported_and_kept()
    {
        await server.RunAsync("echo '{ \"version\": 1, oops' > /clips/prerolls.json");
        Assert.Contains("line 1", (string)(await _admin.GetAsync("/PrerollPlus/clips"))["rulesProblem"]!, StringComparison.Ordinal);
        Assert.Equal(409, (await _admin.SendAsync(HttpMethod.Put, "/PrerollPlus/clips/Everyday.webm", new StringContent("{}"))).Status);
        Assert.Equal(409, (await _admin.SendAsync(HttpMethod.Delete, "/PrerollPlus/clips/Everyday.webm")).Status);
        Assert.Contains("oops", await server.RunAsync("cat /clips/prerolls.json"), StringComparison.Ordinal);
        Assert.Equal("Everyday.webm", await _admin.IntroAsync(await _admin.FindAsync("Movie", "Insidious")));
    }

    [Fact]
    public async Task Folder_that_disappears()
    {
        await server.RunAsync("mv /clips /clips-away");
        try
        {
            var answer = await _admin.GetAsync("/PrerollPlus/clips");
            Assert.Contains("/clips", (string)answer["folderProblem"]!, StringComparison.Ordinal);
            Assert.Null(await _admin.IntroAsync(await _admin.FindAsync("Movie", "Insidious")));
        }
        finally
        {
            await server.RunAsync("mv /clips-away /clips");
        }

        await _admin.ReadyAsync("Everyday.webm");
        Assert.NotNull(await _admin.IntroAsync(await _admin.FindAsync("Movie", "Insidious")));
    }

    [Fact]
    public async Task Read_only_folder_plays_by_its_rules_but_cannot_be_changed()
    {
        var clip = await server.ReadFileAsync("/test/Short.webm");
        foreach (var name in new[] { "A.webm", "B.webm" })
        {
            await File.WriteAllBytesAsync(Path.Combine(server.ReadOnlyFolder, name), clip, TestContext.Current.CancellationToken);
        }

        await File.WriteAllTextAsync(Path.Combine(server.ReadOnlyFolder, "prerolls.json"), """{ "version": 1, "clips": { "A.webm": { "off": true } } }""", TestContext.Current.CancellationToken);
        Assert.False((bool)(await _admin.GetAsync("/PrerollPlus/folder?path=/readonly"))["writable"]!);
        await _admin.PutAsync("/PrerollPlus/settings", new { folder = "/readonly" });
        await _admin.ReadyAsync("A.webm");
        await _admin.ReadyAsync("B.webm");

        Assert.False((bool)(await _admin.GetAsync("/PrerollPlus/clips"))["writable"]!);
        Assert.Equal("B.webm", await _admin.IntroAsync(await _admin.FindAsync("Movie", "Insidious")));
        foreach (var (method, path, content) in new (HttpMethod, string, HttpContent?)[]
        {
            (HttpMethod.Put, "/PrerollPlus/clips/A.webm", new StringContent("{}")),
            (HttpMethod.Delete, "/PrerollPlus/clips/A.webm", null),
            (HttpMethod.Post, "/PrerollPlus/clips?name=C.webm", await ShortAsync())
        })
        {
            var (status, message) = await _admin.SendAsync(method, path, content);
            Assert.Equal(409, status);
            Assert.Contains("/readonly", message, StringComparison.Ordinal);
        }

        Assert.True((bool)(await _admin.ClipAsync("A.webm"))!["rules"]!["off"]!);
    }
}
