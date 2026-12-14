using System.Numerics;

using SolarLogic.Storage;

namespace SolarLogic.Panels;

/// <summary>Validated values of a panel type, without id. Also the content of its file: the file name is the id.</summary>
internal sealed record PanelTypeData(string Name, int WidthMm, int HeightMm, int PowerWp, decimal WeightKg, decimal PriceEur)
{
    public PanelType WithId(string id)
    {
        return new(id, Name, WidthMm, HeightMm, PowerWp, WeightKg, PriceEur);
    }
}

internal readonly union DraftCheck(PanelTypeData, PanelTypeRejected);

/// <summary>Rules for the values of a panel type. The limits are invented; the messages are shown to the user.</summary>
internal static class PanelTypeRules
{
    public const int MaxNameLength = 50;

    public static DraftCheck Check(PanelTypeDraft draft, IEnumerable<PanelType> otherPanelTypes)
    {
        Dictionary<string, string[]> errors = [];

        string name = draft.Name?.Trim() ?? "";
        string? nameError = name switch
        {
            "" => "Bitte geben Sie einen Namen ein.",
            { Length: > MaxNameLength } => "Der Name darf höchstens 50 Zeichen lang sein.",
            _ when FileId.FromName(name).Length == 0 => "Der Name muss mindestens einen Buchstaben oder eine Ziffer enthalten.",
            _ when otherPanelTypes.Any(other => string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase))
                => "Es gibt bereits ein Modul mit diesem Namen.",
            _ => null,
        };
        if (nameError is not null)
        {
            errors[nameof(PanelTypeDraft.Name)] = [nameError];
        }

        CheckNumber(errors, nameof(PanelTypeDraft.WidthMm), draft.WidthMm, 100, 3000, 0,
            "Bitte geben Sie die Breite an.", "Die Breite muss zwischen 100 und 3.000 mm liegen.", "");
        CheckNumber(errors, nameof(PanelTypeDraft.HeightMm), draft.HeightMm, 100, 3000, 0,
            "Bitte geben Sie die Höhe an.", "Die Höhe muss zwischen 100 und 3.000 mm liegen.", "");
        CheckNumber(errors, nameof(PanelTypeDraft.PowerWp), draft.PowerWp, 10, 1000, 0,
            "Bitte geben Sie die Leistung an.", "Die Leistung muss zwischen 10 und 1.000 Wp liegen.", "");
        CheckNumber(errors, nameof(PanelTypeDraft.WeightKg), draft.WeightKg, 0.1m, 100m, 1,
            "Bitte geben Sie das Gewicht an.", "Das Gewicht muss zwischen 0,1 und 100 kg liegen.",
            "Das Gewicht darf höchstens eine Nachkommastelle haben.");
        CheckNumber(errors, nameof(PanelTypeDraft.PriceEur), draft.PriceEur, 0.01m, 10_000m, 2,
            "Bitte geben Sie den Preis an.", "Der Preis muss zwischen 0,01 und 10.000 € liegen.",
            "Der Preis darf höchstens zwei Nachkommastellen haben.");

        return errors.Count == 0
            && draft is { WidthMm: int width, HeightMm: int height, PowerWp: int power, WeightKg: decimal weight, PriceEur: decimal price }
            ? new PanelTypeData(name, width, height, power, weight, price)
            : new PanelTypeRejected(errors);
    }

    private static void CheckNumber<T>(
        Dictionary<string, string[]> errors, string field, T? value, T min, T max, int decimals,
        string missing, string outOfRange, string tooManyDecimals)
        where T : struct, INumber<T>
    {
        string? error = value switch
        {
            null => missing,
            T number when (number < min) || (number > max) => outOfRange,
            T number when decimal.CreateChecked(number) != decimal.Round(decimal.CreateChecked(number), decimals, MidpointRounding.AwayFromZero)
                => tooManyDecimals,
            _ => null,
        };
        if (error is not null)
        {
            errors[field] = [error];
        }
    }
}
