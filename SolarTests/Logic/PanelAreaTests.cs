using SolarLogic.Houses;
using SolarLogic.Projects;

namespace SolarTests.Logic;

public sealed class PanelAreaTests
{
    private static readonly Point2[] Triangle = [new(0, 0), new(8000, 0), new(4000, 5000)];

    [Fact]
    public void Of_Landscape_SwapsWidthAndHeight()
    {
        PlacedPanel panel = new("standard-430", "roof", 500, 700, PanelOrientation.Landscape);

        Assert.Equal(new PanelArea(500, 700, 1750, 1100), PanelArea.Of(panel, 1100, 1750));
        Assert.Equal(new PanelArea(500, 700, 1100, 1750), PanelArea.Of(panel with { Orientation = PanelOrientation.Portrait }, 1100, 1750));
    }

    [Theory]
    [InlineData(1000, 0, false)]
    [InlineData(0, 2000, false)]
    [InlineData(999, 1999, true)]
    [InlineData(-999, -1999, true)]
    [InlineData(0, 0, true)]
    public void Overlaps_OnlyWhenMoreThanAnEdgeIsShared(int dx, int dy, bool overlaps)
    {
        PanelArea area = new(5000, 5000, 1000, 2000);

        Assert.Equal(overlaps, area.Overlaps(area with { X = area.X + dx, Y = area.Y + dy }));
        Assert.Equal(overlaps, (area with { X = area.X + dx, Y = area.Y + dy }).Overlaps(area));
    }

    [Theory]
    // Corners on the sloped edges: y = 5000 / 4000 · x on the left
    [InlineData(2000, 0, 4000, 2500, true)]
    [InlineData(1999, 0, 4000, 2500, false)]
    [InlineData(3000, 0, 2000, 3750, true)]
    [InlineData(3000, 0, 2000, 3751, false)]
    [InlineData(0, 0, 8000, 1, false)]
    [InlineData(0, -1, 100, 100, false)]
    public void IsInside_OnTheEdgeCountsAsInside(int x, int y, int width, int height, bool inside)
    {
        Assert.Equal(inside, new PanelArea(x, y, width, height).IsInside(Triangle));
    }
}
