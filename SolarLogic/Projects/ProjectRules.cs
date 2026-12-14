using SolarLogic.Houses;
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
/// Rules for the values of a project. The messages are shown to the user. Whether panels overlap or fit on their
/// roof face is not checked yet.
/// </summary>
internal static class ProjectRules
{
    public const int MaxNameLength = 100;
    public const int MaxCustomerLength = 100;

    /// <summary>A sanity limit for coordinates, far larger than any roof.</summary>
    public const int MaxCoordinateMm = 100_000;

    public static ProjectDraftCheck Check(
        ProjectDraft draft, IEnumerable<string> otherProjectNames, IReadOnlyList<House> houses, IReadOnlySet<string> panelTypeIds)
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
            if (CheckPanel(errors, $"{nameof(ProjectDraft.Panels)}[{index}].", panelDrafts[index], house, panelTypeIds) is { } panel)
            {
                panels.Add(panel);
            }
        }

        return errors.Count == 0 && house is not null
            ? new ProjectData(name, customer, house.Id, panels)
            : new ProjectRejected(errors);
    }

    /// <summary>The panel, or null if it breaks a rule. Without a known house, the roof face is not checked.</summary>
    private static PlacedPanel? CheckPanel(
        Dictionary<string, string[]> errors, string prefix, PlacedPanelDraft draft, House? house, IReadOnlySet<string> panelTypeIds)
    {
        int errorCount = errors.Count;

        AddError(errors, prefix + nameof(PlacedPanelDraft.PanelTypeId), draft.PanelTypeId switch
        {
            null or "" => "Bitte wählen Sie ein Modul.",
            string id when !panelTypeIds.Contains(id) => "Dieses Modul gibt es nicht.",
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
