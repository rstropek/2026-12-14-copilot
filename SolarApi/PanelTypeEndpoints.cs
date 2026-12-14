using System.Text.Json;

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
                .WithSummary("Deletes a panel type.");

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
            PanelTypeRejected rejected => ToValidationProblem(rejected),
        };
    }

    internal static async Task<Results<Ok<PanelTypeResponse>, NotFound, ValidationProblem>> UpdatePanelType(
        string id, PanelTypeRequest request, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.UpdateAsync(id, request.ToDraft(), cancellationToken) switch
        {
            PanelType panelType => TypedResults.Ok(PanelTypeResponse.From(panelType)),
            PanelTypeNotFound => TypedResults.NotFound(),
            PanelTypeRejected rejected => ToValidationProblem(rejected),
        };
    }

    internal static async Task<Results<NoContent, NotFound>> DeletePanelType(
        string id, IPanelCatalog catalog, CancellationToken cancellationToken)
    {
        return await catalog.DeleteAsync(id, cancellationToken) switch
        {
            PanelTypeDeleted => TypedResults.NoContent(),
            PanelTypeNotFound => TypedResults.NotFound(),
        };
    }

    // Keys are the JSON property names of the request, so the client can show each message at its field.
    private static ValidationProblem ToValidationProblem(PanelTypeRejected rejected)
    {
        return TypedResults.ValidationProblem(rejected.Errors.ToDictionary(
            static error => JsonNamingPolicy.CamelCase.ConvertName(error.Key),
            static error => error.Value));
    }
}
