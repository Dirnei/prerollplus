using PrerollPlus.Core;

namespace PrerollPlus.Tests;

public sealed class ClipFolderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("prerollplus").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Only_video_files_directly_in_the_folder_are_clips()
    {
        File.WriteAllText(Path.Combine(_folder, "b.MP4"), "");
        File.WriteAllText(Path.Combine(_folder, "a.webm"), "");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "");
        Directory.CreateDirectory(Path.Combine(_folder, "sub"));
        File.WriteAllText(Path.Combine(_folder, "sub", "c.mp4"), "");

        Assert.Equal(["a.webm", "b.MP4"], ClipFolder.Read(_folder).Select(Path.GetFileName));
    }
}
