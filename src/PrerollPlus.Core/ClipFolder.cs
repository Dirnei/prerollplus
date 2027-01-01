namespace PrerollPlus.Core;

/// <summary>The folder whose video files are the clips.</summary>
public static class ClipFolder
{
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".avi", ".m4v", ".mkv", ".mov", ".mp4", ".mpeg", ".mpg", ".ts", ".webm", ".wmv"
    };

    public static bool IsVideo(string fileName) => VideoExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>Full paths of the video files directly inside the folder, sorted by name.</summary>
    public static IReadOnlyList<string> Read(string folder) =>
        [.. Directory.EnumerateFiles(folder).Where(IsVideo).Order(StringComparer.OrdinalIgnoreCase)];
}
