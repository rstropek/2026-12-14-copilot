using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using SolarApi;

using SolarLogic.Houses;
using SolarLogic.Projects;

namespace SolarTests.Integration;

/// <summary>The real API with the real logic, in memory, on a temporary copy of the committed data.</summary>
public sealed class ProjectApiTests : IDisposable
{
    private readonly TemporaryFolder _data = Repository.CopyOfData();
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public ProjectApiTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.UseSetting("DataFolder", _data.Path))
            .CreateClient();
    }

    [Fact]
    public async Task ListHouses_ReturnsTheCommittedHousesWithTheir3DModels()
    {
        HouseResponse[]? houses = await _client.GetFromJsonAsync<HouseResponse[]>("/api/houses", TestJson.Options, _cancellationToken);

        Assert.NotNull(houses);
        Assert.Equal(Directory.GetFiles(Path.Join(_data.Path, "houses"), "*.json").Length, houses.Length);
        HouseResponse saddleRoof = houses.Single(static h => h.Id == "saddle-roof");
        Assert.Equal([10000, 4000, 6000], saddleRoof.Vertices[9]);
        HouseFaceResponse roofSouth = saddleRoof.Faces.Single(static f => f.Id == "roof-south");
        Assert.Equal(("Dach Süd", FaceKind.Roof), (roofSouth.Name, roofSouth.Kind));
        Assert.Equal([4, 5, 9, 8], roofSouth.Vertices);
    }

    [Fact]
    public async Task ListProjects_ReturnsTheCommittedProjects()
    {
        ProjectSummaryResponse[]? projects = await _client.GetFromJsonAsync<ProjectSummaryResponse[]>("/api/projects", _cancellationToken);

        Assert.NotNull(projects);
        Assert.Equal(
            [
                new ProjectSummaryResponse("einfamilienhaus-huber", "Einfamilienhaus Huber", "Familie Huber", "saddle-roof", "Satteldachhaus", 12, 5.16m),
                new ProjectSummaryResponse("neubau-wagner", "Neubau Wagner", null, "hip-roof", "Walmdachhaus", 0, 0m),
            ],
            projects);
    }

    [Fact]
    public async Task GetProject_Huber_HasTwoRowsOfSixPanelsInPortrait()
    {
        ProjectResponse? project = await _client.GetFromJsonAsync<ProjectResponse>("/api/projects/einfamilienhaus-huber", TestJson.Options, _cancellationToken);

        Assert.NotNull(project);
        Assert.All(project.Panels, static p => Assert.Equal(("standard-430", "roof-south", PanelOrientation.Portrait), (p.PanelTypeId, p.RoofFaceId, p.Orientation)));
        int[] columns = [500, 1650, 2800, 3950, 5100, 6250];
        Assert.Equal(
            [.. columns.Select(static x => (x, 500)), .. columns.Select(static x => (x, 2300))],
            project.Panels.Select(static p => (p.XMm, p.YMm)));
    }

    [Fact]
    public async Task Project_CreateUpdateDelete_WritesOnlyTheConfiguredFolder()
    {
        string file = Path.Join(_data.Path, "projects", "test-projekt.json");
        PlacedPanelRequest panel = new("xxl-600", "roof", 0, 0, PanelOrientation.Landscape);

        using HttpResponseMessage created = await _client.PostAsJsonAsync(
            "/api/projects", new ProjectRequest("Test Projekt", null, "flat-roof", []), _cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True(File.Exists(file));
        Assert.False(File.Exists(Path.Join(Repository.Data, "projects", "test-projekt.json")));

        using HttpResponseMessage updated = await _client.PutAsJsonAsync(
            "/api/projects/test-projekt", new ProjectRequest("Test Projekt", "Kunde", "flat-roof", [panel, panel with { YMm = 1150 }]), TestJson.Options, _cancellationToken);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        ProjectSummaryResponse[]? projects = await _client.GetFromJsonAsync<ProjectSummaryResponse[]>("/api/projects", _cancellationToken);
        Assert.Equal(
            new ProjectSummaryResponse("test-projekt", "Test Projekt", "Kunde", "flat-roof", "Flachdachhaus", 2, 1.2m),
            projects?.Single(static p => p.Id == "test-projekt"));

        using HttpResponseMessage deleted = await _client.DeleteAsync("/api/projects/test-projekt", _cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task UpdateProject_UnknownPanelTypeAndRoofFace_Returns400AtThePanels()
    {
        ProjectRequest request = new("Einfamilienhaus Huber", null, "saddle-roof",
        [
            new PlacedPanelRequest("standard-430", "roof-south", 0, 0, PanelOrientation.Portrait),
            new PlacedPanelRequest("unknown", "roof-south", 0, 0, PanelOrientation.Portrait),
            new PlacedPanelRequest("standard-430", "roof-east", 0, 0, PanelOrientation.Portrait),
        ]);

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/projects/einfamilienhaus-huber", request, TestJson.Options, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal(
            ["panels[1].panelTypeId", "panels[2].roofFaceId"],
            problem.RootElement.GetProperty("errors").EnumerateObject().Select(static e => e.Name));
    }

    [Fact]
    public async Task UpdateProject_OverlappingPanels_Returns400AtThePanels()
    {
        ProjectRequest request = new("Einfamilienhaus Huber", null, "saddle-roof",
        [
            new PlacedPanelRequest("standard-430", "roof-south", 0, 0, PanelOrientation.Portrait),
            new PlacedPanelRequest("standard-430", "roof-south", 1050, 0, PanelOrientation.Portrait),
        ]);

        using HttpResponseMessage response = await _client.PutAsJsonAsync("/api/projects/einfamilienhaus-huber", request, TestJson.Options, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        JsonElement errors = problem.RootElement.GetProperty("errors");
        Assert.Equal(["panels[0]", "panels[1]"], errors.EnumerateObject().Select(static e => e.Name));
        Assert.Equal("Das Modul überlappt Modul 1.", errors.GetProperty("panels[1]")[0].GetString());
    }

    [Fact]
    public async Task CreateProject_UnknownHouse_Returns400()
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/projects", new ProjectRequest("Burg", null, "castle", null), _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal("Dieses Haus gibt es nicht.", problem.RootElement.GetProperty("errors").GetProperty("houseId")[0].GetString());
    }

    [Fact]
    public async Task CreateProject_CombinedOrientation_Returns400AtThePanel()
    {
        using StringContent content = new(
            /*lang=json,strict*/ """{"name":"Kombiniert","houseId":"flat-roof","panels":[{"panelTypeId":"xxl-600","roofFaceId":"roof","xMm":0,"yMm":0,"orientation":"Portrait, Landscape"}]}""",
            System.Text.Encoding.UTF8,
            "application/json");

        using HttpResponseMessage response = await _client.PostAsync("/api/projects", content, _cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(_cancellationToken));
        Assert.Equal(["panels[0].orientation"], problem.RootElement.GetProperty("errors").EnumerateObject().Select(static e => e.Name));
    }

    [Theory]
    [InlineData("..%2Fsecret")]
    [InlineData("%2E%2E%2Fsecret")]
    [InlineData("projects%2F..%2F..%2Fsecret")]
    public async Task DeleteProject_PathOutsideFolder_IsNotFound(string id)
    {
        string secret = Path.Join(_data.Path, "secret.json");
        await File.WriteAllTextAsync(secret, "{}", _cancellationToken);

        using HttpResponseMessage response = await _client.DeleteAsync($"/api/projects/{id}", _cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(File.Exists(secret));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _data.Dispose();
    }
}
