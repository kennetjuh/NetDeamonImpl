using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Apps;

public class DiscoAppTest : TestBase
{
    [Fact]
    public void DiscoApp_DiscoModeOn_NoLights_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<DiscoApp>();

        // Act - toggle disco mode on; no lights available, so StartDisco is a no-op
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void DiscoApp_DiscoModeOff_NoLights_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<DiscoApp>();

        // Act - toggle disco mode off; StopDisco with no lights is a no-op
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");

        // Assert
        VerifyAllMocks();
    }

    private void AddLights()
    {
        // Colour temperature light, on
        HaMock.Object.TriggerStateChange("light.temp", "on", new { supported_color_modes = new[] { "color_temp" }, color_mode = "color_temp", brightness = 100, color_temp_kelvin = 3000, min_color_temp_kelvin = 2000, max_color_temp_kelvin = 6500 });
        // RGB light, off
        HaMock.Object.TriggerStateChange("light.rgb", "off", new { supported_color_modes = new[] { "hs" }, color_mode = "hs", brightness = 50, rgb_color = new[] { 255, 0, 0 } });
        // XY light, on
        HaMock.Object.TriggerStateChange("light.xy", "on", new { supported_color_modes = new[] { "xy" }, color_mode = "xy", brightness = 200, xy_color = new[] { 0.3, 0.4 } });
        // Light without colour: not part of the disco
        HaMock.Object.TriggerStateChange("light.plain", "on", new { supported_color_modes = new[] { "onoff" } });
        // Not a light
        HaMock.Object.TriggerStateChange("switch.other", "on", new { supported_color_modes = new[] { "hs" } });
    }

    private void VerifyTurnOn(string entityId, Func<LightTurnOnParameters, bool> data, Times times)
    {
        HaMock.Verify(x => x.CallService("light", "turn_on",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == entityId),
            It.Is<LightTurnOnParameters>(p => data(p))), times);
    }

    [Fact]
    public void DiscoApp_OnThenOff_RestoresEveryColourLight()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        HaMock.Setup(x => x.CallService("light", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DiscoApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");

        // Assert - each light back to its own colour and brightness
        VerifyTurnOn("light.temp", p => Convert.ToInt64(p.Brightness) == 100 && Convert.ToInt64(p.ColorTempKelvin) == 3000, Times.Once());
        VerifyTurnOn("light.rgb", p => Convert.ToInt64(p.Brightness) == 50 && p.RgbColor!.SequenceEqual(new[] { 255, 0, 0 }), Times.Once());
        VerifyTurnOn("light.xy", p => Convert.ToInt64(p.Brightness) == 200 && ((IEnumerable<double>)p.XyColor!).SequenceEqual(new[] { 0.3, 0.4 }), Times.Once());

        // The light that was off goes off again, the others stay on
        HaMock.Verify(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "light.rgb"), It.IsAny<object>()), Times.Once);
        HaMock.Verify(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(t => t.EntityIds!.Single() != "light.rgb"), It.IsAny<object>()), Times.Never);

        // Lights without colour and other entities are left alone
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "light.plain" || t.EntityIds!.Single() == "switch.other"), It.IsAny<object>()), Times.Never);
    }

    [Fact]
    public void DiscoApp_SecondStop_DoesNothing()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        var app = Context.GetApp<DiscoApp>();

        // Act - strict mock: any service call fails the test
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        HaMock.Invocations.Clear();
        HaMock.Setup(x => x.CallService("light", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "unavailable");

        // Assert - restored once, a second stop does nothing
        VerifyTurnOn("light.temp", p => true, Times.Once());
    }

    [Fact]
    public void SetRandomColor_ColourTempLight_SetsKelvinWithinRange()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.temp", "on", new { supported_color_modes = new[] { "color_temp" }, min_color_temp_kelvin = 2000, max_color_temp_kelvin = 6500 });
        var light = new LightEntity(HaMock.Object, "light.temp");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var kelvin = 0;
        lightControl.Setup(x => x.SetLightKelvin(light, 255, It.IsAny<int>()))
            .Callback<LightEntity, double, int>((_, _, k) => kelvin = k)
            .Returns(true);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert
        lightControl.Verify(x => x.SetLightKelvin(light, 255, It.IsAny<int>()), Times.Once);
        Assert.InRange(kelvin, 2000, 6500);
    }

    [Fact]
    public void SetRandomColor_NoColourTempRange_DoesNothing()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.temp", "on", new { supported_color_modes = new[] { "color_temp" } });
        var light = new LightEntity(HaMock.Object, "light.temp");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert: strict mock, any call would throw
        lightControl.VerifyNoOtherCalls();
    }

    [Fact]
    public void SetRandomColor_HsLight_SetsRandomRgb()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.rgb", "on", new { supported_color_modes = new[] { "hs" } });
        var light = new LightEntity(HaMock.Object, "light.rgb");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        List<int>? rgb = null;
        lightControl.Setup(x => x.SetLightRgb(light, 255, It.IsAny<List<int>>()))
            .Callback<LightEntity, double, List<int>>((_, _, c) => rgb = c)
            .Returns(true);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert
        Assert.NotNull(rgb);
        Assert.Equal(3, rgb.Count);
        Assert.All(rgb, c => Assert.InRange(c, 0, 255));
    }

    [Fact]
    public void SetRandomColor_XyLight_SetsRandomXy()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.xy", "on", new { supported_color_modes = new[] { "xy" } });
        var light = new LightEntity(HaMock.Object, "light.xy");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        List<double>? xy = null;
        lightControl.Setup(x => x.SetLightXY(light, 255, It.IsAny<List<double>>()))
            .Callback<LightEntity, double, List<double>>((_, _, c) => xy = c)
            .Returns(true);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert
        Assert.NotNull(xy);
        Assert.Equal(2, xy.Count);
        Assert.All(xy, c => Assert.InRange(c, 0.0, 1.0));
    }

    [Fact]
    public void SetRandomColor_OnlyMinColourTemp_DoesNothing()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.temp", "on", new { supported_color_modes = new[] { "color_temp" }, min_color_temp_kelvin = 2000 });
        var light = new LightEntity(HaMock.Object, "light.temp");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert: strict mock, any call would throw
        lightControl.VerifyNoOtherCalls();
    }

    [Fact]
    public void SetRandomColor_NoAttributes_DoesNothing()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.bare", "on");
        var light = new LightEntity(HaMock.Object, "light.bare");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert: strict mock, any call would throw
        lightControl.VerifyNoOtherCalls();
    }

    [Fact]
    public void SetRandomColor_LightWithoutState_DoesNothing()
    {
        // Arrange
        ResetAllMocks();
        var light = new LightEntity(HaMock.Object, "light.unknown");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert: strict mock, any call would throw
        lightControl.VerifyNoOtherCalls();
    }

    [Fact]
    public void SetRandomColor_NoColourModes_UsesColourTempRange()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.temp", "on", new { min_color_temp_kelvin = 2700, max_color_temp_kelvin = 3000 });
        var light = new LightEntity(HaMock.Object, "light.temp");
        var lightControl = new Mock<ILightControl>(MockBehavior.Strict);
        var kelvin = 0;
        lightControl.Setup(x => x.SetLightKelvin(light, 255, It.IsAny<int>()))
            .Callback<LightEntity, double, int>((_, _, k) => kelvin = k)
            .Returns(true);
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.SetRandomColor(light, lightControl.Object);

        // Assert
        Assert.InRange(kelvin, 2700, 3000);
    }

    private void SetupColourChanges()
    {
        LightControlMock.Setup(x => x.SetLightRgb(It.IsAny<LightEntity>(), 255, It.IsAny<List<int>>())).Returns(true);
        LightControlMock.Setup(x => x.SetLightXY(It.IsAny<LightEntity>(), 255, It.IsAny<List<double>>())).Returns(true);
        LightControlMock.Setup(x => x.SetLightKelvin(It.IsAny<LightEntity>(), 255, It.IsAny<int>())).Returns(true);
    }

    private int ColourChanges(string entityId) => LightControlMock.Invocations.Count(i =>
        i.Method.Name.StartsWith("SetLight") && i.Arguments[0] is LightEntity light && light.EntityId == entityId);

    [Fact]
    public void DiscoApp_On_ChangesColourEvery2To5Seconds()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        SetupColourChanges();
        var app = Context.GetApp<DiscoApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");

        // Assert - nothing before 2.5 s, every colour light changed by 5 s
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(2499).Ticks);
        Assert.Empty(LightControlMock.Invocations);
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(2501).Ticks);
        Assert.Equal(1, ColourChanges("light.temp"));
        Assert.Equal(1, ColourChanges("light.rgb"));
        Assert.Equal(1, ColourChanges("light.xy"));

        // Keeps going: after 20 s more, each light changed at least 4 and at most 8 more times
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks);
        Assert.InRange(ColourChanges("light.rgb"), 5, 9);
        Assert.Equal(0, ColourChanges("light.plain"));
    }

    [Fact]
    public void DiscoApp_Off_StopsColourChanges()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        SetupColourChanges();
        HaMock.Setup(x => x.CallService("light", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DiscoApp>();
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(10).Ticks);

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");
        LightControlMock.Invocations.Clear();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        Assert.Empty(LightControlMock.Invocations);
    }

    [Fact]
    public void DiscoApp_Dispose_StopsColourChanges()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        SetupColourChanges();
        var app = Context.GetApp<DiscoApp>();
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");

        // Act - app unloaded while disco is on
        app.Dispose();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        Assert.Empty(LightControlMock.Invocations);
    }

    [Fact]
    public void DiscoApp_ColourChangeFails_LogsAndKeepsGoing()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.rgb", "on", new { supported_color_modes = new[] { "hs" }, color_mode = "hs" });
        LightControlMock.Setup(x => x.SetLightRgb(It.IsAny<LightEntity>(), 255, It.IsAny<List<int>>())).Throws(new InvalidOperationException("offline"));
        var app = Context.GetApp<DiscoApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks);

        // Assert - every interval tried again
        Assert.InRange(LightControlMock.Invocations.Count, 4, 8);
    }

    [Fact]
    public void DiscoApp_ZigbeeStickLight_NotPartOfTheDisco()
    {
        // Arrange - the light of the Zigbee stick itself
        ResetAllMocks();
        var stick = TestDevices.Create("stick");
        typeof(Device).GetProperty(nameof(Device.Name))!.SetValue(stick, "Home Assistant Connect ZBT-2");
        HaMock.Object.Registrations["light.stick"] = new EntityRegistration { Id = "light.stick", Device = stick };
        HaMock.Object.TriggerStateChange("light.stick", "on", new { supported_color_modes = new[] { "hs" }, color_mode = "hs" });
        SetupColourChanges();
        var app = Context.GetApp<DiscoApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        Assert.Empty(LightControlMock.Invocations);
    }

    [Fact]
    public void StartDisco_Twice_StillOneColourChangePerInterval()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        SetupColourChanges();
        var app = Context.GetApp<DiscoApp>();

        // Act
        app.StartDisco(LightControlMock.Object);
        app.StartDisco(LightControlMock.Object);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks);

        // Assert - an interval is 2.5 to 5 s; two timers per light would give at least 8 changes
        Assert.InRange(ColourChanges("light.rgb"), 4, 7);
    }

    [Fact]
    public void DiscoApp_OffAndOnAgain_ColourChangesStartAgainAtTheSamePace()
    {
        // Arrange
        ResetAllMocks();
        AddLights();
        SetupColourChanges();
        HaMock.Setup(x => x.CallService("light", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DiscoApp>();
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");

        // Assert - the timers of the first time are gone, otherwise there would be at least 8 changes
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks);
        Assert.InRange(ColourChanges("light.rgb"), 4, 7);
    }

    [Fact]
    public void DiscoApp_LightWithoutColourMode_TurnedOnWithoutColour()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Object.TriggerStateChange("light.new", "on", new { supported_color_modes = new[] { "hs" }, brightness = 80 });
        HaMock.Setup(x => x.CallService("light", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DiscoApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "on");
        HaMock.TriggerStateChange(Entities.InputBoolean.Discomode, "off");

        // Assert
        VerifyTurnOn("light.new", p => p.RgbColor == null && p.XyColor == null && p.ColorTempKelvin == null, Times.Once());
    }
}
