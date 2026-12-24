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
        SettingsProviderMock.Setup(x => x.Get(Settings.Motion.BrightnessKeuken)).Returns(20);
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new() { State = HouseStateEnum.Awake.ToString() });
        HaMock.TriggerStateChange(Entities.InputSelect.DayNight.EntityId, new() { State = DayNightEnum.Night.ToString() });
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
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue)));
        Motion("on");

        // Assert - motion works again right away
        VerifyKeuken(20, Times.Exactly(2));
    }

    [Fact]
    public void Motion_DuringDay_NoLights()
    {
        // Arrange
        var app = CreateKeuken(TimeSpan.FromHours(1));
        HaMock.TriggerStateChange(Entities.InputSelect.DayNight.EntityId, new() { State = DayNightEnum.Day.ToString() });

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
}
