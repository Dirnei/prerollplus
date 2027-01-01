using System.Globalization;
using System.Text.Json;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using PrerollPlus.Core;

namespace PrerollPlus;

/// <summary>What the settings pages need. For administrators only.</summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("PrerollPlus")]
public sealed class PrerollsController(ClipLibrary clips, TitleLibrary titles, ILogger<PrerollsController> logger) : ControllerBase
{
    /// <summary>All clips with their rules, what plays today, and what is wrong with the folder.</summary>
    [HttpGet("clips")]
    public async Task<IActionResult> GetClips(CancellationToken cancellationToken)
    {
        var state = await clips.SyncAsync(cancellationToken).ConfigureAwait(false);
        var rules = state.Store?.Rules;
        var today = IntroProvider.Today();
        return Json(new
        {
            state.Folder,
            FolderProblem = state.Problem,
            RulesProblem = state.Problem is null ? state.Store?.Problem : null,
            Writable = state.Folder.Length > 0 && state.Problem is null && IsWritable(state.Folder),
            PlayBefore = rules?.PlayBefore ?? default,
            Today = new { Date = today, Plays = Describe(state.Select(Title.AnyFilm, today)) },
            Clips = state.Clips.Select(c => new
            {
                c.File,
                c.Size,
                c.State,
                c.Item?.Id,
                Seconds = c.Item?.RunTimeTicks / (double)TimeSpan.TicksPerSecond,
                Image = c.Item?.GetImageInfo(ImageType.Primary, 0)?.DateModified.Ticks.ToString(CultureInfo.InvariantCulture),
                Rules = rules?.For(c.File) ?? ClipRules.None
            })
        });
    }

