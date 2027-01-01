using MediaBrowser.Controller.Entities;
using Microsoft.Extensions.Logging;
using PrerollPlus.Core;

namespace PrerollPlus;

public enum ClipState
{
    /// <summary>The file is new and may still be being copied.</summary>
    Waiting,
    Ready,

    /// <summary>Jellyfin finds no video in the file.</summary>
    Unreadable
}

public sealed record Clip(string File, string Path, long Size, ClipState State, Video? Item);

/// <summary>The clips folder as last read.</summary>
public sealed record ClipFolderState(string Folder, string? Problem, IReadOnlyList<Clip> Clips, RulesStore? Store)
{
    public static ClipFolderState NotChosen { get; } = new(string.Empty, null, [], null);

    /// <summary>The ready clips that take turns before the title. Used for playback and for previews alike.</summary>
    public Selection Select(Title title, DateOnly day, Func<Clip, bool>? filter = null) =>
        Store?.Rules is { } rules
            ? Selection.For(WithRules(rules, filter), rules.PlayBefore, title, day)
            : new(Reason.Everyday, []);

    public YearCalendar Calendar(int year) =>
        YearCalendar.For(Store?.Rules is { } rules ? WithRules(rules) : [], year);

    private IEnumerable<(string File, ClipRules Rules)> WithRules(RulesFile rules, Func<Clip, bool>? filter = null) =>
        Clips.Where(c => c.State == ClipState.Ready && (filter is null || filter(c))).Select(c => (c.File, rules.For(c.File)));
}

/// <summary>Keeps the clips folder, Jellyfin's database and the rules in step.</summary>
public sealed class ClipLibrary(ClipRegistry registry, ILogger<ClipLibrary> logger) : IDisposable
{
    /// <summary>A file has to be the same for this long before it counts as copied completely.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _lock = new(1);
    private readonly Dictionary<string, Seen> _seen = new(StringComparer.Ordinal);
    private volatile ClipFolderState? _state;

    /// <summary>The folder as last read; reads it if that never happened.</summary>
    public async Task<ClipFolderState> GetAsync(CancellationToken cancellationToken) =>
        _state ?? await SyncAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>Reads the folder and the rules, and registers what is new.</summary>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <param name="complete">Name of a file that is known to be complete.</param>
    public async Task<ClipFolderState> SyncAsync(CancellationToken cancellationToken, string? complete = null)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _state = await ReadAsync(complete, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    private async Task<ClipFolderState> ReadAsync(string? complete, CancellationToken cancellationToken)
    {
        var folder = Plugin.Instance?.Configuration.ClipsFolder;
        var isFirst = _state is null || _state.Folder != folder;
        if (isFirst)
        {
            _seen.Clear();
        }

        if (string.IsNullOrEmpty(folder))
        {
            return ClipFolderState.NotChosen;
        }

        var store = isFirst ? new RulesStore(folder) : _state!.Store!;
        store.Refresh();

        List<FileInfo> files;
        try
        {
            files = [.. ClipFolder.Read(folder).Select(p => new FileInfo(p)).Where(f => f.Exists)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(folder, Directory.Exists(folder) ? $"Jellyfin cannot read {folder}." : $"The folder {folder} does not exist.", [], store);
        }

        var now = DateTime.UtcNow;
        foreach (var file in files)
        {
            if (!_seen.TryGetValue(file.Name, out var seen) || seen.Size != file.Length || seen.Written != file.LastWriteTimeUtc)
            {
                _seen[file.Name] = new(file.Length, file.LastWriteTimeUtc, now);
            }
        }

        var gone = _seen.Keys.Except(files.Select(f => f.Name), StringComparer.Ordinal).ToList();
        gone.ForEach(name => _seen.Remove(name));
        if (isFirst || gone.Count > 0)
        {
            registry.RemoveAllExcept(files.Select(f => f.FullName).ToHashSet(StringComparer.Ordinal));
        }

        bool IsComplete(FileInfo file) => file.Name == complete
            || now - _seen[file.Name].Since >= SettleTime
            || (isFirst && (now - file.LastWriteTimeUtc > TimeSpan.FromMinutes(1) || registry.IsKnown(file)));
        await Parallel.ForEachAsync(
            files.Where(f => _seen[f.Name].State == ClipState.Waiting && IsComplete(f)),
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
            async (file, token) => await RegisterAsync(file, _seen[file.Name], token).ConfigureAwait(false)).ConfigureAwait(false);

        return new(folder, null, [.. files.Select(f => new Clip(f.Name, f.FullName, f.Length, _seen[f.Name].State, _seen[f.Name].Item))], store);
    }

    private async Task RegisterAsync(FileInfo file, Seen seen, CancellationToken cancellationToken)
    {
        try
        {
            seen.Item = await registry.RegisterAsync(file, cancellationToken).ConfigureAwait(false);
            seen.State = ClipRegistry.IsPlayable(seen.Item) ? ClipState.Ready : ClipState.Unreadable;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Tried again at the next reading.
            logger.LogError(e, "Cannot register the clip {Path}", file.FullName);
        }
    }

    private sealed class Seen(long size, DateTime written, DateTime since)
    {
        public long Size => size;

        public DateTime Written => written;

        public DateTime Since => since;

        public ClipState State { get; set; }

        public Video? Item { get; set; }
    }
}
