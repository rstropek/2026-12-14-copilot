using SolarLogic.Houses;
using SolarLogic.Panels;
using SolarLogic.Storage;

namespace SolarLogic.Projects;

/// <summary>
/// Projects as JSON files, one per project: <c>{data}/projects/{id}.json</c>. The file name is the id; the file
/// holds <see cref="ProjectData"/>. Houses and panel types are referenced by id.
/// </summary>
public sealed class ProjectCatalog(DataFolder data) : IProjectCatalog
{
    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(CancellationToken cancellationToken)
    {
        // Combines projects, houses and panel types: one consistent state, not a project from before a change
        // and the panel types from after it
        return await data.ExclusiveAsync(() => ListSummariesAsync(cancellationToken), cancellationToken);
    }

    private async Task<IReadOnlyList<ProjectSummary>> ListSummariesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Id, ProjectData Item)> projects = await data.Projects.ListAsync(cancellationToken);
        Dictionary<string, string> houseNames = (await data.Houses.ListAsync(cancellationToken))
            .ToDictionary(static file => file.Id, static file => file.Item.Name, StringComparer.Ordinal);
        Dictionary<string, int> powerWp = (await data.PanelTypes.ListAsync(cancellationToken))
            .ToDictionary(static file => file.Id, static file => file.Item.PowerWp, StringComparer.Ordinal);

        return
        [
            .. projects
                .Select(project => new ProjectSummary(
                    project.Id,
                    project.Item.Name,
                    project.Item.Customer,
                    project.Item.HouseId,
                    houseNames.GetValueOrDefault(project.Item.HouseId, project.Item.HouseId),
                    project.Item.Panels.Count,
                    project.Item.Panels.Sum(panel => powerWp.GetValueOrDefault(panel.PanelTypeId)) / 1000m))
                .OrderBy(static p => p.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    public async Task<FindProjectResult> FindAsync(string id, CancellationToken cancellationToken)
    {
        return await data.Projects.ReadAsync(id, cancellationToken) is { } project
            ? project.WithId(id)
            : new ProjectNotFound(id);
    }

    public async Task<CreateProjectResult> CreateAsync(ProjectDraft draft, CancellationToken cancellationToken)
    {
        return await data.ExclusiveAsync<CreateProjectResult>(async () =>
        {
            IReadOnlyList<(string Id, ProjectData Item)> existing = await data.Projects.ListAsync(cancellationToken);
            return await CheckAsync(draft, existing, cancellationToken) switch
            {
                ProjectData project => await WriteAsync(data.Projects.FreeId(project.Name), project, cancellationToken),
                ProjectRejected rejected => rejected,
            };
        }, cancellationToken);
    }

    public async Task<UpdateProjectResult> UpdateAsync(string id, ProjectDraft draft, CancellationToken cancellationToken)
    {
        return !FileId.IsValid(id)
            ? new ProjectNotFound(id)
            : await data.ExclusiveAsync<UpdateProjectResult>(async () =>
            {
                IReadOnlyList<(string Id, ProjectData Item)> existing = await data.Projects.ListAsync(cancellationToken);
                return existing.Any(p => p.Id == id)
                    ? await CheckAsync(draft, existing.Where(p => p.Id != id), cancellationToken) switch
                    {
                        ProjectData project => await WriteAsync(id, project, cancellationToken),
                        ProjectRejected rejected => rejected,
                    }
                    : new ProjectNotFound(id);
            }, cancellationToken);
    }

    public async Task<DeleteProjectResult> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        return await data.ExclusiveAsync(
            () => Task.FromResult<DeleteProjectResult>(data.Projects.Delete(id) ? new ProjectDeleted(id) : new ProjectNotFound(id)),
            cancellationToken);
    }

    private async Task<ProjectDraftCheck> CheckAsync(
        ProjectDraft draft, IEnumerable<(string Id, ProjectData Item)> otherProjects, CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Id, HouseData Item)> houses = await data.Houses.ListAsync(cancellationToken);
        IReadOnlyList<(string Id, PanelTypeData Item)> panelTypes = await data.PanelTypes.ListAsync(cancellationToken);
        return ProjectRules.Check(
            draft,
            otherProjects.Select(static p => p.Item.Name),
            [.. houses.Select(static file => file.Item.WithId(file.Id))],
            panelTypes.ToDictionary(static file => file.Id, static file => file.Item, StringComparer.Ordinal));
    }

    private async Task<Project> WriteAsync(string id, ProjectData project, CancellationToken cancellationToken)
    {
        await data.Projects.WriteAsync(id, project, cancellationToken);
        return project.WithId(id);
    }
}
