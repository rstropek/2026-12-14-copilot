using System.Text.Json;

namespace SolarLogic.Panels;

/// <summary>
/// Panel types as JSON files, one per type: <c>{folder}/{id}.json</c>. The file name is the id; the file holds
/// <see cref="PanelTypeData"/>, so the calculated efficiency is never stored.
/// </summary>
public sealed class PanelCatalog(string folder) : IPanelCatalog, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
    };

    private readonly string _folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    // One writer at a time, so that checking (unique name, free id) and writing cannot interleave.
    // Readers are not blocked: files are replaced atomically, so they see the old or the new version.
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public async Task<IReadOnlyList<PanelType>> ListAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_folder))
        {
            return [];
        }

        List<PanelType> panelTypes = [];
        foreach (string path in Directory.EnumerateFiles(_folder, "*.json"))
        {
            if (await ReadAsync(Path.GetFileNameWithoutExtension(path), cancellationToken) is { } panelType)
            {
                panelTypes.Add(panelType);
            }
        }

        return [.. panelTypes.OrderBy(static p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<FindPanelTypeResult> FindAsync(string id, CancellationToken cancellationToken)
    {
        return PanelTypeId.IsValid(id) && await ReadAsync(id, cancellationToken) is { } panelType
            ? panelType
            : new PanelTypeNotFound(id);
    }

    public async Task<CreatePanelTypeResult> CreateAsync(PanelTypeDraft draft, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyList<PanelType> existing = await ListAsync(cancellationToken);
            return PanelTypeRules.Check(draft, existing) switch
            {
                PanelTypeData data => await WriteAsync(FreeId(data.Name), data, cancellationToken),
                PanelTypeRejected rejected => rejected,
            };
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<UpdatePanelTypeResult> UpdateAsync(string id, PanelTypeDraft draft, CancellationToken cancellationToken)
    {
        if (!PanelTypeId.IsValid(id))
        {
            return new PanelTypeNotFound(id);
        }

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyList<PanelType> existing = await ListAsync(cancellationToken);
            return existing.Any(p => p.Id == id)
                ? PanelTypeRules.Check(draft, existing.Where(p => p.Id != id)) switch
                {
                    PanelTypeData data => await WriteAsync(id, data, cancellationToken),
                    PanelTypeRejected rejected => rejected,
                }
                : new PanelTypeNotFound(id);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<DeletePanelTypeResult> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        if (!PanelTypeId.IsValid(id))
        {
            return new PanelTypeNotFound(id);
        }

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            string path = PathOf(id);
            if (!File.Exists(path))
            {
                return new PanelTypeNotFound(id);
            }

            File.Delete(path);
            return new PanelTypeDeleted(id);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        _writeLock.Dispose();
    }

    /// <summary>The id of the name, with a number appended if a file with this id already exists.</summary>
    private string FreeId(string name)
    {
        string baseId = PanelTypeId.FromName(name);
        for (int number = 1; ; number++)
        {
            string id = number == 1 ? baseId : $"{baseId}-{number}";
            if (PanelTypeId.IsValid(id) && !File.Exists(PathOf(id)))
            {
                return id;
            }
        }
    }

    private async Task<PanelType?> ReadAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            await using FileStream stream = File.OpenRead(PathOf(id));
            PanelTypeData data = await JsonSerializer.DeserializeAsync<PanelTypeData>(stream, JsonOptions, cancellationToken)
                ?? throw new InvalidDataException($"{PathOf(id)} does not contain a panel type.");
            return data.WithId(id);
        }
        catch (FileNotFoundException)
        {
            // Deleted by another request in the meantime
            return null;
        }
    }

    private async Task<PanelType> WriteAsync(string id, PanelTypeData data, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        string temporaryPath = Path.Join(_folder, $".{Path.GetRandomFileName()}.tmp");
        await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(data, JsonOptions) + "\n", cancellationToken);
        File.Move(temporaryPath, PathOf(id), overwrite: true);
        return data.WithId(id);
    }

    /// <summary>Second line of defense after <see cref="PanelTypeId.IsValid"/>: the file must be directly in the folder.</summary>
    private string PathOf(string id)
    {
        string path = Path.GetFullPath(Path.Join(_folder, id + ".json"));
        return string.Equals(Path.GetDirectoryName(path), _folder, StringComparison.Ordinal)
            ? path
            : throw new ArgumentException($"Invalid panel type id: {id}", nameof(id));
    }
}
