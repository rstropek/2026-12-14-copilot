using SolarLogic.Houses;
using SolarLogic.Panels;
using SolarLogic.Storage;

namespace SolarLogic.Projects;

/// <summary>Validated values of a project, without id. Also the content of its file: the file name is the id.</summary>
internal sealed record ProjectData(string Name, string? Customer, string HouseId, IReadOnlyList<PlacedPanel> Panels)
{
    public Project WithId(string id)
    {
        return new(id, Name, Customer, HouseId, Panels);
    }
}

internal readonly union ProjectDraftCheck(ProjectData, ProjectRejected);

/// <summary>
/// Rules for the values of a project. The messages are shown to the user. Panels must lie completely on their roof
/// face and must not overlap; touching is allowed.
/// </summary>
internal static class ProjectRules
{
    public const int MaxNameLength = 100;
    public const int MaxCustomerLength = 100;

    /// <summary>A sanity limit for coordinates, far larger than any roof.</summary>
    public const int MaxCoordinateMm = 100_000;

    public static ProjectDraftCheck Check(
        ProjectDraft draft, IEnumerable<string> otherProjectNames, IReadOnlyList<House> houses, IReadOnlyDictionary<string, PanelTypeData> panelTypes)
    {
        Dictionary<string, string[]> errors = [];

        string name = draft.Name?.Trim() ?? "";
        AddError(errors, nameof(ProjectDraft.Name), name switch
        {
            "" => "Bitte geben Sie einen Namen ein.",
            { Length: > MaxNameLength } => "Der Name darf höchstens 100 Zeichen lang sein.",
            _ when FileId.FromName(name).Length == 0 => "Der Name muss mindestens einen Buchstaben oder eine Ziffer enthalten.",
            _ when otherProjectNames.Any(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase))
                => "Es gibt bereits ein Projekt mit diesem Namen.",
            _ => null,
        });

        string? customer = string.IsNullOrWhiteSpace(draft.Customer) ? null : draft.Customer.Trim();
        AddError(errors, nameof(ProjectDraft.Customer), customer is { Length: > MaxCustomerLength }
            ? "Der Kundenname darf höchstens 100 Zeichen lang sein."
            : null);

        House? house = houses.FirstOrDefault(h => h.Id == draft.HouseId);
        AddError(errors, nameof(ProjectDraft.HouseId), draft.HouseId switch
        {
            null or "" => "Bitte wählen Sie ein Haus.",
            _ when house is null => "Dieses Haus gibt es nicht.",
            _ => null,
        });

        IReadOnlyList<PlacedPanelDraft> panelDrafts = draft.Panels ?? [];
        List<PlacedPanel> panels = [];
        for (int index = 0; index < panelDrafts.Count; index++)
        {
            if (CheckPanel(errors, $"{nameof(ProjectDraft.Panels)}[{index}].", panelDrafts[index], house, panelTypes) is { } panel)
            {
                panels.Add(panel);
            }
        }

        if (house is not null && panels.Count == panelDrafts.Count)
        {
            CheckLayout(errors, house, panels, panelTypes);
        }

        return errors.Count == 0 && house is not null
            ? new ProjectData(name, customer, house.Id, panels)
            : new ProjectRejected(errors);
    }

    /// <summary>The panel, or null if it breaks a rule. Without a known house, the roof face is not checked.</summary>
    private static PlacedPanel? CheckPanel(
        Dictionary<string, string[]> errors, string prefix, PlacedPanelDraft draft, House? house, IReadOnlyDictionary<string, PanelTypeData> panelTypes)
    {
        int errorCount = errors.Count;

        AddError(errors, prefix + nameof(PlacedPanelDraft.PanelTypeId), draft.PanelTypeId switch
        {
            null or "" => "Bitte wählen Sie ein Modul.",
            string id when !panelTypes.ContainsKey(id) => "Dieses Modul gibt es nicht.",
            _ => null,
        });
        AddError(errors, prefix + nameof(PlacedPanelDraft.RoofFaceId), draft.RoofFaceId switch
        {
            null or "" => "Bitte wählen Sie eine Dachfläche.",
            string id when house is not null && !house.RoofFaces.Any(face => face.Id == id)
                => "Diese Dachfläche gibt es bei diesem Haus nicht.",
            _ => null,
        });
        AddError(errors, prefix + nameof(PlacedPanelDraft.XMm), CoordinateError(draft.XMm, "x"));
        AddError(errors, prefix + nameof(PlacedPanelDraft.YMm), CoordinateError(draft.YMm, "y"));
        AddError(errors, prefix + nameof(PlacedPanelDraft.Orientation), draft.Orientation is { } orientation && Enum.IsDefined(orientation)
            ? null
            : "Bitte wählen Sie Hochformat oder Querformat.");

        return errors.Count == errorCount
            && draft is { PanelTypeId: string panelTypeId, RoofFaceId: string roofFaceId, XMm: int x, YMm: int y, Orientation: PanelOrientation o }
            ? new PlacedPanel(panelTypeId, roofFaceId, x, y, o)
            : null;
    }

    /// <summary>Only for panels with valid values: their indexes are the indexes of the draft.</summary>
    private static void CheckLayout(
        Dictionary<string, string[]> errors, House house, List<PlacedPanel> panels, IReadOnlyDictionary<string, PanelTypeData> panelTypes)
    {
        PanelArea[] areas = [.. panels.Select(panel => PanelArea.Of(panel, panelTypes[panel.PanelTypeId].WidthMm, panelTypes[panel.PanelTypeId].HeightMm))];
        Dictionary<string, IReadOnlyList<Point2>> outlines = house.RoofFaces.ToDictionary(static face => face.Id, house.Outline, StringComparer.Ordinal);
        for (int index = 0; index < panels.Count; index++)
        {
            List<string> messages = [];
            if (!areas[index].IsInside(outlines[panels[index].RoofFaceId]))
            {
                messages.Add("Das Modul liegt nicht vollständig auf der Dachfläche.");
            }

            int[] overlapping = [.. Enumerable.Range(0, panels.Count).Where(other =>
                other != index && panels[other].RoofFaceId == panels[index].RoofFaceId && areas[other].Overlaps(areas[index]))];
            if (overlapping.Length > 0)
            {
                string numbers = string.Join(", ", overlapping.Select(static other => other + 1));
                messages.Add(overlapping.Length == 1 ? $"Das Modul überlappt Modul {numbers}." : $"Das Modul überlappt die Module {numbers}.");
            }

            if (messages.Count > 0)
            {
                errors[$"{nameof(ProjectDraft.Panels)}[{index}]"] = [.. messages];
            }
        }
    }

    private static string? CoordinateError(int? value, string axis)
    {
        return value switch
        {
            null => $"Bitte geben Sie {axis} an.",
            < 0 or > MaxCoordinateMm => $"{axis} muss zwischen 0 und 100.000 mm liegen.",
            _ => null,
        };
    }

    private static void AddError(Dictionary<string, string[]> errors, string field, string? error)
    {
        if (error is not null)
        {
            errors[field] = [error];
        }
    }
}
