using Microsoft.Extensions.Logging;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonTest.Apps.Helpers;
using NetDaemonTest.TestLights;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Modules;

/// <summary>
/// Every test checks the exact command that is sent to the light, not only the returned value.
/// </summary>
public class LightControlTest : HaContextTestBase
{
    private const string LightId = "light.test";
    private const int Warm = 2000;
    private const int White = 6500;

    private readonly Mock<ILuxBasedBrightness> luxMock = new(MockBehavior.Strict);
    private readonly Mock<ILogger<LightControl>> loggerMock = new();
    private readonly Mock<ISettingsProvider> settingsMock = new(MockBehavior.Strict);
    private readonly BrightnessDefaults brightness = new();
    private readonly LightControl sut;

    public LightControlTest()
    {
        sut = new LightControl(haContextMock.Object, luxMock.Object, settingsMock.Object, loggerMock.Object);
        brightness.Apply(settingsMock);
    }

    private TestLightColorTemp ColorTempLight(string state, double? brightness = null, double? colorTemp = null) => new(haContextMock.Object, LightId)
    {
        State = state,
        Brightness = brightness,
        ColorTemp = colorTemp,
        MinColorTempKelvin = Warm,
        MaxColorTempKelvin = White
    };

    private TestLightBrightness BrightnessLight(string state, double? brightness = null) => new(haContextMock.Object, LightId) { State = state, Brightness = brightness };

    private TestLightOnOff OnOffLight(string state) => new(haContextMock.Object, LightId) { State = state };

    private TestLightHs HsLight(string state) => new(haContextMock.Object, LightId) { State = state };

    /// <summary>A light with colour mode xy, which the other test lights do not have.</summary>
    private LightEntity XyLight()
    {
        var attributes = NetDaemonTest.Apps.Helpers.TestExtensions.AsJsonElement(new { supported_color_modes = new[] { "xy" } });
        haContextMock.Setup(x => x.GetState(LightId)).Returns(new EntityState { State = "off", AttributesJson = attributes });
        return new LightEntity(haContextMock.Object, LightId);
    }

    /// <summary>The one command sent to Home Assistant, checked to be for the test light.</summary>
    private (string Service, object? Data) SingleCommand()
    {
        var call = Assert.Single(haContextMock.Invocations, i => i.Method.Name == nameof(IHaContext.CallService));
        Assert.Equal("light", call.Arguments[0]);
        Assert.Equal(LightId, Assert.Single(((ServiceTarget)call.Arguments[2]!).EntityIds!));
        return ((string)call.Arguments[1]!, call.Arguments[3]);
    }

    private LightTurnOnParameters AssertTurnedOn(bool result, long? brightness, long? kelvin = null)
    {
        var (service, data) = SingleCommand();
        Assert.Equal("turn_on", service);
        var parameters = Assert.IsType<LightTurnOnParameters>(data);
        Assert.Equal(brightness, parameters.Brightness);
        Assert.Equal(kelvin, (long?)parameters.ColorTempKelvin);
        Assert.True(result);
        return parameters;
    }

    private void AssertTurnedOff(bool result)
    {
        Assert.Equal("turn_off", SingleCommand().Service);
        Assert.False(result);
    }

    private void AssertNoCommand(bool result)
    {
        Assert.DoesNotContain(haContextMock.Invocations, i => i.Method.Name == nameof(IHaContext.CallService));
        Assert.False(result);
    }

    // ── SetLight: lights that cannot be controlled ──

    [Fact]
    public void SetLight_NullSupportedModes_NoCommand()
    {
        AssertNoCommand(sut.SetLight(new TestLightNull(haContextMock.Object, LightId) { State = "off" }, 100));
    }

    [Fact]
    public void SetLight_UnsupportedMode_NoCommand()
    {
        AssertNoCommand(sut.SetLight(new TestLightUnsupported(haContextMock.Object, LightId) { State = "off" }, 100));
    }

    // ── SetLight: colour temperature lights ──

    [Fact]
    public void SetLight_ColorTemp_NullBrightness_WarmWithoutBrightness()
    {
        AssertTurnedOn(sut.SetLight(ColorTempLight("off"), null), brightness: null, Warm);
    }

    [Fact]
    public void SetLight_ColorTemp_Brightness_WarmAtThatBrightness()
    {
        AssertTurnedOn(sut.SetLight(ColorTempLight("off"), 100), 100, Warm);
    }

