using System.Text.Json;

using SolarLogic.Panels;
using SolarLogic.Projects;
using SolarLogic.Storage;

namespace SolarTests.Logic;

/// <summary>Projects on a temporary copy of the committed houses and panel types, without the committed projects.</summary>
public sealed class ProjectCatalogTests : IDisposable
{
    private static readonly PlacedPanelDraft Panel = new("standard-430", "roof-south", 500, 500, PanelOrientation.Portrait);

    private readonly TemporaryFolder _temporaryFolder = Repository.CopyOfData("houses", "panels");
    private readonly string _folder;
    private readonly DataFolder _data;
    private readonly ProjectCatalog _catalog;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public ProjectCatalogTests()
    {
        _folder = Path.Join(_temporaryFolder.Path, "projects");
        _data = new DataFolder(_temporaryFolder.Path);
        _catalog = new ProjectCatalog(_data);
    }

    private static ProjectDraft Draft(string? name = "Haus Test", params PlacedPanelDraft[] panels)
    {
        return new(name, "Familie Test", "saddle-roof", panels);
    }

    private ProjectRejected Rejected(CreateProjectResult result)
    {
        Assert.False(Directory.Exists(_folder));
        return Assert.IsType<ProjectRejected>(result.Value);
    }

    [Fact]
    public async Task Create_ValidDraft_StoresFileNamedAfterIdWithoutId()
    {
        PlacedPanelDraft landscape = new("premium-460", "roof-north", 1650, 2300, PanelOrientation.Landscape);

        CreateProjectResult result = await _catalog.CreateAsync(Draft(" Haus Test ", Panel, landscape), _cancellationToken);

        Project project = Assert.IsType<Project>(result.Value);
        Assert.Equal(("haus-test", "Haus Test", "Familie Test", "saddle-roof"), (project.Id, project.Name, project.Customer, project.HouseId));
        Assert.Equal(
            [new PlacedPanel("standard-430", "roof-south", 500, 500, PanelOrientation.Portrait), new PlacedPanel("premium-460", "roof-north", 1650, 2300, PanelOrientation.Landscape)],
            project.Panels);
        string json = await File.ReadAllTextAsync(Path.Join(_folder, "haus-test.json"), _cancellationToken);
        using JsonDocument file = JsonDocument.Parse(json);
        Assert.Equal(["name", "customer", "houseId", "panels"], file.RootElement.EnumerateObject().Select(static property => property.Name));
        JsonElement panel = file.RootElement.GetProperty("panels")[1];
        Assert.Equal(["panelTypeId", "roofFaceId", "xMm", "yMm", "orientation"], panel.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("Landscape", panel.GetProperty("orientation").GetString());
    }

    [Fact]
    public async Task Create_WithoutCustomerAndPanels_StoresCustomerAsNull()
    {
        CreateProjectResult result = await _catalog.CreateAsync(new ProjectDraft("Haus Test", "  ", "hip-roof", null), _cancellationToken);

        Project project = Assert.IsType<Project>(result.Value);
        Assert.Null(project.Customer);
        Assert.Empty(project.Panels);
        string json = await File.ReadAllTextAsync(Path.Join(_folder, "haus-test.json"), _cancellationToken);
        using JsonDocument file = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Null, file.RootElement.GetProperty("customer").ValueKind);
    }

    [Fact]
    public async Task Create_NothingEntered_RejectsNameAndHouse()
    {
        CreateProjectResult result = await _catalog.CreateAsync(new ProjectDraft(null, null, null, null), _cancellationToken);

        Assert.Equal(["Name", "HouseId"], Rejected(result).Errors.Keys);
    }

    [Fact]
    public async Task Create_UnknownPanelTypesAndRoofFaces_AreRejectedAtTheirPanel()
    {
        ProjectDraft draft = Draft("Haus Test",
            Panel,
            Panel with { PanelTypeId = "unknown-500" },
            Panel with { RoofFaceId = "roof-east" },
            Panel with { RoofFaceId = "wall-south" });

        CreateProjectResult result = await _catalog.CreateAsync(draft, _cancellationToken);

        ProjectRejected rejected = Rejected(result);
        Assert.Equal(["Panels[1].PanelTypeId", "Panels[2].RoofFaceId", "Panels[3].RoofFaceId"], rejected.Errors.Keys);
        Assert.Equal(["Dieses Modul gibt es nicht."], rejected.Errors["Panels[1].PanelTypeId"]);
        Assert.Equal(["Diese Dachfläche gibt es bei diesem Haus nicht."], rejected.Errors["Panels[3].RoofFaceId"]);
    }

