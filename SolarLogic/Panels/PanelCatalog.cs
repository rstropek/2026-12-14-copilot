using SolarLogic.Storage;

namespace SolarLogic.Panels;

/// <summary>
/// Panel types as JSON files, one per type: <c>{data}/panels/{id}.json</c>. The file name is the id; the file holds
/// <see cref="PanelTypeData"/>, so the calculated efficiency is never stored.
/// </summary>
public sealed class PanelCatalog(DataFolder data) : IPanelCatalog
{
    public async Task<IReadOnlyList<PanelType>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Id, PanelTypeData Item)> files = await data.PanelTypes.ListAsync(cancellationToken);
        return [.. files.Select(static file => file.Item.WithId(file.Id)).OrderBy(static p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<FindPanelTypeResult> FindAsync(string id, CancellationToken cancellationToken)
    {
        return await data.PanelTypes.ReadAsync(id, cancellationToken) is { } panelType
            ? panelType.WithId(id)
            : new PanelTypeNotFound(id);
    }

    public async Task<CreatePanelTypeResult> CreateAsync(PanelTypeDraft draft, CancellationToken cancellationToken)
    {
        return await data.ExclusiveAsync<CreatePanelTypeResult>(async () =>
        {
            IReadOnlyList<PanelType> existing = await ListAsync(cancellationToken);
            return PanelTypeRules.Check(draft, existing) switch
            {
                PanelTypeData panelType => await WriteAsync(data.PanelTypes.FreeId(panelType.Name), panelType, cancellationToken),
                PanelTypeRejected rejected => rejected,
            };
        }, cancellationToken);
    }

    public async Task<UpdatePanelTypeResult> UpdateAsync(string id, PanelTypeDraft draft, CancellationToken cancellationToken)
    {
        return !FileId.IsValid(id)
            ? new PanelTypeNotFound(id)
            : await data.ExclusiveAsync<UpdatePanelTypeResult>(async () =>
            {
                IReadOnlyList<PanelType> existing = await ListAsync(cancellationToken);
                return existing.Any(p => p.Id == id)
                    ? PanelTypeRules.Check(draft, existing.Where(p => p.Id != id)) switch
                    {
                        PanelTypeData panelType => await WriteAsync(id, panelType, cancellationToken),
                        PanelTypeRejected rejected => rejected,
                    }
                    : new PanelTypeNotFound(id);
            }, cancellationToken);
    }

    public async Task<DeletePanelTypeResult> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        return await data.ExclusiveAsync<DeletePanelTypeResult>(async () =>
        {
            if (await data.PanelTypes.ReadAsync(id, cancellationToken) is not { } panelType)
            {
                return new PanelTypeNotFound(id);
            }

            string[] projectNames =
            [
                .. (await data.Projects.ListAsync(cancellationToken))
                    .Where(project => project.Item.Panels.Any(panel => panel.PanelTypeId == id))
                    .Select(static project => project.Item.Name)
                    .Order(StringComparer.OrdinalIgnoreCase),
            ];
            return projectNames.Length > 0
                ? new PanelTypeInUse(id, panelType.Name, projectNames)
                : data.PanelTypes.Delete(id) ? new PanelTypeDeleted(id) : new PanelTypeNotFound(id);
        }, cancellationToken);
    }

    private async Task<PanelType> WriteAsync(string id, PanelTypeData panelType, CancellationToken cancellationToken)
    {
        await data.PanelTypes.WriteAsync(id, panelType, cancellationToken);
        return panelType.WithId(id);
    }
}
