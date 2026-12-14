using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using SolarApi;

using SolarLogic.Calculation;

namespace SolarTests.Api;

/// <summary>The web API with mocked logic: routing, binding, validation, status codes.</summary>
public sealed class CalculatorEndpointsTests : IDisposable
{
    private readonly Mock<ICalculator> _calculator = new(MockBehavior.Strict);
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;

    public CalculatorEndpointsTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton(_calculator.Object)))
            .CreateClient();
    }

    [Fact]
    public async Task GetSum_ValidNumbers_ReturnsResultOfLogic()
    {
        _calculator.Setup(static c => c.Add(2, 3)).Returns(new Sum(42));

        SumResponse? response = await _client.GetFromJsonAsync<SumResponse>("/api/calculator/sum?a=2&b=3", TestContext.Current.CancellationToken);

        Assert.Equal(new SumResponse(2, 3, 42), response);
    }

    [Fact]
    public async Task GetSum_LimitExceeded_ReturnsProblem()
    {
        _calculator.Setup(static c => c.Add(2, 3)).Returns(new LimitExceeded(4));

        using HttpResponseMessage response = await _client.GetAsync("/api/calculator/sum?a=2&b=3", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string problem = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("The sum must be between -4 and 4.", problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a=1000001&b=1")] // out of range
    [InlineData("a=1&b=two")] // not a number
    [InlineData("a=1")] // missing
    public async Task GetSum_InvalidNumbers_ReturnsProblemWithoutCallingLogic(string query)
    {
        using HttpResponseMessage response = await _client.GetAsync($"/api/calculator/sum?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        _calculator.VerifyNoOtherCalls();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