    [Fact]
    public async Task Create_UnknownHouse_IsRejectedWithoutCheckingRoofFaces()
    {
        CreateProjectResult result = await _catalog.CreateAsync(Draft("Haus Test", Panel) with { HouseId = "castle" }, _cancellationToken);

        ProjectRejected rejected = Rejected(result);
        Assert.Equal(["HouseId"], rejected.Errors.Keys);
        Assert.Equal(["Dieses Haus gibt es nicht."], rejected.Errors["HouseId"]);
    }

    public static TheoryData<ProjectDraft, string, string> InvalidDrafts => new()
    {
        { Draft("   "), "Name", "Bitte geben Sie einen Namen ein." },
        { Draft(new string('x', 101)), "Name", "Der Name darf höchstens 100 Zeichen lang sein." },
        { Draft("!?"), "Name", "Der Name muss mindestens einen Buchstaben oder eine Ziffer enthalten." },
        { Draft() with { Customer = new string('x', 101) }, "Customer", "Der Kundenname darf höchstens 100 Zeichen lang sein." },
        { Draft() with { HouseId = "" }, "HouseId", "Bitte wählen Sie ein Haus." },
        { Draft("Haus Test", Panel with { PanelTypeId = null }), "Panels[0].PanelTypeId", "Bitte wählen Sie ein Modul." },
        { Draft("Haus Test", Panel with { RoofFaceId = "" }), "Panels[0].RoofFaceId", "Bitte wählen Sie eine Dachfläche." },
        { Draft("Haus Test", Panel with { XMm = null }), "Panels[0].XMm", "Bitte geben Sie x an." },
        { Draft("Haus Test", Panel with { XMm = -1 }), "Panels[0].XMm", "x muss zwischen 0 und 100.000 mm liegen." },
        { Draft("Haus Test", Panel with { YMm = 100_001 }), "Panels[0].YMm", "y muss zwischen 0 und 100.000 mm liegen." },
        { Draft("Haus Test", Panel with { Orientation = null }), "Panels[0].Orientation", "Bitte wählen Sie Hochformat oder Querformat." },
        { Draft("Haus Test", Panel with { Orientation = (PanelOrientation)7 }), "Panels[0].Orientation", "Bitte wählen Sie Hochformat oder Querformat." },
    };

    [Theory]
    [MemberData(nameof(InvalidDrafts))]
    public async Task Create_InvalidValue_IsRejectedWithMessage(ProjectDraft draft, string field, string message)
    {
        CreateProjectResult result = await _catalog.CreateAsync(draft, _cancellationToken);

        ProjectRejected rejected = Rejected(result);
        Assert.Equal([field], rejected.Errors.Keys);
        Assert.Equal([message], rejected.Errors[field]);
    }

    [Fact]
    public async Task Create_CoordinatesInRange_AreCheckedAgainstTheRoof()
    {
        CreateProjectResult result = await _catalog.CreateAsync(
            Draft("Haus Test", Panel with { XMm = 0, YMm = 0 }, Panel with { XMm = 100_000, YMm = 100_000 }), _cancellationToken);

        ProjectRejected rejected = Rejected(result);
        Assert.Equal(["Panels[1]"], rejected.Errors.Keys);
        Assert.Equal(["Das Modul liegt nicht vollständig auf der Dachfläche."], rejected.Errors["Panels[1]"]);
    }

    [Fact]
    public async Task Create_PanelsTouchingEachOtherAndTheRoofEdges_AreAccepted()
    {
        // roof-south is 10,000 × 5,000 mm, a Standard 430 is 1,100 × 1,750 mm
        CreateProjectResult result = await _catalog.CreateAsync(
            Draft("Haus Test",
                Panel with { XMm = 0, YMm = 0 },
                Panel with { XMm = 1100, YMm = 0 },
                Panel with { XMm = 0, YMm = 1750, Orientation = PanelOrientation.Landscape },
                Panel with { XMm = 8900, YMm = 3250 },
                Panel with { RoofFaceId = "roof-north", XMm = 0, YMm = 0 }),
            _cancellationToken);

        Assert.IsType<Project>(result.Value);
    }

