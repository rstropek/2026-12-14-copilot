using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using SolarApi;

using SolarLogic.Panels;

namespace SolarTests.Api;

/// <summary>The web API with mocked logic: routing, binding, status codes, mapping of outcomes.</summary>
public sealed class PanelTypeEndpointsTests : IDisposable
{
    private static readonly PanelType Standard = new("standard-430", "Standard 430", 1100, 1750, 430, 21.5m, 95m);
    private static readonly PanelTypeResponse StandardResponse = new("standard-430", "Standard 430", 1100, 1750, 430, 21.5m, 95m, 22.3m);
    private static readonly PanelTypeRequest StandardRequest = new("Standard 430", 1100, 1750, 430, 21.5m, 95m);
    private static readonly PanelTypeDraft StandardDraft = new("Standard 430", 1100, 1750, 430, 21.5m, 95m);

    private readonly Mock<IPanelCatalog> _catalog = new(MockBehavior.Strict);
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public PanelTypeEndpointsTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton(_catalog.Object)))
            .CreateClient();
    }

    [Fact]
    public async Task ListPanelTypes_ReturnsPanelTypesWithEfficiency()
    {
        _catalog.Setup(static c => c.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([Standard]);

        PanelTypeResponse[]? response = await _client.GetFromJsonAsync<PanelTypeResponse[]>("/api/panel-types", _cancellationToken);

        Assert.NotNull(response);
        Assert.Equal([StandardResponse], response);
    }

    [Fact]
    public async Task GetPanelType_NotFound_Returns404()
    {
        _catalog.Setup(static c => c.FindAsync("unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindPanelTypeResult(new PanelTypeNotFound("unknown")));

        using HttpResponseMessage response = await _client.GetAsync("/api/panel-types/unknown", _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreatePanelType_Created_Returns201WithLocation()
    {
        _catalog.Setup(static c => c.CreateAsync(StandardDraft, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreatePanelTypeResult(Standard));

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/panel-types", StandardRequest, _cancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/panel-types/standard-430", response.Headers.Location?.AbsolutePath);
        Assert.Equal(StandardResponse, await response.Content.ReadFromJsonAsync<PanelTypeResponse>(_cancellationToken));
    }

    [Fact]
    public async Task CreatePanelType_Rejected_ReturnsMessagesByJsonPropertyName()
    {
        PanelTypeRejected rejected = new(new Dictionary<string, string[]> { ["WidthMm"] = ["Zu schmal."] });
        _catalog.Setup(static c => c.CreateAsync(It.IsAny<PanelTypeDraft>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreatePanelTypeResult(rejected));

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/panel-types", StandardRequest, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal("Zu schmal.", problem.RootElement.GetProperty("errors").GetProperty("widthMm")[0].GetString());
    }

    [Fact]
    public async Task CreatePanelType_EmptyValues_ArePassedToLogic()
    {
        PanelTypeDraft empty = new(null, null, null, null, null, null);
        _catalog.Setup(c => c.CreateAsync(empty, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreatePanelTypeResult(new PanelTypeRejected(new Dictionary<string, string[]>())));

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/panel-types", new { }, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _catalog.Verify(c => c.CreateAsync(empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"widthMm":"wide"}""")]
    [InlineData(/*lang=json,strict*/ """{"widthMm":"1100"}""")]
    [InlineData("not json")]
    public async Task CreatePanelType_UnreadableBody_ReturnsProblemWithoutCallingLogic(string body)
    {
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await _client.PostAsync("/api/panel-types", content, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        _catalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdatePanelType_Updated_Returns200()
    {
        _catalog.Setup(static c => c.UpdateAsync("standard-430", StandardDraft, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdatePanelTypeResult(Standard));

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/panel-types/standard-430", StandardRequest, _cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(StandardResponse, await response.Content.ReadFromJsonAsync<PanelTypeResponse>(_cancellationToken));
    }

    [Fact]
    public async Task UpdatePanelType_NotFound_Returns404()
    {
        _catalog.Setup(static c => c.UpdateAsync("unknown", StandardDraft, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdatePanelTypeResult(new PanelTypeNotFound("unknown")));

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/panel-types/unknown", StandardRequest, _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdatePanelType_Rejected_Returns400()
    {
        _catalog.Setup(static c => c.UpdateAsync("standard-430", StandardDraft, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdatePanelTypeResult(new PanelTypeRejected(new Dictionary<string, string[]> { ["Name"] = ["Doppelt."] })));

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/panel-types/standard-430", StandardRequest, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.NoContent)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task DeletePanelType_ReturnsStatusOfOutcome(bool deleted, HttpStatusCode expected)
    {
        _catalog.Setup(static c => c.DeleteAsync("standard-430", It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleted
                ? new DeletePanelTypeResult(new PanelTypeDeleted("standard-430"))
                : new DeletePanelTypeResult(new PanelTypeNotFound("standard-430")));

        using HttpResponseMessage response = await _client.DeleteAsync("/api/panel-types/standard-430", _cancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(new[] { "Haus Huber" }, "„Standard 430“ wird im Projekt „Haus Huber“ verwendet und kann nicht gelöscht werden.")]
    [InlineData(new[] { "Haus A", "Haus B" }, "„Standard 430“ wird in den Projekten „Haus A“, „Haus B“ verwendet und kann nicht gelöscht werden.")]
    public async Task DeletePanelType_InUse_Returns409NamingTheProjects(string[] projectNames, string message)
    {
        _catalog.Setup(static c => c.DeleteAsync("standard-430", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeletePanelTypeResult(new PanelTypeInUse("standard-430", "Standard 430", projectNames)));

        using HttpResponseMessage response = await _client.DeleteAsync("/api/panel-types/standard-430", _cancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal(message, problem.RootElement.GetProperty("detail").GetString());
        Assert.Equal(projectNames, problem.RootElement.GetProperty("projects").EnumerateArray().Select(static p => p.GetString()));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
