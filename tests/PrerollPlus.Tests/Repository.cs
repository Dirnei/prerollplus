using System.Reflection;

namespace PrerollPlus.Tests;

internal static class Repository
{
    /// <summary>The folder with the plugin as built together with these tests.</summary>
    public static string PluginFolder => Metadata("PluginFolder");

    public static string File(params string[] path) => Path.Combine([Metadata("RepositoryRoot"), .. path]);

    private static string Metadata(string key) =>
        Path.GetFullPath(typeof(Repository).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!);
}
