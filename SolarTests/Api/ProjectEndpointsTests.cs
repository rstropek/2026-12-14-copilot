using System.Net;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using SolarApi;

using SolarLogic.Houses;
using SolarLogic.Projects;

namespace SolarTests.Api;

/// <summary>The web API with mocked logic: routing, binding, status codes, mapping of outcomes.</summary>
public sealed class ProjectEndpointsTests : IDisposable
{
    private static readonly Project Huber = new("haus-huber", "Haus Huber", "Familie Huber", "saddle-roof",
        [new PlacedPanel("standard-430", "roof-south", 500, 2300, PanelOrientation.Landscape)]);

    private readonly Mock<IProjectCatalog> _catalog = new(MockBehavior.Strict);
    private readonly Mock<IHouseCatalog> _houses = new(MockBehavior.Strict);
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public ProjectEndpointsTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(_catalog.Object);
                services.AddSingleton(_houses.Object);
            }))
            .CreateClient();
    }

    private async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task ListHouses_ReturnsVerticesAsArraysAndKindsAsText()
    {
        House house = new("tent", "Zelt", [new(0, 0, 0), new(1000, 0, 0), new(500, 0, 800)],
            [new HouseFace("wall", "Wand", FaceKind.Wall, [0, 1, 2]), new HouseFace("roof", "Dach", FaceKind.Roof, [2, 1, 0])]);
        _houses.Setup(static h => h.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([house]);

        using HttpResponseMessage response = await _client.GetAsync("/api/houses", _cancellationToken);

        JsonElement tent = (await JsonAsync(response))[0];
        Assert.Equal(("tent", "Zelt"), (tent.GetProperty("id").GetString(), tent.GetProperty("name").GetString()));
        Assert.Equal("[[0,0,0],[1000,0,0],[500,0,800]]", tent.GetProperty("vertices").GetRawText());
        Assert.Equal(
            /*lang=json,strict*/ """{"id":"roof","name":"Dach","kind":"Roof","vertices":[2,1,0]}""",
            tent.GetProperty("faces")[1].GetRawText());
    }

    [Fact]
    public async Task ListProjects_ReturnsSummaries()
    {
        _catalog.Setup(static c => c.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ProjectSummary("haus-huber", "Haus Huber", null, "saddle-roof", "Satteldachhaus", 12, 5.16m)]);

        ProjectSummaryResponse[]? response = await _client.GetFromJsonAsync<ProjectSummaryResponse[]>("/api/projects", _cancellationToken);

        Assert.NotNull(response);
        Assert.Equal([new ProjectSummaryResponse("haus-huber", "Haus Huber", null, "saddle-roof", "Satteldachhaus", 12, 5.16m)], response);
    }

    [Fact]
    public async Task GetProject_ReturnsPanelsWithOrientationAsText()
    {
        _catalog.Setup(static c => c.FindAsync("haus-huber", It.IsAny<CancellationToken>())).ReturnsAsync(new FindProjectResult(Huber));

        using HttpResponseMessage response = await _client.GetAsync("/api/projects/haus-huber", _cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement panel = (await JsonAsync(response)).GetProperty("panels")[0];
        Assert.Equal(
            /*lang=json,strict*/ """{"panelTypeId":"standard-430","roofFaceId":"roof-south","xMm":500,"yMm":2300,"orientation":"Landscape"}""",
            panel.GetRawText());
    }

    [Fact]
    public async Task GetProject_NotFound_Returns404()
    {
        _catalog.Setup(static c => c.FindAsync("unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindProjectResult(new ProjectNotFound("unknown")));

        using HttpResponseMessage response = await _client.GetAsync("/api/projects/unknown", _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateProject_Created_PassesAllValuesAndReturns201WithLocation()
    {
        ProjectDraft? received = null;
        _catalog.Setup(static c => c.CreateAsync(It.IsAny<ProjectDraft>(), It.IsAny<CancellationToken>()))
            .Callback((ProjectDraft draft, CancellationToken _) => received = draft)
            .ReturnsAsync(new CreateProjectResult(Huber));
        ProjectRequest request = new("Haus Huber", "Familie Huber", "saddle-roof",
            [new PlacedPanelRequest("standard-430", "roof-south", 500, 2300, PanelOrientation.Landscape)]);

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/projects", request, TestJson.Options, _cancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/projects/haus-huber", response.Headers.Location?.AbsolutePath);
        Assert.NotNull(received);
        Assert.Equal(("Haus Huber", "Familie Huber", "saddle-roof"), (received.Name, received.Customer, received.HouseId));
        Assert.Equal([new PlacedPanelDraft("standard-430", "roof-south", 500, 2300, PanelOrientation.Landscape)], received.Panels);
    }

    [Fact]
    public async Task CreateProject_EmptyValuesAndNullPanel_ArePassedToLogic()
    {
        ProjectDraft? received = null;
        _catalog.Setup(static c => c.CreateAsync(It.IsAny<ProjectDraft>(), It.IsAny<CancellationToken>()))
            .Callback((ProjectDraft draft, CancellationToken _) => received = draft)
            .ReturnsAsync(new CreateProjectResult(new ProjectRejected(new Dictionary<string, string[]>())));
        using StringContent content = new(/*lang=json,strict*/ """{"panels":[null, {}]}""", Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await _client.PostAsync("/api/projects", content, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(received);
        Assert.Equal((null, null, null), (received.Name, received.Customer, received.HouseId));
        PlacedPanelDraft empty = new(null, null, null, null, null);
        Assert.Equal([empty, empty], received.Panels);
    }

    [Fact]
    public async Task CreateProject_Rejected_ReturnsMessagesByJsonPropertyPath()
    {
        ProjectRejected rejected = new(new Dictionary<string, string[]>
        {
            ["HouseId"] = ["Kein Haus."],
            ["Panels[2].RoofFaceId"] = ["Keine Dachfläche."],
        });
        _catalog.Setup(static c => c.CreateAsync(It.IsAny<ProjectDraft>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateProjectResult(rejected));

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/projects", new { }, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        JsonElement errors = (await JsonAsync(response)).GetProperty("errors");
        Assert.Equal(["houseId", "panels[2].roofFaceId"], errors.EnumerateObject().Select(static e => e.Name));
        Assert.Equal("Keine Dachfläche.", errors.GetProperty("panels[2].roofFaceId")[0].GetString());
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"panels":[{"orientation":"Diagonal"}]}""")]
    [InlineData(/*lang=json,strict*/ """{"panels":[{"orientation":1}]}""")]
    [InlineData(/*lang=json,strict*/ """{"panels":[{"xMm":"500"}]}""")]
    [InlineData(/*lang=json,strict*/ """{"panels":{}}""")]
    public async Task CreateProject_UnreadableBody_ReturnsProblemWithoutCallingLogic(string body)
    {
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await _client.PostAsync("/api/projects", content, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _catalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateProject_Updated_Returns200()
    {
        _catalog.Setup(static c => c.UpdateAsync("haus-huber", It.IsAny<ProjectDraft>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdateProjectResult(Huber));

        using HttpResponseMessage response = await _client.PutAsJsonAsync(
            "/api/projects/haus-huber",
            new ProjectRequest("Haus Huber", null, "saddle-roof", [new PlacedPanelRequest("standard-430", "roof-south", 0, 0, PanelOrientation.Landscape)]),
            TestJson.Options,
            _cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        ProjectResponse? project = await response.Content.ReadFromJsonAsync<ProjectResponse>(TestJson.Options, _cancellationToken);
        Assert.Equal("Haus Huber", project?.Name);
        Assert.Single(project?.Panels ?? []);
    }

    [Fact]
    public async Task UpdateProject_NotFound_Returns404()
    {
        _catalog.Setup(static c => c.UpdateAsync("unknown", It.IsAny<ProjectDraft>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdateProjectResult(new ProjectNotFound("unknown")));

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/projects/unknown", new { }, _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.NoContent)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task DeleteProject_ReturnsStatusOfOutcome(bool deleted, HttpStatusCode expected)
    {
        _catalog.Setup(static c => c.DeleteAsync("haus-huber", It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleted
                ? new DeleteProjectResult(new ProjectDeleted("haus-huber"))
                : new DeleteProjectResult(new ProjectNotFound("haus-huber")));

        using HttpResponseMessage response = await _client.DeleteAsync("/api/projects/haus-huber", _cancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
