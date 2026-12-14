namespace SolarLogic.Panels;

public interface IPanelCatalog
{
    /// <summary>All panel types, sorted by name.</summary>
    Task<IReadOnlyList<PanelType>> ListAsync(CancellationToken cancellationToken);

    Task<FindPanelTypeResult> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>Derives the id from the name. It never changes afterwards.</summary>
    Task<CreatePanelTypeResult> CreateAsync(PanelTypeDraft draft, CancellationToken cancellationToken);

    Task<UpdatePanelTypeResult> UpdateAsync(string id, PanelTypeDraft draft, CancellationToken cancellationToken);

    Task<DeletePanelTypeResult> DeleteAsync(string id, CancellationToken cancellationToken);
}
