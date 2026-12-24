using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using Moq;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Areas;

public class EetkamerTest : TestBase
{
    private readonly Subject<ButtonEvent> buttonSubject = new();
    private readonly Subject<HouseStateEvent> houseStateSubject = new();

    private void SetupMocks()
    {
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStateSubject);
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId)));
    }

    [Fact]
    public void Eetkamer_ButtonPressed_Single_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        DelayProviderMock.Setup(x => x.ManualOffTimeout).Returns(TimeSpan.FromMinutes(5));
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId), 20, 200)).Returns(true);

        var app = Context.GetApp<Eetkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Eetkamer.Eetkamer, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Eetkamer_ButtonPressed_Double_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        DelayProviderMock.Setup(x => x.ManualOffTimeout).Returns(TimeSpan.FromMinutes(5));
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Double, It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId), 20, 200)).Returns(true);

        var app = Context.GetApp<Eetkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Eetkamer.Eetkamer, ButtonEventType.Double, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Eetkamer_MotionDetected_NoAction()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        var app = Context.GetApp<Eetkamer>();

        // Act - no motion light during Christmas
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "on");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Eetkamer_MotionCleared_NoAction()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        var app = Context.GetApp<Eetkamer>();

        // Act - motion did not turn the light on
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "off");

        // Assert
        VerifyAllMocks();
    }

    private void CreateAwakeAtNight(bool christmas)
    {
        ResetAllMocks();
        SetupMocks();
        SetToggle(Settings.Christmas.Mode, christmas);
        SettingsProviderMock.Setup(x => x.Get(Settings.Motion.BrightnessEetkamer)).Returns(20);
        DelayProviderMock.Setup(x => x.MotionClear).Returns(TimeSpan.FromMinutes(5));
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(true);
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Awake");
        HaMock.TriggerStateChange(Entities.InputSelect.DayNight, "Night");
        Context.GetApp<Eetkamer>();
    }

    private void VerifyLight(double brightness, Times times) =>
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId), brightness), times);

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Eetkamer_MotionAtNight_LightOnlyWithoutChristmas(bool christmas, int calls)
    {
        CreateAwakeAtNight(christmas);

        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "on");
        VerifyLight(20, Times.Exactly(calls));

        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "off");
        VerifyLight(0, Times.Never());
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);
        VerifyLight(0, Times.Exactly(calls));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Eetkamer_ChristmasChanged_MotionLightOffWhenItStarts(bool christmas, int calls)
    {
        CreateAwakeAtNight(christmas: false);
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "on");

        SetToggle(Settings.Christmas.Mode, christmas);

        VerifyLight(0, Times.Exactly(calls));
    }

    [Fact]
    public void Eetkamer_MotionLightsTurnedOff_LightOffAtOnce()
    {
        CreateAwakeAtNight(christmas: false);
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "on");

        SetToggle(Settings.Motion.Lights, false);

        VerifyLight(0, Times.Once());
    }
}
