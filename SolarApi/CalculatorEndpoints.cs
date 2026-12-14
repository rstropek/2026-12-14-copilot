using System.ComponentModel.DataAnnotations;
using System.Globalization;

using Microsoft.AspNetCore.Http.HttpResults;

using SolarLogic.Calculation;

namespace SolarApi;

/// <summary>Response of <c>GET /api/calculator/sum</c>.</summary>
public sealed record SumResponse(int A, int B, int Sum);

public static class CalculatorEndpoints
{
    extension(IEndpointRouteBuilder api)
    {
        // Tag and endpoint name become the class and method name of the generated Angular client.
        public IEndpointRouteBuilder MapCalculatorEndpoints()
        {
            RouteGroupBuilder group = api.MapGroup("/calculator").WithTags("Calculator");

            group.MapGet("/sum", GetSum)
                .WithName("GetSum")
                .WithSummary("Adds two whole numbers.");

            return api;
        }
    }

    internal static Results<Ok<SumResponse>, ValidationProblem> GetSum(
        [Range(-Calculator.Limit, Calculator.Limit)] int a,
        [Range(-Calculator.Limit, Calculator.Limit)] int b,
        ICalculator calculator)
    {
        return calculator.Add(a, b) switch
        {
            Sum sum => TypedResults.Ok(new SumResponse(a, b, sum.Value)),
            LimitExceeded exceeded => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sum"] = [string.Create(CultureInfo.InvariantCulture, $"The sum must be between -{exceeded.Limit} and {exceeded.Limit}.")],
            }),
        };
    }
}
