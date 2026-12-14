namespace SolarTests;

/// <summary>A new, empty folder that is deleted on dispose. Tests never write to data/.</summary>
public sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("solar-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}
