using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;

using SolarApi;

namespace SolarTests.Integration;

/// <summary>The real API with the real logic, in memory.</summary>
public sealed class CalculatorApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetSum_ReturnsSum()
    {
        SumResponse? response = await _client.GetFromJsonAsync<SumResponse>("/api/calculator/sum?a=2&b=-5", TestContext.Current.CancellationToken);

        Assert.Equal(new SumResponse(2, -5, -3), response);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar")]
    public async Task ApiDocs_AreAvailableInDevelopment(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
