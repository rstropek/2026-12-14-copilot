namespace SolarLogic.Houses;

/// <summary>A 3D model of a house, see <c>data/houses/README.md</c>. Lengths in mm.</summary>
public sealed record House(string Id, string Name, IReadOnlyList<Point3> Vertices, IReadOnlyList<HouseFace> Faces)
{
    public IEnumerable<HouseFace> RoofFaces => Faces.Where(static face => face.Kind == FaceKind.Roof);
}

/// <summary>x → east, y → north, z → up, in mm.</summary>
public readonly record struct Point3(int X, int Y, int Z);

/// <summary>A flat, convex face. <c>Vertices</c> are indexes into <see cref="House.Vertices"/>, counter-clockwise from outside.</summary>
public sealed record HouseFace(string Id, string Name, FaceKind Kind, IReadOnlyList<int> Vertices);

public enum FaceKind
{
    Wall,
    Roof,
}

/// <summary>Content of a house file. Vertices are <c>[x, y, z]</c> arrays. The file name is the id.</summary>
internal sealed record HouseData(string Name, int[][] Vertices, HouseFace[] Faces)
{
    public House WithId(string id)
    {
        return new(id, Name, [.. Vertices.Select(vertex => ToPoint(id, vertex))], Faces);
    }

    private static Point3 ToPoint(string id, int[] vertex)
    {
        return vertex is [int x, int y, int z]
            ? new(x, y, z)
            : throw new InvalidDataException($"House {id}: a vertex needs exactly three coordinates.");
    }
}
