namespace SolarLogic.Houses;

public interface IHouseCatalog
{
    /// <summary>All houses, sorted by name.</summary>
    Task<IReadOnlyList<House>> ListAsync(CancellationToken cancellationToken);
}
