using System.Text.Json;

using SolarLogic.Houses;
using SolarLogic.Storage;

namespace SolarTests.Logic;

/// <summary>The committed houses (read-only) and the rules of <c>data/houses/README.md</c>.</summary>
public sealed class HouseCatalogTests : IDisposable
{
    private readonly DataFolder _data = new(Repository.Data);
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public static TheoryData<string> HouseIds => [.. HouseFileIds()];

    private static IEnumerable<string> HouseFileIds()
    {
        return Directory.EnumerateFiles(Path.Join(Repository.Data, "houses"), "*.json").Select(static path => Path.GetFileNameWithoutExtension(path));
    }

    [Fact]
    public async Task List_ReturnsEveryHouseFileSortedByName()
    {
        IReadOnlyList<House> houses = await new HouseCatalog(_data).ListAsync(_cancellationToken);

        Assert.Equal(HouseFileIds().Order(StringComparer.Ordinal), houses.Select(static h => h.Id).Order(StringComparer.Ordinal));
        Assert.Equal(houses.Select(static h => h.Name).Order(StringComparer.OrdinalIgnoreCase), houses.Select(static h => h.Name));
        House hipRoof = houses.Single(static h => h.Id == "hip-roof");
        Assert.Equal(["roof-south", "roof-east", "roof-north", "roof-west"], hipRoof.RoofFaces.Select(static f => f.Id));
    }

