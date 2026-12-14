using Microsoft.AspNetCore.Http.HttpResults;

using SolarLogic.Projects;

namespace SolarApi;

/// <summary>Values of a project for create and update. Missing values are reported by the validation.</summary>
public sealed record ProjectRequest(string? Name, string? Customer, string? HouseId, PlacedPanelRequest[]? Panels)
{
    public ProjectDraft ToDraft()
    {
        // A null element in the JSON array is reported like a panel without values
        return new(Name, Customer, HouseId, Panels?.Select(static panel => panel?.ToDraft() ?? PlacedPanelRequest.Empty).ToArray());
    }
}

/// <summary>A panel on a roof face. <c>XMm</c> and <c>YMm</c> are its lower left corner on the roof face.</summary>
public sealed record PlacedPanelRequest(string? PanelTypeId, string? RoofFaceId, int? XMm, int? YMm, PanelOrientation? Orientation)
{
    internal static readonly PlacedPanelDraft Empty = new(null, null, null, null, null);

    public PlacedPanelDraft ToDraft()
    {
        return new(PanelTypeId, RoofFaceId, XMm, YMm, Orientation);
    }
}

/// <summary>A project in the list. <c>PowerKwp</c> is the sum of all its panels.</summary>
public sealed record ProjectSummaryResponse(
    string Id, string Name, string? Customer, string HouseId, string HouseName, int PanelCount, decimal PowerKwp)
{
    public static ProjectSummaryResponse From(ProjectSummary project)
    {
        return new(project.Id, project.Name, project.Customer, project.HouseId, project.HouseName, project.PanelCount, project.PowerKwp);
    }
}

public sealed record ProjectResponse(string Id, string Name, string? Customer, string HouseId, PlacedPanelResponse[] Panels)
{
    public static ProjectResponse From(Project project)
    {
        return new(project.Id, project.Name, project.Customer, project.HouseId,
            [.. project.Panels.Select(static p => new PlacedPanelResponse(p.PanelTypeId, p.RoofFaceId, p.XMm, p.YMm, p.Orientation))]);
    }
}

/// <summary>A panel on a roof face. <c>XMm</c> and <c>YMm</c> are its lower left corner on the roof face.</summary>
public sealed record PlacedPanelResponse(string PanelTypeId, string RoofFaceId, int XMm, int YMm, PanelOrientation Orientation);

public static class ProjectEndpoints
{
    extension(IEndpointRouteBuilder api)
    {
        public IEndpointRouteBuilder MapProjectEndpoints()
        {
            RouteGroupBuilder group = api.MapGroup("/projects").WithTags("Projects");

            group.MapGet("/", ListProjects)
                .WithName("ListProjects")
                .WithSummary("Lists all projects with house name, number of panels and power, sorted by name.");
            group.MapGet("/{id}", GetProject)
                .WithName("GetProject")
                .WithSummary("Gets one project with all its panels.");
            group.MapPost("/", CreateProject)
                .WithName("CreateProject")
                .WithSummary("Creates a project. The id is derived from the name and never changes.");
            group.MapPut("/{id}", UpdateProject)
                .WithName("UpdateProject")
                .WithSummary("Replaces a project, including all its panels. The id stays the same.");
            group.MapDelete("/{id}", DeleteProject)
                .WithName("DeleteProject")
                .WithSummary("Deletes a project.");

            return api;
        }
    }

    internal static async Task<Ok<ProjectSummaryResponse[]>> ListProjects(IProjectCatalog catalog, CancellationToken cancellationToken)
    {
        IReadOnlyList<ProjectSummary> projects = await catalog.ListAsync(cancellationToken);
        return TypedResults.Ok(projects.Select(ProjectSummaryResponse.From).ToArray());
    }

    internal static async Task<Results<Ok<ProjectResponse>, NotFound>> GetProject(
        string id, IProjectCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.FindAsync(id, cancellationToken) switch
        {
            Project project => TypedResults.Ok(ProjectResponse.From(project)),
            ProjectNotFound => TypedResults.NotFound(),
        };
    }

    internal static async Task<Results<CreatedAtRoute<ProjectResponse>, ValidationProblem>> CreateProject(
        ProjectRequest request, IProjectCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.CreateAsync(request.ToDraft(), cancellationToken) switch
        {
            Project project => TypedResults.CreatedAtRoute(
                ProjectResponse.From(project), "GetProject", new RouteValueDictionary { ["id"] = project.Id }),
            ProjectRejected rejected => ValidationProblems.From(rejected.Errors),
        };
    }

    internal static async Task<Results<Ok<ProjectResponse>, NotFound, ValidationProblem>> UpdateProject(
        string id, ProjectRequest request, IProjectCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.UpdateAsync(id, request.ToDraft(), cancellationToken) switch
        {
            Project project => TypedResults.Ok(ProjectResponse.From(project)),
            ProjectNotFound => TypedResults.NotFound(),
            ProjectRejected rejected => ValidationProblems.From(rejected.Errors),
        };
    }

    internal static async Task<Results<NoContent, NotFound>> DeleteProject(
        string id, IProjectCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.DeleteAsync(id, cancellationToken) switch
        {
            ProjectDeleted => TypedResults.NoContent(),
            ProjectNotFound => TypedResults.NotFound(),
        };
    }
}
