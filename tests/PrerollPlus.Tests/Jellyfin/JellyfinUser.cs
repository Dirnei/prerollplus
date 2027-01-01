using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace PrerollPlus.Tests.Jellyfin;

/// <summary>Talks to Jellyfin's API as one user.</summary>
public sealed class JellyfinUser(HttpClient http, string id, string token, string serverId) : IDisposable
{
    public HttpClient Http => http;

    public string Id => id;

    public string Token => token;

    public string ServerId => serverId;

    public static async Task<JellyfinUser> SignInAsync(Uri url, string name)
    {
        var client = $"MediaBrowser Client=\"tests\", Device=\"tests\", DeviceId=\"tests-{name}\", Version=\"1\"";
        var http = new HttpClient { BaseAddress = url };
        http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", client);
        using var response = await http.PostAsJsonAsync("/Users/AuthenticateByName", new { Username = name, Pw = name });
        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<JsonNode>())!;
        var token = (string)result["AccessToken"]!;
        http.DefaultRequestHeaders.Remove("Authorization");
        http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"{client}, Token=\"{token}\"");
        return new JellyfinUser(http, (string)result["User"]!["Id"]!, token, (string)result["ServerId"]!);
    }

    public async Task<JsonNode> GetAsync(string path) => (await http.GetFromJsonAsync<JsonNode>(path))!;

    /// <summary>Ids of the items in a list answer.</summary>
    public async Task<string[]> GetIdsAsync(string path)
    {
        var answer = await GetAsync(path);
        var items = answer as JsonArray ?? (answer["Items"] ?? answer["SearchHints"])!.AsArray();
        return [.. items.Select(i => (string)i!["Id"]!)];
    }

    public async Task PostAsync(string path, object? body = null)
    {
        using var response = await http.PostAsJsonAsync(path, body ?? new { });
        response.EnsureSuccessStatusCode();
    }

    public async Task PutAsync(string path, object body)
    {
        using var response = await http.PutAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Status and message of a request that the plugin refuses.</summary>
    public async Task<(int Status, string Message)> SendAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        using var response = await http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return ((int)response.StatusCode, text.StartsWith('{') ? (string?)JsonNode.Parse(text)!["message"] ?? text : text);
    }

    /// <summary>Gives a clip the rules, in the format of prerolls.json.</summary>
    public Task SetRulesAsync(string file, object rules) => PutAsync($"/PrerollPlus/clips/{Uri.EscapeDataString(file)}", rules);

    /// <summary>File name of the clip that plays before the item now, or null.</summary>
    public async Task<string?> IntroAsync(string item)
    {
        var intros = (await GetAsync($"/Items/{item}/Intros"))["Items"]!.AsArray();
        Assert.InRange(intros.Count, 0, 1);
        return intros.Count == 0 ? null : Path.GetFileName((string)intros[0]!["MediaSources"]![0]!["Path"]!);
    }

    public async Task<JsonNode?> ClipAsync(string file) =>
        (await GetAsync("/PrerollPlus/clips"))["clips"]!.AsArray().SingleOrDefault(c => (string)c!["file"]! == file);

    public Task ReadyAsync(string file) => Eventually.TrueAsync(async () => (string?)(await ClipAsync(file))?["state"] == "ready");

    public async Task<string> FindAsync(string type, string name)
    {
        var items = (await GetAsync($"/Items?recursive=true&includeItemTypes={type}"))["Items"]!.AsArray();
        return (string)items.Single(i => (string)i!["Name"]! == name)!["Id"]!;
    }

    public void Dispose() => http.Dispose();
}
