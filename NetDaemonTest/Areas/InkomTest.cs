using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Areas;

public class InkomTest : TestBase
{
    private readonly Subject<ButtonEvent> buttonSubject = new();
    private readonly Subject<HouseStateEvent> houseStateSubject = new();

    private void SetupMocks()
    {
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStateSubject);
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Inkom.EntityId)));
    }

    [Fact]
    public void Inkom_ButtonPressed_Single_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        DelayProviderMock.Setup(x => x.ManualOffTimeout).Returns(TimeSpan.FromMinutes(5));
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == Entities.Light.Inkom.EntityId), 20, 255)).Returns(true);

        var app = Context.GetApp<Inkom>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Inkom.Inkom1, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Inkom_MotionDetected_HomeNightIdle_LightOn()
    {
        // Arrange
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.BrightnessFixed.MotionInkom)).Returns(0.2);
        SetupMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Home" });
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Night" });
        LightControlMock.Setup(x => x.SetLightRgb(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Inkom.EntityId), 0.2 * 255, It.IsAny<System.Collections.Generic.List<int>>())).Returns(true);

        var app = Context.GetApp<Inkom>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "on");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Inkom_MotionDetected_Day_NoAction()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Home" });
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Day" });

        var app = Context.GetApp<Inkom>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "on");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Inkom_MotionCleared_MotionMode_StartsAfterTask()
    {
        // Arrange
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.BrightnessFixed.MotionInkom)).Returns(0.2);
        SetupMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Home" });
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Night" });
        LightControlMock.Setup(x => x.SetLightRgb(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Inkom.EntityId), 0.2 * 255, It.IsAny<System.Collections.Generic.List<int>>())).Returns(true);
        DelayProviderMock.Setup(x => x.MotionClear).Returns(TimeSpan.FromMinutes(5));

        var app = Context.GetApp<Inkom>();
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "on");

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "off");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Inkom_MotionLightsTurnedOff_LightOffAtOnce()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.BrightnessFixed.MotionInkom)).Returns(20);
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Inkom.EntityId), It.IsAny<double?>())).Returns(true);
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Home");
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight, "Night");
        Context.GetApp<Inkom>();
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionInkom, "on");

        // Act
        SetToggle(Settings.Motion.LightsIndoors, false);

        // Assert
        LightControlMock.Verify(x => x.SetLight(It.IsAny<LightEntity>(), 0), Times.Once);
    }
}
