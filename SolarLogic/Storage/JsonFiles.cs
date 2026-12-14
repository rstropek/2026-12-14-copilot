using System.Text.Json;
using System.Text.Json.Serialization;

namespace SolarLogic.Storage;

/// <summary>
/// Items as JSON files in one folder, one per item: <c>{folder}/{id}.json</c>. The file name is the id, so the
/// content has none. Files are replaced atomically: readers see the old or the new version, never half of it.
/// </summary>
internal sealed class JsonFiles<T>(string folder)
    where T : class
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        NewLine = "\n",
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    private readonly string _folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    /// <summary>All items, in no particular order.</summary>
    public async Task<IReadOnlyList<(string Id, T Item)>> ListAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_folder))
        {
            return [];
        }

        List<(string Id, T Item)> items = [];
        foreach (string path in Directory.EnumerateFiles(_folder, "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(path);
            if (await ReadFileAsync(id, cancellationToken) is { } item)
            {
                items.Add((id, item));
            }
        }

        return items;
    }

    /// <summary>The item, or null if the id is invalid or there is no such file.</summary>
    public async Task<T?> ReadAsync(string id, CancellationToken cancellationToken)
    {
        return FileId.IsValid(id) ? await ReadFileAsync(id, cancellationToken) : null;
    }

    public bool Exists(string id)
    {
        return FileId.IsValid(id) && File.Exists(PathOf(id));
    }

    public async Task WriteAsync(string id, T item, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        string temporaryPath = Path.Join(_folder, $".{Path.GetRandomFileName()}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(item, JsonOptions) + "\n", cancellationToken);
            File.Move(temporaryPath, PathOf(id), overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    /// <summary>False if the id is invalid or there is no such file.</summary>
    public bool Delete(string id)
    {
        if (!Exists(id))
        {
            return false;
        }

        File.Delete(PathOf(id));
        return true;
    }

    /// <summary>
    /// The id of the name, with a number appended if a file with this id already exists. Long ids are shortened,
    /// so that the number always fits.
    /// </summary>
    public string FreeId(string name)
    {
        string baseId = FileId.FromName(name);
        if (baseId.Length == 0)
        {
            throw new ArgumentException($"The name has no letters or digits: {name}", nameof(name));
        }

        for (int number = 1; ; number++)
        {
            string suffix = number == 1 ? "" : $"-{number}";
            string id = baseId[..Math.Min(baseId.Length, FileId.MaxLength - suffix.Length)].TrimEnd('-') + suffix;
            if (FileId.IsValid(id) && !File.Exists(PathOf(id)))
            {
                return id;
            }
        }
    }

    private async Task<T?> ReadFileAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            // FileShare.Delete: on Windows, an open reader must not block replacing or deleting the file
            await using FileStream stream = new(
                PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 4096, useAsync: true);
            return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, cancellationToken)
                ?? throw new InvalidDataException($"{PathOf(id)} does not contain a {typeof(T).Name}.");
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            // Never created, or deleted by another request in the meantime
            return null;
        }
    }

    /// <summary>Second line of defense after <see cref="FileId.IsValid"/>: the file must be directly in the folder.</summary>
    private string PathOf(string id)
    {
        string path = Path.GetFullPath(Path.Join(_folder, id + ".json"));
        return string.Equals(Path.GetDirectoryName(path), _folder, StringComparison.Ordinal)
            ? path
            : throw new ArgumentException($"Invalid id: {id}", nameof(id));
    }
}
