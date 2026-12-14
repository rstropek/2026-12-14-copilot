namespace SolarLogic.Projects;

public interface IProjectCatalog
{
    /// <summary>All projects, sorted by name.</summary>
    Task<IReadOnlyList<ProjectSummary>> ListAsync(CancellationToken cancellationToken);

    Task<FindProjectResult> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>Derives the id from the name. It never changes afterwards.</summary>
    Task<CreateProjectResult> CreateAsync(ProjectDraft draft, CancellationToken cancellationToken);

    /// <summary>Replaces everything, including all placed panels.</summary>
    Task<UpdateProjectResult> UpdateAsync(string id, ProjectDraft draft, CancellationToken cancellationToken);

    Task<DeleteProjectResult> DeleteAsync(string id, CancellationToken cancellationToken);
}
