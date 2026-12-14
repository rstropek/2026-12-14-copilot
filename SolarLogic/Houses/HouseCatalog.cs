using SolarLogic.Storage;

namespace SolarLogic.Houses;

/// <summary>Houses as hand-written JSON files: <c>{data}/houses/{id}.json</c>. Read-only.</summary>
public sealed class HouseCatalog(DataFolder data) : IHouseCatalog
{
    public async Task<IReadOnlyList<House>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Id, HouseData Item)> files = await data.Houses.ListAsync(cancellationToken);
        return [.. files.Select(static file => file.Item.WithId(file.Id)).OrderBy(static h => h.Name, StringComparer.OrdinalIgnoreCase)];
    }
}
