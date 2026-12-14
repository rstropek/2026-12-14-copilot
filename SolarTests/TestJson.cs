using System.Text.Json;
using System.Text.Json.Serialization;

namespace SolarTests;

internal static class TestJson
{
    /// <summary>Like the API: enums as text.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };
}
