using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using SolarApi;

namespace SolarTests.Integration;

/// <summary>The real API with the real logic, in memory, on a temporary copy of the committed data.</summary>
public sealed class PanelTypeApiTests : IDisposable
{
    private readonly TemporaryFolder _data = Repository.CopyOfData();
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public PanelTypeApiTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.UseSetting("DataFolder", _data.Path))
            .CreateClient();
    }

    [Fact]
    public async Task ListPanelTypes_ReturnsTheCommittedPanelTypes()
    {
        PanelTypeResponse[]? response = await _client.GetFromJsonAsync<PanelTypeResponse[]>("/api/panel-types", _cancellationToken);

        Assert.NotNull(response);
        Assert.Equal(["Glas-Glas 450", "Kompakt 300", "Premium 460", "Standard 430", "XXL 600"], response.Select(static p => p.Name));
        Assert.Equal(
            new PanelTypeResponse("standard-430", "Standard 430", 1100, 1750, 430, 21.5m, 95m, 22.3m),
            response.Single(static p => p.Id == "standard-430"));
    }

    [Fact]
    public async Task PanelType_CreateUpdateDelete_WritesOnlyTheConfiguredFolder()
    {
        string file = Path.Join(_data.Path, "panels", "test-500.json");

        using HttpResponseMessage created = await _client.PostAsJsonAsync(
            "/api/panel-types", new PanelTypeRequest("Test 500", 1100, 2000, 500, 24m, 120m), _cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True(File.Exists(file));
        Assert.False(File.Exists(Path.Join(Repository.Data, "panels", "test-500.json")));

        using HttpResponseMessage updated = await _client.PutAsJsonAsync(
            "/api/panel-types/test-500", new PanelTypeRequest("Test 510", 1100, 2000, 510, 24m, 125m), _cancellationToken);
        PanelTypeResponse? panelType = await updated.Content.ReadFromJsonAsync<PanelTypeResponse>(_cancellationToken);
        Assert.Equal(new PanelTypeResponse("test-500", "Test 510", 1100, 2000, 510, 24m, 125m, 23.2m), panelType);

        using HttpResponseMessage deleted = await _client.DeleteAsync("/api/panel-types/test-500", _cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData("..%2Fsecret")]
    [InlineData("..%5Csecret")]
    [InlineData("%2E%2E%2Fsecret")]
    [InlineData("panels%2F..%2F..%2Fsecret")]
    public async Task DeletePanelType_PathOutsideFolder_IsNotFound(string id)
    {
        string secret = Path.Join(_data.Path, "secret.json");
        await File.WriteAllTextAsync(secret, "{}", _cancellationToken);

        using HttpResponseMessage response = await _client.DeleteAsync($"/api/panel-types/{id}", _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(File.Exists(secret));
    }

    [Fact]
    public async Task DeletePanelType_UsedInACommittedProject_IsRefusedAndNamesTheProject()
    {
        using HttpResponseMessage response = await _client.DeleteAsync("/api/panel-types/standard-430", _cancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal(
            "„Standard 430“ wird im Projekt „Einfamilienhaus Huber“ verwendet und kann nicht gelöscht werden.",
            problem.RootElement.GetProperty("detail").GetString());
        Assert.True(File.Exists(Path.Join(_data.Path, "panels", "standard-430.json")));
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar")]
    public async Task ApiDocs_AreAvailableInDevelopment(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path, _cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _data.Dispose();
    }
}
