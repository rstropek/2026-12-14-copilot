using Microsoft.AspNetCore.Http.HttpResults;

using SolarLogic.Houses;

namespace SolarApi;

/// <summary>
/// A 3D model of a house, as described in <c>data/houses/README.md</c>: <c>Vertices</c> are <c>[x, y, z]</c> in mm
/// (x → east, y → north, z → up). Panels can be placed on the faces of kind <c>Roof</c>.
/// </summary>
public sealed record HouseResponse(string Id, string Name, int[][] Vertices, HouseFaceResponse[] Faces)
{
    public static HouseResponse From(House house)
    {
        return new(house.Id, house.Name,
            [.. house.Vertices.Select(static v => new[] { v.X, v.Y, v.Z })],
            [.. house.Faces.Select(static face => new HouseFaceResponse(face.Id, face.Name, face.Kind, [.. face.Vertices]))]);
    }
}

/// <summary>
/// A flat, convex face: indexes into <c>Vertices</c>, counter-clockwise from outside. The first two vertices of a
/// roof face are its eave, from left to right as seen from outside.
/// </summary>
public sealed record HouseFaceResponse(string Id, string Name, FaceKind Kind, int[] Vertices);

public static class HouseEndpoints
{
    extension(IEndpointRouteBuilder api)
    {
        public IEndpointRouteBuilder MapHouseEndpoints()
        {
            RouteGroupBuilder group = api.MapGroup("/houses").WithTags("Houses");

            group.MapGet("/", ListHouses)
                .WithName("ListHouses")
                .WithSummary("Lists all houses with their 3D model, sorted by name. Houses are read-only.");

            return api;
        }
    }

    internal static async Task<Ok<HouseResponse[]>> ListHouses(IHouseCatalog catalog, CancellationToken cancellationToken)
    {
        IReadOnlyList<House> houses = await catalog.ListAsync(cancellationToken);
        return TypedResults.Ok(houses.Select(HouseResponse.From).ToArray());
    }
}
