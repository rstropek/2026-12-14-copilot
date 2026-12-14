using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SolarLogic.Storage;

/// <summary>
/// Ids of everything stored as a file: panel types, projects, houses. An id is also a file name, so only lowercase
/// letters, digits and single hyphens are valid: no dots, no slashes, and no names that Windows reserves for devices.
/// </summary>
public static partial class FileId
{
    public const int MaxLength = 100;

    private static readonly HashSet<string> ReservedNames =
    [
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    ];

    public static bool IsValid(string id)
    {
        return id.Length <= MaxLength && ValidId().IsMatch(id) && !ReservedNames.Contains(id);
    }

    /// <summary>"Glas-Glas 450 Süd" → "glas-glas-450-sued". Empty if the name has no letters or digits.</summary>
    public static string FromName(string name)
    {
        StringBuilder id = new();
        foreach (char c in ReplaceGermanLetters(name).Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                id.Append(char.ToLowerInvariant(c));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                && id.Length > 0 && id[^1] != '-')
            {
                id.Append('-');
            }
        }

        return id.ToString().TrimEnd('-');
    }

    private static string ReplaceGermanLetters(string name)
    {
        return name
            .Replace("ä", "ae", StringComparison.Ordinal).Replace("Ä", "Ae", StringComparison.Ordinal)
            .Replace("ö", "oe", StringComparison.Ordinal).Replace("Ö", "Oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal).Replace("Ü", "Ue", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);
    }

    // \z instead of $: "$" also matches before a final line break.
    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex ValidId();
}
