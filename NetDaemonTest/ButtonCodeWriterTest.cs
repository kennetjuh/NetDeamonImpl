using System.Linq;
using Generate;
using Xunit;

namespace NetDaemonTest;

public class ButtonCodeWriterTest
{
    private static HaRegistrySnapshot Registry(params HaDevice[] devices) => new(
        [new HaArea("keuken", "Keuken"), new HaArea("house", "House"), new HaArea("hal_boven", "Hal boven"), new HaArea("woonkamer", "Woonkamer")],
        devices);

    [Theory]
    [InlineData("Hal boven", "HalBoven")]
    [InlineData("Slaapkamer Caitlyn", "SlaapkamerCaitlyn")]
    [InlineData("3dPrinter", "_3dPrinter")]
    [InlineData("light-kip (old)", "LightKipOld")]
    public void ToIdentifier_MakesValidCSharpName(string name, string expected)
    {
        Assert.Equal(expected, ButtonCodeWriter.ToIdentifier(name));
    }

    [Fact]
    public void ToIdentifier_NoLettersOrDigits_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => ButtonCodeWriter.ToIdentifier("--"));
    }

    [Theory]
    [InlineData("Button Keuken 1", "Keuken", "Keuken1")]
    [InlineData("Button House Inkom", "House", "Inkom")]
    [InlineData("Button Slaapkamer Ken Bed", "SlaapkamerKen", "Bed")]
    [InlineData("Button Slaapkamer Ken", "SlaapkamerKen", "SlaapkamerKen")]
    [InlineData("Button 3dPrinter", "Woonkamer", "_3dPrinter")]
    [InlineData("Remote Bank", "Woonkamer", "RemoteBank")]
    public void ButtonProperty_StripsPrefixAndAreaName(string deviceName, string area, string expected)
    {
        Assert.Equal(expected, ButtonCodeWriter.ButtonProperty(deviceName, area));
    }

    [Fact]
    public void Build_GroupsButtonsPerArea_SortedByName()
    {
        var result = ButtonCodeWriter.Build(Registry(
            new HaDevice("k2", "Button Keuken 2", "keuken"),
            new HaDevice("k1", "Button Keuken 1", "keuken"),
            new HaDevice("h1", "Button House Inkom", "house")));

        Assert.Empty(result.Warnings);
        Assert.Equal(["House", "Keuken"], result.Areas.Select(a => a.Property));
        Assert.Equal(["Keuken1", "Keuken2"], result.Areas[1].Buttons.Select(b => b.Property));
        Assert.Equal("k1", result.Areas[1].Buttons[0].DeviceId);
    }

    [Fact]
    public void Build_AreaWithoutButtons_IsLeftOut()
    {
        var result = ButtonCodeWriter.Build(Registry(new HaDevice("k1", "Button Keuken 1", "keuken")));

        Assert.Equal(["Keuken"], result.Areas.Select(a => a.Property));
    }

    [Fact]
    public void Build_ButtonWithoutArea_IsSkippedWithWarning()
    {
        var result = ButtonCodeWriter.Build(Registry(
            new HaDevice("x", "Button Zolder", null),
            new HaDevice("y", "Button Gone", "deleted_area")));

        Assert.Empty(result.Areas);
        Assert.Equal(2, result.Warnings.Count);
        Assert.Contains("Button Gone", result.Warnings[0]);
        Assert.Contains("Button Zolder", result.Warnings[1]);
    }

    [Fact]
    public void Build_TwoButtonsWithSameName_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ButtonCodeWriter.Build(Registry(
            new HaDevice("a", "Button Keuken 1", "keuken"),
            new HaDevice("b", "Button Keuken-1", "keuken"))));

        Assert.Contains("Keuken1", ex.Message);
    }

    [Fact]
    public void Build_TwoAreasWithSameName_Throws()
    {
        var registry = new HaRegistrySnapshot(
            [new HaArea("keuken", "Keuken"), new HaArea("keuken_2", "keuken")],
            [new HaDevice("a", "Button A", "keuken"), new HaDevice("b", "Button B", "keuken_2")]);

        var ex = Assert.Throws<InvalidOperationException>(() => ButtonCodeWriter.Build(registry));

        Assert.Contains("Keuken", ex.Message);
    }

    [Fact]
    public void WriteCode_WritesAreaClassesAndButtons()
    {
        var result = ButtonCodeWriter.Build(Registry(
            new HaDevice("h1", "Button House Inkom", "house"),
            new HaDevice("w1", "Button \"Bank\"", "woonkamer")));

        var code = ButtonCodeWriter.WriteCode(result);

        Assert.Contains("public static HouseButtons House { get; } = new();", code);
        Assert.Contains("public static IReadOnlyList<ButtonArea> All { get; } = [House, Woonkamer];", code);
        Assert.Contains("public HouseButtons() : base(\"house\", \"House\")", code);
        Assert.Contains("Buttons = [Inkom];", code);
        Assert.Contains("public ButtonDevice Inkom { get; } = new(\"h1\", \"Button House Inkom\");", code);
        Assert.Contains("public ButtonDevice Bank { get; } = new(\"w1\", \"Button \\\"Bank\\\"\");", code);
        Assert.DoesNotContain("\r", code);
    }
}