    /// <summary>Replaces the rules and settings of one clip.</summary>
    [HttpPut("clips/{file}")]
    public async Task<IActionResult> PutClip(string file, CancellationToken cancellationToken)
    {
        var state = await clips.GetAsync(cancellationToken).ConfigureAwait(false);
        if (state.Clips.All(c => c.File != file))
        {
            return Problem(StatusCodes.Status404NotFound, "This clip is not in the folder any more.");
        }

        return await ReadBodyAsync<ClipRules>(rules => Save(state, f => f.With(file, rules)), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Adds the clip in the request body to the folder.</summary>
    [HttpPost("clips")]
    [DisableRequestSizeLimit]
    public async Task<IActionResult> AddClip([FromQuery] string name, CancellationToken cancellationToken)
    {
        if (name != Path.GetFileName(name) || name.StartsWith('.') || name.Contains('\\', StringComparison.Ordinal) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return Problem(StatusCodes.Status400BadRequest, "This is not a valid file name.");
        }

        if (!ClipFolder.IsVideo(name))
        {
            return Problem(StatusCodes.Status400BadRequest, $"{name} is not a video file.");
        }

        var state = await clips.GetAsync(cancellationToken).ConfigureAwait(false);
        if (state.Folder.Length == 0)
        {
            return Problem(StatusCodes.Status409Conflict, "Choose a folder for the clips first.");
        }

        var path = Path.Combine(state.Folder, name);
        if (System.IO.File.Exists(path))
        {
            return NameTaken(name);
        }

        var temporary = Path.Combine(state.Folder, $".prerollplus-{Guid.NewGuid():N}.tmp");
        try
        {
            var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
            await using (target.ConfigureAwait(false))
            {
                await Request.Body.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }

            System.IO.File.Move(temporary, path, false);
        }
        catch (IOException) when (System.IO.File.Exists(path))
        {
            return NameTaken(name);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException && e is not BadHttpRequestException)
        {
            logger.LogError(e, "Cannot add the clip {Path}", path);
            return Problem(StatusCodes.Status409Conflict, $"Jellyfin cannot write to {state.Folder}.");
        }
        finally
        {
            System.IO.File.Delete(temporary);
        }

        // From here on the clip is complete, even if nobody waits for the answer.
        state = await clips.SyncAsync(CancellationToken.None, name).ConfigureAwait(false);
        if (state.Clips.FirstOrDefault(c => c.File == name)?.State == ClipState.Unreadable)
        {
            System.IO.File.Delete(path);
            await clips.SyncAsync(CancellationToken.None).ConfigureAwait(false);
            return Problem(StatusCodes.Status400BadRequest, $"Jellyfin finds no video in {name}.");
        }

        return NoContent();
    }

    /// <summary>Deletes the clip's file, its rules and its entry in Jellyfin's database.</summary>
    [HttpDelete("clips/{file}")]
    public async Task<IActionResult> DeleteClip(string file, CancellationToken cancellationToken)
    {
        var state = await clips.SyncAsync(cancellationToken).ConfigureAwait(false);
        if (state.Clips.FirstOrDefault(c => c.File == file) is not { } clip)
        {
            return Problem(StatusCodes.Status404NotFound, "This clip is not in the folder any more.");
        }

        if (state.Store!.Problem is { } problem)
        {
            return Problem(StatusCodes.Status409Conflict, problem);
        }

        try
        {
            System.IO.File.Delete(clip.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Cannot delete the clip {Path}", clip.Path);
            return Problem(StatusCodes.Status409Conflict, $"Jellyfin cannot delete files in {state.Folder}.");
        }

        var result = Save(state, f => f.With(file, null));
        await clips.SyncAsync(CancellationToken.None).ConfigureAwait(false);
        return result;
    }

    /// <summary>What can be added as a rule: by is all, franchise, title, genre, studio or tag.</summary>
    [HttpGet("browse")]
    public IActionResult Browse([FromQuery] string by = "all", [FromQuery] string? q = null) =>
        Catalog.IsKind(by) ? Json(titles.Catalog.Browse(by, q)) : Problem(StatusCodes.Status400BadRequest, "Unknown kind.");

    /// <summary>The titles covered by the rules in the body, each with the rules that cover it.</summary>
    [HttpPost("titles")]
    public Task<IActionResult> GetCovered(CancellationToken cancellationToken) =>
        ReadBodyAsync<TitleRules>(
            rules =>
            {
                var all = titles.Catalog;
                return Json(new
                {
                    Titles = all.Covered(rules).Select(c => new { c.Title.Id, c.Title.Name, c.Title.Year, c.Title.Series, c.Rules }),
                    Counts = rules.Match.Select(r => Count.Of(all.Titles.Where(r.Covers)))
                });
            },
            cancellationToken);

    /// <summary>Everything one title could be added by.</summary>
    [HttpGet("titles/{id}")]
    public IActionResult GetTitle(string id)
    {
        var all = titles.Catalog;
        return all.Find(id) is { } title ? Json(all.Describe(title)) : Problem(StatusCodes.Status404NotFound, "This title is not in the library any more.");
    }

    [HttpGet("calendar")]
    public async Task<IActionResult> GetCalendar([FromQuery] int? year, CancellationToken cancellationToken)
    {
        var state = await clips.GetAsync(cancellationToken).ConfigureAwait(false);
        var today = IntroProvider.Today();
        return year is < 1900 or > 2200
            ? Problem(StatusCodes.Status400BadRequest, "Unknown year.")
            : Json(new { Today = today, Calendar = state.Calendar(year ?? today.Year) });
    }

    /// <summary>The clips that take turns if the title, or a film without rules of its own, starts on the day.</summary>
    [HttpGet("plays")]
    public async Task<IActionResult> GetPlays([FromQuery] string? title, [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var state = await clips.GetAsync(cancellationToken).ConfigureAwait(false);
        var chosen = string.IsNullOrEmpty(title) ? Title.AnyFilm : titles.Catalog.Find(title);
        return chosen is null
            ? Problem(StatusCodes.Status404NotFound, "This title is not in the library any more.")
            : Json(Describe(state.Select(chosen, date ?? IntroProvider.Today())));
    }

    /// <summary>Looks at a folder before it is chosen.</summary>
    [HttpGet("folder")]
    public IActionResult CheckFolder([FromQuery] string path)
    {
        try
        {
            return Path.IsPathFullyQualified(path)
                ? Json(new { Clips = ClipFolder.Read(path).Count, Writable = IsWritable(path) })
                : Problem(StatusCodes.Status400BadRequest, "Enter the full path of the folder, as Jellyfin sees it.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                Directory.Exists(path) ? $"Jellyfin cannot read {path}." : $"The folder {path} does not exist, or Jellyfin cannot see it.");
        }
    }

    /// <summary>Saves the folder, and whether clips play before films only. What is left out stays as it is.</summary>
    [HttpPut("settings")]
    public Task<IActionResult> PutSettings(CancellationToken cancellationToken) =>
        ReadBodyAsync<Settings>(
            async settings =>
            {
                if (settings.Folder is { } folder)
                {
                    if (CheckFolder(folder) is ObjectResult { StatusCode: >= 400 } problem)
                    {
                        return problem;
                    }

                    Plugin.Instance!.Configuration.ClipsFolder = folder;
                    Plugin.Instance.SaveConfiguration();
                }

                var state = await clips.SyncAsync(CancellationToken.None).ConfigureAwait(false);
                return settings.PlayBefore is { } playBefore ? Save(state, f => f with { PlayBefore = playBefore }) : NoContent();
            },
            cancellationToken);

    private static JsonResult Json(object value) => new(value, RulesJson.Options);

    private static ObjectResult Problem(int status, string message) => new(new { message }) { StatusCode = status };

    private static ObjectResult NameTaken(string name) => Problem(StatusCodes.Status409Conflict, $"There is already a clip named {name}.");

    private static object Describe(Selection selection)
    {
        var total = (double)selection.Candidates.Sum(c => c.Weight);
        return new
        {
            selection.Reason,
            Clips = selection.Candidates.Select(c => new { c.File, Share = c.Weight / total, c.Dates, c.Titles })
        };
    }

    private static bool IsWritable(string folder)
    {
        try
        {
            using var test = new FileStream(Path.Combine(folder, $".prerollplus-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private IActionResult Save(ClipFolderState state, Func<RulesFile, RulesFile> change)
    {
        try
        {
            if (state.Store is null)
            {
                return Problem(StatusCodes.Status409Conflict, "Choose a folder for the clips first.");
            }

            state.Store.Update(change);
            return NoContent();
        }
        catch (RulesNotSavedException e)
        {
            logger.LogError(e, "Cannot save the rules");
            return Problem(StatusCodes.Status409Conflict, e.Message);
        }
    }

    private Task<IActionResult> ReadBodyAsync<T>(Func<T, IActionResult> use, CancellationToken cancellationToken) =>
        ReadBodyAsync<T>(value => Task.FromResult(use(value)), cancellationToken);

    /// <summary>Reads the body in the format of prerolls.json, which differs from Jellyfin's own JSON.</summary>
    private async Task<IActionResult> ReadBodyAsync<T>(Func<T, Task<IActionResult>> use, CancellationToken cancellationToken)
    {
        T? value;
        try
        {
            value = await JsonSerializer.DeserializeAsync<T>(Request.Body, RulesJson.Options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException e)
        {
            return Problem(StatusCodes.Status400BadRequest, e.Message);
        }

        return value is null ? Problem(StatusCodes.Status400BadRequest, "The request is empty.") : await use(value).ConfigureAwait(false);
    }

    private sealed record Settings
    {
        public string? Folder { get; init; }

        public PlayBefore? PlayBefore { get; init; }
    }
}
