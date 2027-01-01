using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.Playwright;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>A real Jellyfin with the built plugin, a small library and the clips folder /clips. Every test class has its own.</summary>
public sealed class JellyfinServer : IAsyncLifetime
{
    private static readonly SemaphoreSlim Building = new(1);

    private readonly string _readOnly = Directory.CreateTempSubdirectory("prerollplus-readonly").FullName;
    private IContainer? _container;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public Uri Url => new($"http://{_container!.Hostname}:{_container.GetMappedPublicPort(8096)}");

    /// <summary>A folder on this machine that Jellyfin sees as /readonly and cannot write to.</summary>
    public string ReadOnlyFolder => _readOnly;

    public async ValueTask InitializeAsync()
    {
        var image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(Repository.File("tests", "jellyfin"))
            .WithName("prerollplus-jellyfin:test")
            .WithCleanUp(false)
            .Build();
        await Building.WaitAsync();
        try
        {
            await image.CreateAsync();
        }
        finally
        {
            Building.Release();
        }

        _container = new ContainerBuilder(image)
            .WithPortBinding(8096, true)
            .WithResourceMapping(DirectoryPath.Of(Repository.PluginFolder), DirectoryPath.Of("/plugin"))
            .WithBindMount(_readOnly, "/readonly", AccessMode.ReadOnly)
            .Build();
        await _container.StartAsync();
        await RunAsync("bash /test/setup.sh");
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }

        Directory.Delete(_readOnly, true);
    }

    /// <summary>Runs a shell command next to Jellyfin.</summary>
    public async Task<string> RunAsync(string command)
    {
        var result = await _container!.ExecAsync(["bash", "-c", command]);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return result.Stdout.Trim();
    }

    public Task<byte[]> ReadFileAsync(string path) => _container!.ReadFileAsync(path);

    /// <summary>Back to one clip without rules in /clips.</summary>
    public async Task ResetAsync(JellyfinUser admin)
    {
        await RunAsync("find /clips -mindepth 1 ! -name Everyday.webm -delete");
        await admin.PutAsync("/PrerollPlus/settings", new { folder = "/clips", playBefore = "filmsAndSeries" });
        await RunAsync("rm /clips/prerolls.json");
        await admin.GetAsync("/PrerollPlus/clips");
    }

    public async Task RestartAsync()
    {
        await _container!.StopAsync();
        await _container.StartAsync();
        using var http = new HttpClient { BaseAddress = Url };
        await Eventually.TrueAsync(async () =>
        {
            try
            {
                // Answers "Degraded" and 503 until everything is loaded.
                return await http.GetStringAsync("/health") == "Healthy";
            }
            catch (HttpRequestException)
            {
                return false;
            }
        });
    }

    /// <summary>Signs in as "admin" or as the ordinary user "viewer".</summary>
    public Task<JellyfinUser> SignInAsync(string name) => JellyfinUser.SignInAsync(Url, name);

    /// <summary>A browser page in which the user is signed in.</summary>
    public async Task<IPage> OpenBrowserAsync(JellyfinUser user, int width = 1300, int height = 850)
    {
        if (_browser is null)
        {
            await Building.WaitAsync();
            try
            {
                Assert.Equal(0, Program.Main(["install", "chromium", "--only-shell"]));
            }
            finally
            {
                Building.Release();
            }

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new() { Args = ["--autoplay-policy=no-user-gesture-required"] });
        }

        var context = await _browser.NewContextAsync(new() { BaseURL = Url.ToString(), ViewportSize = new() { Width = width, Height = height } });
        var credentials = JsonSerializer.Serialize(new
        {
            Servers = new[]
            {
                new { Id = user.ServerId, AccessToken = user.Token, UserId = user.Id, ManualAddress = Url.ToString().TrimEnd('/'), LastConnectionMode = 2, DateLastAccessed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
            }
        });
        await context.AddInitScriptAsync($"localStorage.setItem('jellyfin_credentials', {JsonSerializer.Serialize(credentials)}); localStorage.setItem('enableAutoLogin', 'true');");
        return await context.NewPageAsync();
    }
}
