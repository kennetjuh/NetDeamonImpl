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

    private void SetupMocks()
    {
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId)));
    }

    [Fact]
    public void Eetkamer_ButtonPressed_Single_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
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
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Double, It.Is<LightEntity>(l => l.EntityId == Entities.Light.Eetkamer.EntityId), 20, 200)).Returns(true);

        var app = Context.GetApp<Eetkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Eetkamer.Eetkamer, ButtonEventType.Double, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Eetkamer_MotionAtNight_LightDoesNotReact()
    {
        // Arrange - the situation in which other rooms turn on their motion light
        ResetAllMocks();
        SetupMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Home");
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight, "Night");
        Context.GetApp<Eetkamer>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "on");
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionEetkamer, "off");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        LightControlMock.Verify(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>()), Times.Never);
        LightControlMock.Verify(x => x.SetLightRgb(It.IsAny<LightEntity>(), It.IsAny<double>(), It.IsAny<System.Collections.Generic.List<int>>()), Times.Never);
    }
}
