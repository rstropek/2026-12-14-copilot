namespace SolarLogic.Projects;

/// <summary>A house with solar panels on its roof faces.</summary>
public sealed record Project(string Id, string Name, string? Customer, string HouseId, IReadOnlyList<PlacedPanel> Panels);

/// <summary>
/// A panel on a roof face of the house. <c>XMm</c> and <c>YMm</c> are its lower left corner in the 2D coordinate
/// system of the roof face (<c>data/houses/README.md</c>).
/// </summary>
public sealed record PlacedPanel(string PanelTypeId, string RoofFaceId, int XMm, int YMm, PanelOrientation Orientation);

/// <summary>
/// Portrait: the height of the panel type runs up the slope. Landscape: its width does. No 0 and no flags, so that
/// neither a missing value nor a combination like "Portrait, Landscape" is a valid orientation.
/// </summary>
public enum PanelOrientation
{
    Portrait = 1,
    Landscape = 2,
}

/// <summary>A project in the list: its house by name, and the number and power of its panels.</summary>
public sealed record ProjectSummary(
    string Id, string Name, string? Customer, string HouseId, string HouseName, int PanelCount, decimal PowerKwp);

/// <summary>Values of a project as entered by a user: anything may be missing or invalid.</summary>
public sealed record ProjectDraft(string? Name, string? Customer, string? HouseId, IReadOnlyList<PlacedPanelDraft>? Panels);

public sealed record PlacedPanelDraft(string? PanelTypeId, string? RoofFaceId, int? XMm, int? YMm, PanelOrientation? Orientation);
