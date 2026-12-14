using Microsoft.AspNetCore.Http.HttpResults;

using SolarLogic.Houses;

namespace SolarApi;

/// <summary>A house with the roof faces panels can be placed on.</summary>
public sealed record HouseResponse(string Id, string Name, RoofFaceResponse[] RoofFaces)
{
    public static HouseResponse From(House house)
    {
        return new(house.Id, house.Name, [.. house.RoofFaces.Select(static face => new RoofFaceResponse(face.Id, face.Name))]);
    }
}

public sealed record RoofFaceResponse(string Id, string Name);

public static class HouseEndpoints
{
    extension(IEndpointRouteBuilder api)
    {
        public IEndpointRouteBuilder MapHouseEndpoints()
        {
            RouteGroupBuilder group = api.MapGroup("/houses").WithTags("Houses");

            group.MapGet("/", ListHouses)
                .WithName("ListHouses")
                .WithSummary("Lists all houses with their roof faces, sorted by name. Houses are read-only.");

            return api;
        }
    }

    internal static async Task<Ok<HouseResponse[]>> ListHouses(IHouseCatalog catalog, CancellationToken cancellationToken)
    {
        IReadOnlyList<House> houses = await catalog.ListAsync(cancellationToken);
        return TypedResults.Ok(houses.Select(HouseResponse.From).ToArray());
    }
}
