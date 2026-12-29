using NetDaemonInterface.Buttons;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Reactive.Subjects;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Areas;

/// <summary>
/// Motion behaviour of AreaBase, tested through the Keuken area
/// (motion turns keuken and eiland on at 20 at night).
/// </summary>
public class AreaBaseMotionTest : TestBase
{
    private readonly Subject<ButtonEvent> buttonSubject = new();
    private readonly Subject<HouseStateEvent> houseStateSubject = new();

    private Keuken CreateKeuken(TimeSpan motionClear)
    {
        ResetAllMocks();
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStateSubject);
        DelayProviderMock.Setup(x => x.MotionClear).Returns(motionClear);
        SettingsProviderMock.Setup(x => x.Get(Settings.BrightnessFixed.MotionKeukenAndEiland)).Returns(20);
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new() { State = HouseStateEnum.Home.ToString() });
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new() { State = DayNightEnum.Night.ToString() });
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(true);
        return Context.GetApp<Keuken>();
    }

    private void Motion(string state) => HaMock.TriggerStateChange(Entities.BinarySensor.MotionKeuken, state);

    private void VerifyKeuken(double brightness, Times times)
    {
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.LightKeuken.EntityId), brightness), times);
    }

    [Fact]
    public void MotionCleared_AfterDelay_LightsOffAndMotionWorksAgain()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromMinutes(1));

        // Act - motion on, then off
        Motion("on");
        VerifyKeuken(20, Times.Once());
        Motion("off");

        // Assert - the light stays on until the delay has passed
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks - 1);
        VerifyKeuken(0, Times.Never());
        Scheduler.AdvanceBy(1);
        VerifyKeuken(0, Times.Once());

        // Assert - Keuken only turns the keuken light off (the eiland stays on),
        // and the area is idle again: new motion turns the lights on
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.LightKeukenEiland.EntityId), 0), Times.Never);
        Motion("on");
        VerifyKeuken(20, Times.Exactly(2));
    }

    [Fact]
    public void Motion_WhileMotionModeActive_NoSecondSwitchOn()
    {
        // Arrange - long delay, so the lights stay on
        var app = CreateKeuken(TimeSpan.FromHours(1));

        // Act
        Motion("on");
        Motion("off");
        Motion("on");

        // Assert - lights were switched on once, they are still in motion mode
        VerifyKeuken(20, Times.Once());
        VerifyKeuken(0, Times.Never());
    }

    [Fact]
    public void HouseStateChange_ResetsMotionMode()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromHours(1));
        Motion("on");
        Motion("off");

        // Act - a new house state (for example a button at the door) resets the area to idle
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Home, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue)));
        Motion("on");

        // Assert - motion works again right away
        VerifyKeuken(20, Times.Exactly(2));
    }

    [Fact]
    public void Motion_DuringDay_NoLights()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromHours(1));
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new() { State = DayNightEnum.Day.ToString() });

        // Act
        Motion("on");

        // Assert
        VerifyKeuken(20, Times.Never());
    }

    [Fact]
    public void Motion_HouseSleeping_NoLights()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromHours(1));
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new() { State = HouseStateEnum.Sleeping.ToString() });

        // Act
        Motion("on");

        // Assert
        VerifyKeuken(20, Times.Never());
    }

    private void PressButton()
    {
        DelayProviderMock.Setup(x => x.ManualOffTimeout).Returns(TimeSpan.FromSeconds(5));
        LuxBasedBrightnessMock.Setup(x => x.GetBrightness(50, 255)).Returns(100);
        LightControlMock.Setup(x => x.LuxBasedBrightness).Returns(LuxBasedBrightnessMock.Object);
        LightControlMock.Setup(x => x.ButtonDefault(ButtonEventType.Double, It.IsAny<LightEntity>())).Returns(true);
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Keuken.Keuken1, ButtonEventType.Double, DateTime.MinValue));
    }

    [Fact]
    public void ButtonPressed_LightOn_MotionDoesNotTakeOver()
    {
        // Arrange - light switched on with the button
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        PressButton();
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "on" });
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

        // Act - someone walks through the kitchen
        Motion("on");
        Motion("off");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert - motion does not change the brightness and does not turn the light off
        VerifyKeuken(20, Times.Never());
        VerifyKeuken(0, Times.Never());
    }

    [Theory]
    [InlineData(ButtonEventType.Single, 1)]
    [InlineData(ButtonEventType.Double, 0)]
    public void BankButton_AfterManualMode_OnlySinglePressMakesMotionWorkAgain(ButtonEventType press, int calls)
    {
        // Arrange - light switched on with the button, the area stays in manual mode
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        PressButton();
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "on" });
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, press, DateTime.MinValue));
        Motion("on");

        // Assert
        VerifyKeuken(20, Times.Exactly(calls));
    }

    [Fact]
    public void ButtonPressed_DuringMotionMode_LightStaysOn()
    {
        // Arrange - motion turned the light on and the off delay runs
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        Motion("on");
        Motion("off");

        // Act
        PressButton();
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "on" });
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert - the button wins
        VerifyKeuken(0, Times.Never());
    }

    [Fact]
    public void ButtonPressed_LightsOff_MotionWorksAgainAfterTimeout()
    {
        // Arrange - lights switched off with the button
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "off" });
        HaMock.TriggerStateChange(Entities.Light.LightKeukenEiland.EntityId, new() { State = "off" });
        PressButton();

        // Act / Assert - within the timeout motion does nothing
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks - 1);
        Motion("on");
        VerifyKeuken(20, Times.Never());

        // After the timeout it does
        Scheduler.AdvanceBy(1);
        Motion("off");
        Motion("on");
        VerifyKeuken(20, Times.Once());
    }

    [Fact]
    public void HouseStateChange_WhileOffDelayRuns_LightStaysOn()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        Motion("on");
        Motion("off");

        // Act - the house state decides about the lights now
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Home, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue)));
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        VerifyKeuken(0, Times.Never());
    }

    [Fact]
    public void MotionAgain_WhileOffDelayRuns_LightStaysOnDuringMotion()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        Motion("on");
        Motion("off");

        // Act
        Motion("on");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert - only after the motion has cleared again
        VerifyKeuken(0, Times.Never());
        Motion("off");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        VerifyKeuken(0, Times.Once());
    }

    [Fact]
    public void ButtonPressed_OneLightStillOn_MotionDoesNotTakeOver()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "on" });
        HaMock.TriggerStateChange(Entities.Light.LightKeukenEiland.EntityId, new() { State = "off" });
        PressButton();
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

        // Act
        Motion("on");

        // Assert
        VerifyKeuken(20, Times.Never());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Motion_BrightnessZeroOrOne_NormalLight(double brightness)
    {
        // Arrange - only between 0 and 1 the light is dimmed further with a colour
        var app = CreateKeuken(TimeSpan.FromMinutes(1));
        SettingsProviderMock.Setup(x => x.Get(Settings.BrightnessFixed.MotionKeukenAndEiland)).Returns(brightness);

        // Act
        Motion("on");

        // Assert
        VerifyKeuken(brightness, Times.Once());
        LightControlMock.Verify(x => x.SetLightRgb(It.IsAny<LightEntity>(), It.IsAny<double>(), It.IsAny<System.Collections.Generic.List<int>>()), Times.Never);
    }

    [Fact]
    public void Motion_EverySensorOfTheHouse_TurnsLightsOn()
    {
        foreach (var sensor in new[] { Entities.BinarySensor.MotionInkom, Entities.BinarySensor.MotionKeuken, Entities.BinarySensor.MotionEetkamer })
        {
            // Arrange
            using var app = CreateKeuken(TimeSpan.FromMinutes(1));

            // Act
            HaMock.TriggerStateChange(sensor, "off");
            HaMock.TriggerStateChange(sensor, "on");

            // Assert
            VerifyKeuken(20, Times.AtLeastOnce());
        }
    }

    [Fact]
    public void Dispose_ButtonsNoLongerHandled()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromMinutes(1));

        // Act
        app.Dispose();
        PressButton();

        // Assert
        LightControlMock.Verify(x => x.ButtonDefault(It.IsAny<ButtonEventType>(), It.IsAny<LightEntity>()), Times.Never);
    }

    [Fact]
    public void MotionLightsOff_NoLightsOnMotion_OnAgainWorks()
    {
        CreateKeuken(TimeSpan.FromMinutes(1));
        SetToggle(Settings.Motion.LightsIndoors, false);

        Motion("on");
        Motion("off");
        VerifyKeuken(20, Times.Never());

        SetToggle(Settings.Motion.LightsIndoors, true);
        Motion("on");
        VerifyKeuken(20, Times.Once());
    }

    [Fact]
    public void MotionLightsTurnedOff_LightOnByMotion_OffAtOnce_Once()
    {
        CreateKeuken(TimeSpan.FromMinutes(1));
        Motion("on");
        Motion("off");

        SetToggle(Settings.Motion.LightsIndoors, false);
        VerifyKeuken(0, Times.Once());

        // The off delay that was running does not turn it off again
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        VerifyKeuken(0, Times.Once());
    }

    [Fact]
    public void MotionLightsTurnedOff_LightOnByButton_StaysOn()
    {
        CreateKeuken(TimeSpan.FromMinutes(1));
        PressButton();
        HaMock.TriggerStateChange(Entities.Light.LightKeuken.EntityId, new() { State = "on" });

        SetToggle(Settings.Motion.LightsIndoors, false);

        VerifyKeuken(0, Times.Never());
    }
}
