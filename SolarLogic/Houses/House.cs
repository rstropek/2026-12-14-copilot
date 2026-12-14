namespace SolarLogic.Houses;

/// <summary>A 3D model of a house, see <c>data/houses/README.md</c>. Lengths in mm.</summary>
public sealed record House(string Id, string Name, IReadOnlyList<Point3> Vertices, IReadOnlyList<HouseFace> Faces)
{
    public IEnumerable<HouseFace> RoofFaces => Faces.Where(static face => face.Kind == FaceKind.Roof);

    /// <summary>
    /// The corners of a face in its own 2D coordinate system, in the order of the file (counter-clockwise): origin =
    /// first vertex, x along the first edge (the eave of a roof), y perpendicular to it, into the face.
    /// </summary>
    public IReadOnlyList<Point2> Outline(HouseFace face)
    {
        Vector origin = Vector.Of(Vertices[face.Vertices[0]]);
        Vector eave = Vector.Of(Vertices[face.Vertices[1]]) - origin;
        // Faces are strictly convex and counter-clockwise from outside, so any two edges give the outward normal
        Vector normal = eave.Cross(Vector.Of(Vertices[face.Vertices[2]]) - origin);
        Vector xAxis = eave.Normalized();
        Vector yAxis = normal.Cross(eave).Normalized();
        return
        [
            .. face.Vertices.Select(index =>
            {
                Vector point = Vector.Of(Vertices[index]) - origin;
                return new Point2(point.Dot(xAxis), point.Dot(yAxis));
            }),
        ];
    }

    private readonly record struct Vector(double X, double Y, double Z)
    {
        public static Vector Of(Point3 point)
        {
            return new(point.X, point.Y, point.Z);
        }

        public static Vector operator -(Vector a, Vector b)
        {
            return new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public double Dot(Vector other)
        {
            return (X * other.X) + (Y * other.Y) + (Z * other.Z);
        }

        public Vector Cross(Vector other)
        {
            return new((Y * other.Z) - (Z * other.Y), (Z * other.X) - (X * other.Z), (X * other.Y) - (Y * other.X));
        }

        public Vector Normalized()
        {
            double length = Math.Sqrt(Dot(this));
            return new(X / length, Y / length, Z / length);
        }
    }
}

/// <summary>x → east, y → north, z → up, in mm.</summary>
public readonly record struct Point3(int X, int Y, int Z);

/// <summary>A point on a face, in mm. See <see cref="House.Outline"/>.</summary>
public readonly record struct Point2(double X, double Y);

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