    [Fact]
    public async Task Create_PanelsOverlappingOrBeyondTheRoof_AreRejectedAtTheirPanels()
    {
        CreateProjectResult result = await _catalog.CreateAsync(
            Draft("Haus Test",
                Panel with { XMm = 0 },
                Panel with { XMm = 1099 },
                Panel with { XMm = 500, YMm = 1000 },
                Panel with { XMm = 8901 },
                Panel with { YMm = 3251, XMm = 5000 }),
            _cancellationToken);

        ProjectRejected rejected = Rejected(result);
        Assert.Equal(["Panels[0]", "Panels[1]", "Panels[2]", "Panels[3]", "Panels[4]"], rejected.Errors.Keys);
        Assert.Equal(["Das Modul überlappt die Module 2, 3."], rejected.Errors["Panels[0]"]);
        Assert.Equal(["Das Modul überlappt die Module 1, 3."], rejected.Errors["Panels[1]"]);
        Assert.Equal(["Das Modul überlappt die Module 1, 2."], rejected.Errors["Panels[2]"]);
        Assert.Equal(["Das Modul liegt nicht vollständig auf der Dachfläche."], rejected.Errors["Panels[3]"]);
        Assert.Equal(["Das Modul liegt nicht vollständig auf der Dachfläche."], rejected.Errors["Panels[4]"]);
    }

    [Fact]
    public async Task Create_ATriangularRoof_RejectsPanelsBeyondItsSlopedEdges()
    {
        // roof-east of the hip roof: eave 8,000 mm, apex 5,000 mm up the slope, above the middle of the eave
        PlacedPanelDraft fits = new("kompakt-300", "roof-east", 2000, 0, PanelOrientation.Landscape);

        CreateProjectResult accepted = await _catalog.CreateAsync(new ProjectDraft("Haus A", null, "hip-roof", [fits]), _cancellationToken);
        CreateProjectResult rejected = await _catalog.CreateAsync(
            new ProjectDraft("Haus B", null, "hip-roof", [fits with { XMm = 1000, YMm = 500 }]), _cancellationToken);

        Assert.IsType<Project>(accepted.Value);
        Assert.Equal(["Panels[0]"], Assert.IsType<ProjectRejected>(rejected.Value).Errors.Keys);
    }

    [Fact]
    public async Task Create_NameAlreadyUsed_IsRejected()
    {
        await _catalog.CreateAsync(Draft("Haus Test"), _cancellationToken);

        CreateProjectResult result = await _catalog.CreateAsync(Draft("HAUS TEST "), _cancellationToken);

        ProjectRejected rejected = Assert.IsType<ProjectRejected>(result.Value);
        Assert.Equal(["Es gibt bereits ein Projekt mit diesem Namen."], rejected.Errors["Name"]);
    }

    [Fact]
    public async Task Create_NameWithIdLongerThanAllowed_GetsShortenedNumberedIds()
    {
        // "ü" becomes "ue": 60 letters, 120 characters of id
        string name = new('ü', 60);

        CreateProjectResult first = await _catalog.CreateAsync(Draft(name), _cancellationToken);
        CreateProjectResult second = await _catalog.CreateAsync(Draft(name + "!"), _cancellationToken);

        Assert.Equal(string.Concat(Enumerable.Repeat("ue", 50)), Assert.IsType<Project>(first.Value).Id);
        Assert.Equal(string.Concat(Enumerable.Repeat("ue", 49)) + "-2", Assert.IsType<Project>(second.Value).Id);
    }

    [Fact]
    public async Task Find_FolderMissing_IsNotFound()
    {
        Assert.Equal(new ProjectNotFound("haus-test"), (await _catalog.FindAsync("haus-test", _cancellationToken)).Value);
    }

    [Fact]
    public async Task SaveAndDeleteOfAPanelType_AtTheSameTime_NeverLeaveAProjectWithAnUnknownPanelType()
    {
        PanelCatalog panelCatalog = new(_data);
        for (int round = 0; round < 20; round++)
        {
            string name = $"Test {round}";
            PanelType panelType = Assert.IsType<PanelType>((await panelCatalog.CreateAsync(
                new PanelTypeDraft(name, 1000, 1000, 200, 10m, 10m), _cancellationToken)).Value);

            Task<CreateProjectResult> create = Task.Run(() => _catalog.CreateAsync(Draft(name, Panel with { PanelTypeId = panelType.Id }), _cancellationToken), _cancellationToken);
            Task<DeletePanelTypeResult> delete = Task.Run(() => panelCatalog.DeleteAsync(panelType.Id, _cancellationToken), _cancellationToken);
            await Task.WhenAll(create, delete);

            bool projectSaved = (await create).Value is Project;
            bool panelTypeDeleted = (await delete).Value is PanelTypeDeleted;
            Assert.False(projectSaved && panelTypeDeleted, $"Round {round}");
            Assert.True(projectSaved || panelTypeDeleted, $"Round {round}");
        }
    }

