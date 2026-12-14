using Microsoft.AspNetCore.Http.HttpResults;

using SolarLogic.Panels;

namespace SolarApi;

/// <summary>Values of a panel type for create and update. Missing values are reported by the validation.</summary>
public sealed record PanelTypeRequest(string? Name, int? WidthMm, int? HeightMm, int? PowerWp, decimal? WeightKg, decimal? PriceEur)
{
    public PanelTypeDraft ToDraft()
    {
        return new(Name, WidthMm, HeightMm, PowerWp, WeightKg, PriceEur);
    }
}

/// <summary>A panel type. <c>EfficiencyPercent</c> is calculated, with one decimal.</summary>
public sealed record PanelTypeResponse(
    string Id, string Name, int WidthMm, int HeightMm, int PowerWp, decimal WeightKg, decimal PriceEur, decimal EfficiencyPercent)
{
    public static PanelTypeResponse From(PanelType panelType)
    {
        return new(panelType.Id, panelType.Name, panelType.WidthMm, panelType.HeightMm, panelType.PowerWp,
            panelType.WeightKg, panelType.PriceEur, panelType.EfficiencyPercent);
    }
}

public static class PanelTypeEndpoints
{
    extension(IEndpointRouteBuilder api)
    {
        // Tag and endpoint name become the class and method name of the generated Angular client.
        public IEndpointRouteBuilder MapPanelTypeEndpoints()
        {
            RouteGroupBuilder group = api.MapGroup("/panel-types").WithTags("PanelTypes");

            group.MapGet("/", ListPanelTypes)
                .WithName("ListPanelTypes")
                .WithSummary("Lists all panel types, sorted by name.");
            group.MapGet("/{id}", GetPanelType)
                .WithName("GetPanelType")
                .WithSummary("Gets one panel type.");
            group.MapPost("/", CreatePanelType)
                .WithName("CreatePanelType")
                .WithSummary("Creates a panel type. The id is derived from the name and never changes.");
            group.MapPut("/{id}", UpdatePanelType)
                .WithName("UpdatePanelType")
                .WithSummary("Changes a panel type. The id stays the same, even if the name changes.");
            group.MapDelete("/{id}", DeletePanelType)
                .WithName("DeletePanelType")
                .WithSummary("Deletes a panel type. A panel type used in projects is not deleted (409, names the projects).")
                .ProducesProblem(StatusCodes.Status409Conflict);

            return api;
        }
    }

    internal static async Task<Ok<PanelTypeResponse[]>> ListPanelTypes(IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        IReadOnlyList<PanelType> panelTypes = await catalog.ListAsync(cancellationToken);
        return TypedResults.Ok(panelTypes.Select(PanelTypeResponse.From).ToArray());
    }

    internal static async Task<Results<Ok<PanelTypeResponse>, NotFound>> GetPanelType(
        string id, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.FindAsync(id, cancellationToken) switch
        {
            PanelType panelType => TypedResults.Ok(PanelTypeResponse.From(panelType)),
            PanelTypeNotFound => TypedResults.NotFound(),
        };
    }

    internal static async Task<Results<CreatedAtRoute<PanelTypeResponse>, ValidationProblem>> CreatePanelType(
        PanelTypeRequest request, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.CreateAsync(request.ToDraft(), cancellationToken) switch
        {
            PanelType panelType => TypedResults.CreatedAtRoute(
                PanelTypeResponse.From(panelType), "GetPanelType", new RouteValueDictionary { ["id"] = panelType.Id }),
            PanelTypeRejected rejected => ValidationProblems.From(rejected.Errors),
        };
    }

    internal static async Task<Results<Ok<PanelTypeResponse>, NotFound, ValidationProblem>> UpdatePanelType(
        string id, PanelTypeRequest request, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.UpdateAsync(id, request.ToDraft(), cancellationToken) switch
        {
            PanelType panelType => TypedResults.Ok(PanelTypeResponse.From(panelType)),
            PanelTypeNotFound => TypedResults.NotFound(),
            PanelTypeRejected rejected => ValidationProblems.From(rejected.Errors),
        };
    }

    internal static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeletePanelType(
        string id, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.DeleteAsync(id, cancellationToken) switch
        {
            PanelTypeDeleted => TypedResults.NoContent(),
            PanelTypeNotFound => TypedResults.NotFound(),
            PanelTypeInUse inUse => TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Das Modul wird noch verwendet.",
                detail: InUseMessage(inUse),
                extensions: new Dictionary<string, object?> { ["projects"] = inUse.ProjectNames }),
        };
    }

    private static string InUseMessage(PanelTypeInUse inUse)
    {
        string projects = string.Join(", ", inUse.ProjectNames.Select(static name => $"„{name}“"));
        string where = inUse.ProjectNames.Count == 1 ? $"im Projekt {projects}" : $"in den Projekten {projects}";
        return $"„{inUse.Name}“ wird {where} verwendet und kann nicht gelöscht werden.";
    }
}