    [Fact]
    public void SetLight_ColorTemp_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLight(ColorTempLight("on", 200), 0));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(100)]
    public void SetLight_AllwaysWhite_White(int? brightness)
    {
        var light = ColorTempLight("off");
        sut.AddAllwaysWhiteLight(light);

        AssertTurnedOn(sut.SetLight(light, brightness), brightness, White);
    }

    [Fact]
    public void SetLight_MaxWithoutSpecialColor_StaysWarm()
    {
        AssertTurnedOn(sut.SetLight(ColorTempLight("on", 255, Warm), 255), 255, Warm);
    }

    [Theory]
    [InlineData(255, 255, White)] // max requested again: white
    [InlineData(200, 255, Warm)]  // max reached for the first time: still warm
    [InlineData(255, 170, Warm)]  // dimmed from max
    public void SetLight_MaxWhite_WhiteOnlyWhenMaxIsRequestedAgain(int current, int requested, int expectedKelvin)
    {
        var light = ColorTempLight("on", current, Warm);
        sut.AddMaxWhiteLight(light);

        AssertTurnedOn(sut.SetLight(light, requested), requested, expectedKelvin);
    }

    [Fact]
    public void SetLight_MaxWhite_DimmedWhileWhite_WarmAtFullBrightness()
    {
        var light = ColorTempLight("on", 255, White);
        sut.AddMaxWhiteLight(light);

        AssertTurnedOn(sut.SetLight(light, 170), 255, Warm);
    }

    [Fact]
    public void SetLight_MaxWhite_ZeroWhileWhite_TurnsOff()
    {
        var light = ColorTempLight("on", 255, White);
        sut.AddMaxWhiteLight(light);

        AssertTurnedOff(sut.SetLight(light, 0));
    }

    [Fact]
    public void SetLight_CustomColor_MaxRequestedAgain_CustomColor()
    {
        var light = ColorTempLight("on", 255, Warm);
        sut.AddMaxCustomColorLight(light, [190, 0, 255]);

        var parameters = AssertTurnedOn(sut.SetLight(light, 255), 255);

        Assert.Equal([190, 0, 255], parameters.RgbColor!);
    }

    [Fact]
    public void SetLight_CustomColor_MaxFirstTime_StaysWarm()
    {
        var light = ColorTempLight("on", 200, Warm);
        sut.AddMaxCustomColorLight(light, [190, 0, 255]);

        Assert.Null(AssertTurnedOn(sut.SetLight(light, 255), 255, Warm).RgbColor);
    }

    [Fact]
    public void SetLight_CustomColor_DimmedWhileWhite_WarmAtFullBrightness()
    {
        var light = ColorTempLight("on", 200, White);
        sut.AddMaxCustomColorLight(light, [190, 0, 255]);

        Assert.Null(AssertTurnedOn(sut.SetLight(light, 100), 255, Warm).RgbColor);
    }

    [Fact]
    public void SetLight_CustomColor_Zero_TurnsOff()
    {
        var light = ColorTempLight("on", 255, White);
        sut.AddMaxCustomColorLight(light, [190, 0, 255]);

        AssertTurnedOff(sut.SetLight(light, 0));
    }

    // ── SetLight: lights with only brightness ──

    [Theory]
    [InlineData(null)]
    [InlineData(100)]
    public void SetLight_Brightness_TurnsOnWithThatBrightness(int? brightness)
    {
        AssertTurnedOn(sut.SetLight(BrightnessLight("off"), brightness), brightness);
    }

    [Fact]
    public void SetLight_Brightness_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLight(BrightnessLight("on"), 0));
    }

    // ── SetLight: lights with only on and off ──

    [Theory]
    [InlineData(null)]
    [InlineData(100)]
    public void SetLight_OnOff_TurnsOnWithoutBrightness(int? brightness)
    {
        AssertTurnedOn(sut.SetLight(OnOffLight("off"), brightness), brightness: null);
    }

    [Fact]
    public void SetLight_OnOff_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLight(OnOffLight("on"), 0));
    }

    // ── Buttons: single click ──

    [Fact]
    public void ButtonDefault_Single_LightOn_TurnsOff()
    {
        AssertTurnedOff(sut.ButtonDefault(ButtonEventType.Single, ColorTempLight("on", 100)));
    }

    [Fact]
    public void ButtonDefault_Single_LightOff_TurnsOnWithoutBrightness()
    {
        AssertTurnedOn(sut.ButtonDefault(ButtonEventType.Single, ColorTempLight("off")), brightness: null, Warm);
    }

    [Fact]
    public void ButtonDefaultLuxBased_Single_LightOn_TurnsOff()
    {
        AssertTurnedOff(sut.ButtonDefaultLuxBased(ButtonEventType.Single, ColorTempLight("on", 100), 1, 100));
    }

    [Fact]
    public void ButtonDefaultLuxBased_Single_LightOff_TurnsOnWithLuxBrightness()
    {
        luxMock.Setup(x => x.GetBrightness(1, 100)).Returns(50);

        AssertTurnedOn(sut.ButtonDefaultLuxBased(ButtonEventType.Single, ColorTempLight("off"), 1, 100), 50, Warm);
    }

    // ── Buttons: double click and long press, the same for both methods ──

    private bool Press(bool luxBased, ButtonEventType press, LightEntity light) => luxBased
        ? sut.ButtonDefaultLuxBased(press, light, 1, 100)
        : sut.ButtonDefault(press, light);

    [Theory]
    [InlineData("on", 100, 151)]  // 51 brighter
    [InlineData("on", 230, 255)]  // not above the maximum
    [InlineData("on", null, 130)] // brightness unknown: half
    [InlineData("off", null, 130)]
    [InlineData("off", 100, 130)] // off: the old brightness does not count
    public void DoubleClick_IncreasesBrightness(string state, int? current, int expected)
    {
        foreach (var luxBased in new[] { false, true })
        {
            haContextMock.Invocations.Clear();
            AssertTurnedOn(Press(luxBased, ButtonEventType.Double, ColorTempLight(state, current)), expected, Warm);
        }
    }

    [Theory]
    [InlineData("on", 200, 115)]  // 85 darker
    [InlineData("on", 10, 1)]     // stays on at the minimum
    [InlineData("on", null, 255)] // brightness unknown: full
    [InlineData("off", null, 255)]
    [InlineData("off", 100, 255)] // off: the old brightness does not count
    public void LongPress_DecreasesBrightness(string state, int? current, int expected)
    {
        foreach (var luxBased in new[] { false, true })
        {
            haContextMock.Invocations.Clear();
            AssertTurnedOn(Press(luxBased, ButtonEventType.LongPress, ColorTempLight(state, current)), expected, Warm);
        }
    }

    [Theory]
    [InlineData(ButtonEventType.Double, "off", 12)]
    [InlineData(ButtonEventType.LongPress, "off", 34)]
    [InlineData(ButtonEventType.Double, "on", 105)]
    [InlineData(ButtonEventType.LongPress, "on", 93)]
    public void DoubleAndLongPress_UseTheSettings(ButtonEventType press, string state, int expected)
    {
        brightness.Set(Settings.BrightnessButtonPresses.DoubleWhenOff, 12);
        brightness.Set(Settings.BrightnessButtonPresses.LongWhenOff, 34);
        brightness.Set(Settings.BrightnessButtonPresses.DoubleStepUp, 5);
        brightness.Set(Settings.BrightnessButtonPresses.LongStepDown, 7);

        AssertTurnedOn(sut.ButtonDefault(press, ColorTempLight(state, 100)), expected, Warm);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownPress_NoCommand(bool luxBased)
    {
        AssertNoCommand(Press(luxBased, ButtonEventType.Unknown, ColorTempLight("off")));
    }

    // ── SetLightKelvin ──

    [Fact]
    public void SetLightKelvin_SendsBrightnessAndKelvin()
    {
        AssertTurnedOn(sut.SetLightKelvin(ColorTempLight("off"), 100, 4000), 100, 4000);
    }

    [Fact]
    public void SetLightKelvin_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLightKelvin(ColorTempLight("on"), 0, 4000));
    }

    [Fact]
    public void SetLightKelvin_NotSupported_NoCommand()
    {
        AssertNoCommand(sut.SetLightKelvin(BrightnessLight("off"), 100, 4000));
        AssertNoCommand(sut.SetLightKelvin(new TestLightNull(haContextMock.Object, LightId) { State = "off" }, 100, 4000));
    }

    // ── SetLightColorName ──

    [Fact]
    public void SetLightColorName_SendsBrightnessAndColor()
    {
        Assert.Equal("red", AssertTurnedOn(sut.SetLightColorName(HsLight("off"), 100, "red"), 100).ColorName);
    }

    [Fact]
    public void SetLightColorName_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLightColorName(HsLight("on"), 0, "red"));
    }

    [Fact]
    public void SetLightColorName_NotSupported_NoCommand()
    {
        AssertNoCommand(sut.SetLightColorName(BrightnessLight("off"), 100, "red"));
    }

    // ── SetLightRgb ──

    [Fact]
    public void SetLightRgb_SendsBrightnessAndColor()
    {
        Assert.Equal([255, 10, 20], AssertTurnedOn(sut.SetLightRgb(HsLight("off"), 100, [255, 10, 20]), 100).RgbColor!);
    }

    [Fact]
    public void SetLightRgb_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLightRgb(HsLight("on"), 0, [255, 10, 20]));
    }

    [Fact]
    public void SetLightRgb_NotSupported_NoCommand()
    {
        AssertNoCommand(sut.SetLightRgb(BrightnessLight("off"), 100, [255, 10, 20]));
    }

    // ── SetLightXY ──

    [Fact]
    public void SetLightXY_SendsBrightnessAndColor()
    {
        var parameters = AssertTurnedOn(sut.SetLightXY(XyLight(), 100, [0.3, 0.4]), 100);

        Assert.Equal([0.3, 0.4], Assert.IsAssignableFrom<IEnumerable<double>>(parameters.XyColor));
    }

    [Fact]
    public void SetLightXY_Zero_TurnsOff()
    {
        AssertTurnedOff(sut.SetLightXY(XyLight(), 0, [0.3, 0.4]));
    }

    [Fact]
    public void SetLightXY_NotSupported_NoCommand()
    {
        AssertNoCommand(sut.SetLightXY(ColorTempLight("off"), 100, [0.3, 0.4]));
    }

    [Fact]
    public void LuxBasedBrightness_ReturnsInjectedInstance()
    {
        Assert.Same(luxMock.Object, sut.LuxBasedBrightness);
    }
}
