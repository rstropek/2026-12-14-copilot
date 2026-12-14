using SolarLogic.Houses;
using SolarLogic.Panels;
using SolarLogic.Projects;

namespace SolarLogic.Storage;

/// <summary>
/// The data folder, with one subfolder per kind of item. Writes and reads across files take one lock, so that rules
/// across files (a project uses existing panel types, a panel type in use cannot be deleted) hold.
/// </summary>
public sealed class DataFolder(string path) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Hand-written, read-only for the app. See <c>data/houses/README.md</c>.</summary>
    internal JsonFiles<HouseData> Houses { get; } = new(Path.Join(path, "houses"));

    internal JsonFiles<PanelTypeData> PanelTypes { get; } = new(Path.Join(path, "panels"));

    internal JsonFiles<ProjectData> Projects { get; } = new(Path.Join(path, "projects"));

    /// <summary>
    /// Runs one write, including the checks before it, or a read that combines several files. Single-file readers
    /// need no lock: files are replaced atomically, so they see the old or the new version.
    /// </summary>
    internal async Task<T> ExclusiveAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        _lock.Dispose();
    }
}
