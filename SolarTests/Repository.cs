namespace SolarTests;

internal static class Repository
{
    public static string Folder { get; } = FindFolder();

    /// <summary>The committed data. Tests may read it, but never write it: use <see cref="CopyOfData"/>.</summary>
    public static string Data => Path.Join(Folder, "data");

    /// <summary>A temporary copy of the given subfolders of data/, or of all of data/ if none are given.</summary>
    public static TemporaryFolder CopyOfData(params string[] subfolders)
    {
        TemporaryFolder copy = new();
        foreach (string file in Directory.EnumerateFiles(Data, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(Data, file);
            if (subfolders.Length == 0 || subfolders.Any(folder => relativePath.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            {
                string target = Path.Join(copy.Path, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }

        return copy;
    }

    private static string FindFolder()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Join(folder.FullName, "SolarPlanner.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Repository folder not found.");
    }
}