    [Theory]
    [MemberData(nameof(HouseIds))]
    public async Task File_HasItsFileNameAsValidId(string id)
    {
        using JsonDocument file = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Join(Repository.Data, "houses", id + ".json"), _cancellationToken));

        Assert.True(FileId.IsValid(id));
        Assert.Equal(id, file.RootElement.GetProperty("id").GetString());
    }

    [Theory]
    [MemberData(nameof(HouseIds))]
    public async Task Faces_HaveUniqueIdsAndNames_AndAtLeastOneRoof(string id)
    {
        House house = await HouseAsync(id);

        Assert.False(string.IsNullOrWhiteSpace(house.Name));
        Assert.All(house.Faces, static face => Assert.False(string.IsNullOrWhiteSpace(face.Name)));
        Assert.Distinct(house.Faces.Select(static face => face.Id));
        Assert.Distinct(house.Faces.Select(static face => face.Name));
        Assert.All(house.Faces, static face => Assert.True(FileId.IsValid(face.Id), face.Id));
        Assert.NotEmpty(house.RoofFaces);
    }

    [Theory]
    [MemberData(nameof(HouseIds))]
    public async Task Faces_AreFlatAndConvex(string id)
    {
        House house = await HouseAsync(id);

        Assert.All(house.Vertices, static v => Assert.True(v.Z >= 0, "Nothing is below the ground."));
        foreach (HouseFace face in house.Faces)
        {
            Assert.True(face.Vertices.Count >= 3, face.Id);
            Assert.Distinct(face.Vertices);
            Assert.All(face.Vertices, index => Assert.InRange(index, 0, house.Vertices.Count - 1));

            Vector[] points = Points(house, face);
            Vector normal = Normal(points);
            Assert.NotEqual(Vector.Zero, normal);
            for (int i = 0; i < points.Length; i++)
            {
                Vector from = points[i];
                Vector edge = points[(i + 1) % points.Length] - from;
                Assert.True((from - points[0]).Dot(normal) == 0, $"{face.Id}: vertex {face.Vertices[i]} is not in the plane.");
                // Convex, counter-clockwise and not self-intersecting: every other vertex is strictly left of every edge
                for (int j = 0; j < points.Length; j++)
                {
                    if (j != i && j != (i + 1) % points.Length)
                    {
                        Assert.True(edge.Cross(points[j] - from).Dot(normal) > 0, $"{face.Id}: not convex at edge {i}.");
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(HouseIds))]
    public async Task Faces_EncloseTheHouseWithNormalsPointingOutward(string id)
    {
        House house = await HouseAsync(id);

        // Closed and consistently oriented: every edge is used once in each direction, except the edges of the
        // missing floor, which are on the ground and used once.
        List<(int From, int To)> edges = [.. house.Faces.SelectMany(static face => face.Vertices.Select((vertex, i) => (vertex, face.Vertices[(i + 1) % face.Vertices.Count])))];
        Assert.Distinct(edges);
        foreach ((int from, int to) in edges)
        {
            bool onGround = house.Vertices[from].Z == 0 && house.Vertices[to].Z == 0;
            Assert.True(edges.Contains((to, from)) != onGround, $"Edge {from} → {to}");
        }

        // With that, a positive volume means all normals point outward (divergence theorem, the floor adds nothing)
        long sixTimesVolume = house.Faces.Sum(face =>
        {
            Vector[] points = Points(house, face);
            return Enumerable.Range(1, points.Length - 2).Sum(i =>
                (points[0].Z + points[i].Z + points[i + 1].Z) * (points[i] - points[0]).Cross(points[i + 1] - points[0]).Z);
        });
        Assert.True(sixTimesVolume > 0);
    }

    [Theory]
    [MemberData(nameof(HouseIds))]
    public async Task RoofFaces_StartWithTheEaveFromLeftToRight(string id)
    {
        House house = await HouseAsync(id);

        foreach (HouseFace roof in house.RoofFaces)
        {
            Vector[] points = Points(house, roof);
            Vector normal = Normal(points);
            Vector eave = points[1] - points[0];
            // Seen from outside, the face lies left of each edge; for the eave, that must be up the slope.
            Vector upTheSlope = normal.Cross(eave);
            bool isFlat = normal.X == 0 && normal.Y == 0;

            Assert.True(normal.Z > 0, $"{roof.Id} faces up.");
            Assert.True(eave.Z == 0, $"{roof.Id}: the eave is horizontal.");
            Assert.True(isFlat ? upTheSlope.Y > 0 : upTheSlope.Z > 0, $"{roof.Id}: the eave runs from left to right, seen from outside.");
            if (isFlat)
            {
                Assert.True(eave.Y == 0 && eave.X > 0, $"{roof.Id}: on a flat roof, the south edge is the eave.");
            }

            Assert.All(points, point => Assert.True((point - points[0]).Dot(upTheSlope) >= 0, $"{roof.Id}: the eave is the lowest edge."));
        }
    }

    public static TheoryData<string, string, Point2[]> RoofOutlines => new()
    {
        { "flat-roof", "roof", [new(0, 0), new(12000, 0), new(12000, 9000), new(0, 9000)] },
        // Rise 3000 over a run of 4000: 5000 up the slope
        { "saddle-roof", "roof-south", [new(0, 0), new(10000, 0), new(10000, 5000), new(0, 5000)] },
        { "saddle-roof", "roof-north", [new(0, 0), new(10000, 0), new(10000, 5000), new(0, 5000)] },
        { "hip-roof", "roof-south", [new(0, 0), new(12000, 0), new(8000, 5000), new(4000, 5000)] },
        { "hip-roof", "roof-east", [new(0, 0), new(8000, 0), new(4000, 5000)] },
        { "hip-roof", "roof-west", [new(0, 0), new(8000, 0), new(4000, 5000)] },
    };

    [Theory]
    [MemberData(nameof(RoofOutlines))]
    public async Task Outline_OfARoofFace_HasTheEaveOnTheXAxisAndRunsUpTheSlope(string houseId, string roofId, Point2[] expected)
    {
        House house = await HouseAsync(houseId);

        IReadOnlyList<Point2> outline = house.Outline(house.Faces.Single(face => face.Id == roofId));

        Assert.Equal(expected.Length, outline.Count);
        Assert.All(expected.Zip(outline), static pair =>
        {
            Assert.Equal(pair.First.X, pair.Second.X, 6);
            Assert.Equal(pair.First.Y, pair.Second.Y, 6);
        });
    }

    public void Dispose()
    {
        _data.Dispose();
    }

    private async Task<House> HouseAsync(string id)
    {
        IReadOnlyList<House> houses = await new HouseCatalog(_data).ListAsync(_cancellationToken);
        return houses.Single(house => house.Id == id);
    }

    private static Vector[] Points(House house, HouseFace face)
    {
        return [.. face.Vertices.Select(index => new Vector(house.Vertices[index].X, house.Vertices[index].Y, house.Vertices[index].Z))];
    }

    /// <summary>Newell's method: exact for integer coordinates, points to where the vertices run counter-clockwise.</summary>
    private static Vector Normal(Vector[] points)
    {
        Vector normal = Vector.Zero;
        for (int i = 0; i < points.Length; i++)
        {
            Vector a = points[i];
            Vector b = points[(i + 1) % points.Length];
            normal += new Vector((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }

        return normal;
    }

    private readonly record struct Vector(long X, long Y, long Z)
    {
        public static Vector Zero { get; } = new(0, 0, 0);

        public static Vector operator +(Vector a, Vector b)
        {
            return new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static Vector operator -(Vector a, Vector b)
        {
            return new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public long Dot(Vector other)
        {
            return (X * other.X) + (Y * other.Y) + (Z * other.Z);
        }

        public Vector Cross(Vector other)
        {
            return new((Y * other.Z) - (Z * other.Y), (Z * other.X) - (X * other.Z), (X * other.Y) - (Y * other.X));
        }
    }
}
