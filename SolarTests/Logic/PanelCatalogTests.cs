using System.Globalization;
using System.Text.Json;

using SolarLogic.Panels;
using SolarLogic.Storage;

namespace SolarTests.Logic;

public sealed class PanelCatalogTests : IDisposable
{
    private readonly TemporaryFolder _temporaryFolder = new();
    private readonly string _folder;
    private readonly DataFolder _data;
    private readonly PanelCatalog _catalog;
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    public PanelCatalogTests()
    {
        _folder = Path.Join(_temporaryFolder.Path, "panels");
        _data = new DataFolder(_temporaryFolder.Path);
        _catalog = new PanelCatalog(_data);
    }

    private static PanelTypeDraft Draft(string? name = "Standard 430")
    {
        return new(name, 1100, 1750, 430, 21.5m, 95m);
    }

    [Theory]
    [InlineData(1100, 1750, 430, "22.3")]
    [InlineData(1000, 1400, 300, "21.4")]
    [InlineData(1000, 1000, 225, "22.5")]
    [InlineData(1000, 2000, 445, "22.3")] // 22.25 rounds away from zero
    public void EfficiencyPercent_IsPowerPerAreaAt1000WattPerSquareMeter(int width, int height, int power, string expected)
    {
        PanelType panelType = new("p", "P", width, height, power, 20m, 100m);

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), panelType.EfficiencyPercent);
    }

    [Fact]
    public async Task Create_ValidDraft_StoresFileNamedAfterIdWithoutIdAndEfficiency()
    {
        CreatePanelTypeResult result = await _catalog.CreateAsync(Draft(" Standard 430 "), _cancellationToken);

        Assert.Equal(new PanelType("standard-430", "Standard 430", 1100, 1750, 430, 21.5m, 95m), result.Value);
        string json = await File.ReadAllTextAsync(Path.Join(_folder, "standard-430.json"), _cancellationToken);
        using JsonDocument file = JsonDocument.Parse(json);
        Assert.Equal(
            ["name", "widthMm", "heightMm", "powerWp", "weightKg", "priceEur"],
            file.RootElement.EnumerateObject().Select(static property => property.Name));
    }

    [Fact]
    public async Task Create_NameWithPathCharacters_StaysInFolder()
    {
        CreatePanelTypeResult result = await _catalog.CreateAsync(Draft("../../Böse Datei"), _cancellationToken);

        Assert.Equal("boese-datei", Assert.IsType<PanelType>(result.Value).Id);
        Assert.Equal(
            [Path.Join(_folder, "boese-datei.json")],
            Directory.EnumerateFiles(_temporaryFolder.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Create_NameAlreadyUsed_IsRejected()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);

        CreatePanelTypeResult result = await _catalog.CreateAsync(Draft(" STANDARD 430"), _cancellationToken);

        PanelTypeRejected rejected = Assert.IsType<PanelTypeRejected>(result.Value);
        Assert.Equal(["Es gibt bereits ein Modul mit diesem Namen."], rejected.Errors[nameof(PanelTypeDraft.Name)]);
    }

    [Fact]
    public async Task Create_IdOfNameTaken_AppendsNumber()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);
        await _catalog.UpdateAsync("standard-430", Draft("Standard 430 alt"), _cancellationToken);

        CreatePanelTypeResult result = await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);

        Assert.Equal("standard-430-2", Assert.IsType<PanelType>(result.Value).Id);
    }

    [Fact]
    public async Task Create_NothingEntered_RejectsEveryField()
    {
        CreatePanelTypeResult result = await _catalog.CreateAsync(new PanelTypeDraft(null, null, null, null, null, null), _cancellationToken);

        PanelTypeRejected rejected = Assert.IsType<PanelTypeRejected>(result.Value);
        Assert.Equal(["Name", "WidthMm", "HeightMm", "PowerWp", "WeightKg", "PriceEur"], rejected.Errors.Keys);
        Assert.Equal(["Bitte geben Sie die Breite an."], rejected.Errors["WidthMm"]);
        Assert.False(Directory.Exists(_folder));
    }

    public static TheoryData<PanelTypeDraft, string, string> InvalidDrafts => new()
    {
        { Draft("   "), "Name", "Bitte geben Sie einen Namen ein." },
        { Draft(new string('x', 51)), "Name", "Der Name darf höchstens 50 Zeichen lang sein." },
        { Draft("!?"), "Name", "Der Name muss mindestens einen Buchstaben oder eine Ziffer enthalten." },
        { Draft() with { WidthMm = 99 }, "WidthMm", "Die Breite muss zwischen 100 und 3.000 mm liegen." },
        { Draft() with { HeightMm = 3001 }, "HeightMm", "Die Höhe muss zwischen 100 und 3.000 mm liegen." },
        { Draft() with { PowerWp = 9 }, "PowerWp", "Die Leistung muss zwischen 10 und 1.000 Wp liegen." },
        { Draft() with { WeightKg = 0.09m }, "WeightKg", "Das Gewicht muss zwischen 0,1 und 100 kg liegen." },
        { Draft() with { WeightKg = 21.55m }, "WeightKg", "Das Gewicht darf höchstens eine Nachkommastelle haben." },
        { Draft() with { PriceEur = 0m }, "PriceEur", "Der Preis muss zwischen 0,01 und 10.000 € liegen." },
        { Draft() with { PriceEur = 95.001m }, "PriceEur", "Der Preis darf höchstens zwei Nachkommastellen haben." },
    };

    [Theory]
    [MemberData(nameof(InvalidDrafts))]
    public async Task Create_InvalidValue_IsRejectedWithMessage(PanelTypeDraft draft, string field, string message)
    {
        CreatePanelTypeResult result = await _catalog.CreateAsync(draft, _cancellationToken);

        PanelTypeRejected rejected = Assert.IsType<PanelTypeRejected>(result.Value);
        Assert.Equal([field], rejected.Errors.Keys);
        Assert.Equal([message], rejected.Errors[field]);
    }

    [Fact]
    public async Task Create_ValuesAtTheLimits_AreAccepted()
    {
        CreatePanelTypeResult small = await _catalog.CreateAsync(new PanelTypeDraft("Klein", 100, 100, 10, 0.1m, 0.01m), _cancellationToken);
        CreatePanelTypeResult large = await _catalog.CreateAsync(
            new PanelTypeDraft(new string('G', 50), 3000, 3000, 1000, 100m, 10_000m), _cancellationToken);

        Assert.IsType<PanelType>(small.Value);
        Assert.IsType<PanelType>(large.Value);
    }

    [Fact]
    public async Task Update_ChangesValuesButKeepsId()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);

        UpdatePanelTypeResult result = await _catalog.UpdateAsync("standard-430", Draft("Standard 440") with { PowerWp = 440 }, _cancellationToken);

        PanelType expected = new("standard-430", "Standard 440", 1100, 1750, 440, 21.5m, 95m);
        Assert.Equal(expected, result.Value);
        Assert.Equal([expected], await _catalog.ListAsync(_cancellationToken));
    }

    [Fact]
    public async Task Update_OwnNameUnchanged_IsAccepted()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);

        UpdatePanelTypeResult result = await _catalog.UpdateAsync("standard-430", Draft("Standard 430") with { PriceEur = 99m }, _cancellationToken);

        Assert.Equal(99m, Assert.IsType<PanelType>(result.Value).PriceEur);
    }

    [Fact]
    public async Task Update_NameOfAnotherPanelType_IsRejected()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);
        await _catalog.CreateAsync(Draft("Premium 460"), _cancellationToken);

        UpdatePanelTypeResult result = await _catalog.UpdateAsync("premium-460", Draft("Standard 430"), _cancellationToken);

        Assert.IsType<PanelTypeRejected>(result.Value);
    }

    [Fact]
    public async Task Update_UnknownId_IsNotFound()
    {
        UpdatePanelTypeResult result = await _catalog.UpdateAsync("unknown", Draft(), _cancellationToken);

        Assert.Equal(new PanelTypeNotFound("unknown"), result.Value);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);

        DeletePanelTypeResult result = await _catalog.DeleteAsync("standard-430", _cancellationToken);

        Assert.Equal(new PanelTypeDeleted("standard-430"), result.Value);
        Assert.Empty(await _catalog.ListAsync(_cancellationToken));
        Assert.Equal(new PanelTypeNotFound("standard-430"), (await _catalog.DeleteAsync("standard-430", _cancellationToken)).Value);
    }

    [Fact]
    public async Task Delete_UsedInProjects_IsRefusedWithSortedProjectNames()
    {
        await _catalog.CreateAsync(Draft("Standard 430"), _cancellationToken);
        await WriteProjectAsync("zweites-projekt", "Zweites Projekt", "standard-430");
        await WriteProjectAsync("erstes-projekt", "erstes Projekt", "standard-430");
        await WriteProjectAsync("anderes-modul", "Anderes Modul", "premium-460");

        DeletePanelTypeResult result = await _catalog.DeleteAsync("standard-430", _cancellationToken);

        PanelTypeInUse inUse = Assert.IsType<PanelTypeInUse>(result.Value);
        Assert.Equal(("standard-430", "Standard 430"), (inUse.Id, inUse.Name));
        Assert.Equal(["erstes Projekt", "Zweites Projekt"], inUse.ProjectNames);
        Assert.True(File.Exists(Path.Join(_folder, "standard-430.json")));
    }

    private async Task WriteProjectAsync(string id, string name, string panelTypeId)
    {
        string projects = Path.Join(_temporaryFolder.Path, "projects");
        Directory.CreateDirectory(projects);
        string panel = $$"""{"panelTypeId":"{{panelTypeId}}","roofFaceId":"roof","xMm":0,"yMm":0,"orientation":"Portrait"}""";
        await File.WriteAllTextAsync(
            Path.Join(projects, id + ".json"), $$"""{"name":"{{name}}","customer":null,"houseId":"flat-roof","panels":[{{panel}}]}""", _cancellationToken);
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData(@"..\secret")]
    [InlineData("panels/../../secret")]
    [InlineData("..")]
    [InlineData("SECRET")]
    public async Task IdsFromOutside_NeverReachAFileOutsideTheFolder(string id)
    {
        string secret = Path.Join(_temporaryFolder.Path, "secret.json");
        string content = /*lang=json,strict*/ """{"name":"Geheim","widthMm":1000,"heightMm":1000,"powerWp":200,"weightKg":10,"priceEur":10}""";
        await File.WriteAllTextAsync(secret, content, _cancellationToken);

        Assert.IsType<PanelTypeNotFound>((await _catalog.FindAsync(id, _cancellationToken)).Value);
        Assert.IsType<PanelTypeNotFound>((await _catalog.UpdateAsync(id, Draft(), _cancellationToken)).Value);
        Assert.IsType<PanelTypeNotFound>((await _catalog.DeleteAsync(id, _cancellationToken)).Value);
        Assert.Equal(content, await File.ReadAllTextAsync(secret, _cancellationToken));
    }

    [Fact]
    public async Task List_IsSortedByName()
    {
        await _catalog.CreateAsync(Draft("XXL 600"), _cancellationToken);
        await _catalog.CreateAsync(Draft("glas-Glas 450"), _cancellationToken);
        await _catalog.CreateAsync(Draft("Kompakt 300"), _cancellationToken);

        IReadOnlyList<PanelType> panelTypes = await _catalog.ListAsync(_cancellationToken);

        Assert.Equal(["glas-Glas 450", "Kompakt 300", "XXL 600"], panelTypes.Select(static p => p.Name));
    }

    [Fact]
    public async Task List_FolderMissing_IsEmpty()
    {
        Assert.Empty(await _catalog.ListAsync(_cancellationToken));
    }

    public void Dispose()
    {
        _data.Dispose();
        _temporaryFolder.Dispose();
    }
}
