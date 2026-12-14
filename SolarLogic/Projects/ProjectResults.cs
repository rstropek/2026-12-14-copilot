namespace SolarLogic.Projects;

/// <summary>Every outcome of <see cref="IProjectCatalog.FindAsync"/>.</summary>
public readonly union FindProjectResult(Project, ProjectNotFound);

/// <summary>Every outcome of <see cref="IProjectCatalog.CreateAsync"/>.</summary>
public readonly union CreateProjectResult(Project, ProjectRejected);

/// <summary>Every outcome of <see cref="IProjectCatalog.UpdateAsync"/>.</summary>
public readonly union UpdateProjectResult(Project, ProjectNotFound, ProjectRejected);

/// <summary>Every outcome of <see cref="IProjectCatalog.DeleteAsync"/>.</summary>
public readonly union DeleteProjectResult(ProjectDeleted, ProjectNotFound);

public sealed record ProjectNotFound(string Id);

/// <summary>
/// The draft breaks a rule. Key: property path in <see cref="ProjectDraft"/>, for example <c>Panels[2].RoofFaceId</c>;
/// value: German messages for the user.
/// </summary>
public sealed record ProjectRejected(IReadOnlyDictionary<string, string[]> Errors);

public sealed record ProjectDeleted(string Id);
