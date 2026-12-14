using System.Text.Json;

using Microsoft.AspNetCore.Http.HttpResults;

namespace SolarApi;

internal static class ValidationProblems
{
    /// <summary>
    /// Keys become the JSON property paths of the request (<c>Panels[2].RoofFaceId</c> → <c>panels[2].roofFaceId</c>),
    /// so the client can show each message at its field.
    /// </summary>
    public static ValidationProblem From(IReadOnlyDictionary<string, string[]> errors)
    {
        return TypedResults.ValidationProblem(errors.ToDictionary(
            static error => string.Join('.', error.Key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName)),
            static error => error.Value));
    }
}
