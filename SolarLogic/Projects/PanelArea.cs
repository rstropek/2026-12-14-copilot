using SolarLogic.Houses;

namespace SolarLogic.Projects;

/// <summary>The area a panel covers on its roof face, in the coordinate system of the roof face (mm).</summary>
public readonly record struct PanelArea(int X, int Y, int Width, int Height)
{
    /// <summary>Portrait: the height of the panel type runs up the slope. Landscape: its width does.</summary>
    public static PanelArea Of(PlacedPanel panel, int widthMm, int heightMm)
    {
        return panel.Orientation == PanelOrientation.Landscape
            ? new(panel.XMm, panel.YMm, heightMm, widthMm)
            : new(panel.XMm, panel.YMm, widthMm, heightMm);
    }

    /// <summary>Whether both share more than an edge. Touching is allowed.</summary>
    public bool Overlaps(PanelArea other)
    {
        return X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
    }

    /// <summary>Whether it lies completely on a convex outline with counter-clockwise corners. On the edge counts as inside.</summary>
    public bool IsInside(IReadOnlyList<Point2> outline)
    {
        Point2[] corners = [new(X, Y), new(X + Width, Y), new(X + Width, Y + Height), new(X, Y + Height)];
        for (int i = 0; i < outline.Count; i++)
        {
            Point2 from = outline[i];
            Point2 to = outline[(i + 1) % outline.Count];
            double length = Math.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));
            foreach (Point2 corner in corners)
            {
                // Distance to the left of the edge; the outline is computed with square roots, so allow for rounding
                double distance = (((to.X - from.X) * (corner.Y - from.Y)) - ((to.Y - from.Y) * (corner.X - from.X))) / length;
                if (distance < -Tolerance)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>In mm. Far below the 1 mm resolution of the coordinates.</summary>
    public const double Tolerance = 0.001;
}
