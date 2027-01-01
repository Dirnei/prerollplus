using System.Text.Json;

namespace PrerollPlus.Core;

/// <summary>Why rules could not be saved, in words for the administrator.</summary>
public sealed class RulesNotSavedException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Reads and writes prerolls.json in one clips folder.</summary>
public sealed class RulesStore(string folder)
{
    public const string FileName = "prerolls.json";

    private readonly Lock _lock = new();
    private readonly string _path = Path.Combine(folder, FileName);
    private (DateTime Written, long Size)? _stamp;
    private bool _read;

    /// <summary>The rules last read without an error; null if that never succeeded.</summary>
    public RulesFile? Rules { get; private set; }

    /// <summary>What is wrong with the file, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>Reads the file again if it was changed since.</summary>
    public void Refresh()
    {
        lock (_lock)
        {
            RefreshLocked();
        }
    }

    /// <summary>Changes the rules and writes them, unless the file is damaged or cannot be written.</summary>
    public void Update(Func<RulesFile, RulesFile> change)
    {
        lock (_lock)
        {
            RefreshLocked();
            if (Problem is not null || Rules is null)
            {
                throw new RulesNotSavedException(Problem ?? $"{FileName} has not been read yet.");
            }

            var rules = change(Rules);
            var temporary = Path.Combine(folder, $".{FileName}.tmp");
            try
            {
                File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(rules, RulesJson.Options));
                File.Move(temporary, _path, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new RulesNotSavedException($"Jellyfin cannot write to {folder}.", e);
            }

            Rules = rules;
            _stamp = Stamp();
        }
    }

    private void RefreshLocked()
    {
        try
        {
            var stamp = Stamp();
            if (_read && stamp == _stamp)
            {
                return;
            }

            if (stamp is null && !Directory.Exists(folder))
            {
                Problem = $"The folder {folder} does not exist.";
                _read = false;
                return;
            }

            Rules = stamp is null ? new RulesFile() : JsonSerializer.Deserialize<RulesFile>(File.ReadAllBytes(_path), RulesJson.Options)
                ?? throw new JsonException("The file is empty.");
            Problem = null;
            _stamp = stamp;
            _read = true;
        }
        catch (JsonException e)
        {
            // Kept with its stamp, so that a damaged file is read again only when it changes.
            Problem = e.LineNumber is { } line ? $"{FileName} has an error in line {line + 1}: {e.Message}" : $"{FileName} has an error: {e.Message}";
            _stamp = Stamp();
            _read = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Problem = $"{FileName} cannot be read: {e.Message}";
            _read = false;
        }
    }

    private (DateTime Written, long Size)? Stamp()
    {
        var file = new FileInfo(_path);
        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : null;
    }
}
