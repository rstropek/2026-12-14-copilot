using SolarLogic.Panels;

namespace SolarTests.Logic;

public sealed class PanelTypeIdTests
{
    [Theory]
    [InlineData("Standard 430", "standard-430")]
    [InlineData("Glas-Glas 450", "glas-glas-450")]
    [InlineData("  XXL   600 ", "xxl-600")]
    [InlineData("Größe Süd", "groesse-sued")]
    [InlineData("Café Élan", "cafe-elan")]
    [InlineData("../../etc/passwd", "etc-passwd")]
    [InlineData(@"..\..\Windows", "windows")]
    [InlineData("!!!", "")]
    public void FromName_ReturnsSafeId(string name, string expected)
    {
        Assert.Equal(expected, PanelTypeId.FromName(name));
    }

    [Theory]
    [InlineData("standard-430", true)]
    [InlineData("a", true)]
    [InlineData("", false)]
    [InlineData("..", false)]
    [InlineData("../secret", false)]
    [InlineData(@"..\secret", false)]
    [InlineData("sub/secret", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("secret.json", false)]
    [InlineData("secret\n", false)]
    [InlineData("Secret", false)]
    [InlineData("-secret", false)]
    [InlineData("secret--2", false)]
    [InlineData("nul", false)]
    [InlineData("com1", false)]
    public void IsValid_AcceptsOnlyPlainFileNames(string id, bool expected)
    {
        Assert.Equal(expected, PanelTypeId.IsValid(id));
    }

    [Fact]
    public void IsValid_TooLong_ReturnsFalse()
    {
        Assert.False(PanelTypeId.IsValid(new string('a', PanelTypeId.MaxLength + 1)));
    }
}