    [Fact]
    public async Task Update_ReplacesEverythingButKeepsId()
    {
        await _catalog.CreateAsync(Draft("Haus Test", Panel, Panel with { RoofFaceId = "roof-north" }), _cancellationToken);

        UpdateProjectResult result = await _catalog.UpdateAsync(
            "haus-test", new ProjectDraft("Haus Neu", null, "flat-roof", [Panel with { RoofFaceId = "roof" }]), _cancellationToken);

        Project project = Assert.IsType<Project>(result.Value);
        Assert.Equal(("haus-test", "Haus Neu", null, "flat-roof"), (project.Id, project.Name, project.Customer, project.HouseId));
        Assert.Equal("roof", Assert.Single(project.Panels).RoofFaceId);
        Assert.Equal(project.Name, Assert.IsType<Project>((await _catalog.FindAsync("haus-test", _cancellationToken)).Value).Name);
    }

    [Fact]
    public async Task Update_OwnNameUnchanged_IsAccepted()
    {
        await _catalog.CreateAsync(Draft("Haus Test"), _cancellationToken);

        UpdateProjectResult result = await _catalog.UpdateAsync("haus-test", Draft("Haus Test", Panel), _cancellationToken);

        Assert.IsType<Project>(result.Value);
    }

    [Fact]
    public async Task Update_UnknownId_IsNotFound()
    {
        UpdateProjectResult result = await _catalog.UpdateAsync("unknown", Draft(), _cancellationToken);

        Assert.Equal(new ProjectNotFound("unknown"), result.Value);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        await _catalog.CreateAsync(Draft("Haus Test"), _cancellationToken);

        DeleteProjectResult result = await _catalog.DeleteAsync("haus-test", _cancellationToken);

        Assert.Equal(new ProjectDeleted("haus-test"), result.Value);
        Assert.Empty(await _catalog.ListAsync(_cancellationToken));
        Assert.Equal(new ProjectNotFound("haus-test"), (await _catalog.DeleteAsync("haus-test", _cancellationToken)).Value);
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData(@"..\secret")]
    [InlineData("projects/../../secret")]
    [InlineData("..")]
    [InlineData("SECRET")]
    public async Task IdsFromOutside_NeverReachAFileOutsideTheFolder(string id)
    {
        string secret = Path.Join(_temporaryFolder.Path, "secret.json");
        string content = /*lang=json,strict*/ """{"name":"Geheim","houseId":"flat-roof","panels":[]}""";
        await File.WriteAllTextAsync(secret, content, _cancellationToken);

        Assert.IsType<ProjectNotFound>((await _catalog.FindAsync(id, _cancellationToken)).Value);
        Assert.IsType<ProjectNotFound>((await _catalog.UpdateAsync(id, Draft(), _cancellationToken)).Value);
        Assert.IsType<ProjectNotFound>((await _catalog.DeleteAsync(id, _cancellationToken)).Value);
        Assert.Equal(content, await File.ReadAllTextAsync(secret, _cancellationToken));
    }

    [Fact]
    public async Task List_ShowsHouseNameAndNumberAndPowerOfPanels_SortedByName()
    {
        PlacedPanelDraft premium = Panel with { PanelTypeId = "premium-460", XMm = 2700 };
        await _catalog.CreateAsync(Draft("Zweites Haus", Panel, Panel with { XMm = 1600 }, premium), _cancellationToken);
        await _catalog.CreateAsync(new ProjectDraft("erstes Haus", null, "hip-roof", []), _cancellationToken);

        IReadOnlyList<ProjectSummary> projects = await _catalog.ListAsync(_cancellationToken);

        Assert.Equal(
            [
                new ProjectSummary("erstes-haus", "erstes Haus", null, "hip-roof", "Walmdachhaus", 0, 0m),
                new ProjectSummary("zweites-haus", "Zweites Haus", "Familie Test", "saddle-roof", "Satteldachhaus", 3, 1.32m),
            ],
            projects);
    }

    public void Dispose()
    {
        _data.Dispose();
        _temporaryFolder.Dispose();
    }
}
