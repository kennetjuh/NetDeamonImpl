using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest.Areas;

public class VerandaTest : TestBase
{
    [Fact]
    public void Veranda_MotionDetected_Night_LightOn()
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Night" });
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.LightVeranda.EntityId), 1)).Returns(true);

        var app = Context.GetApp<Veranda>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "on");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Veranda_MotionDetected_Day_NoAction()
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Day" });

        var app = Context.GetApp<Veranda>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "on");

        // Assert
        VerifyAllMocks();
    }

    private void CreateVerandaAtNight()
    {
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState() { State = "Night" });
        DelayProviderMock.Setup(x => x.MotionClear).Returns(TimeSpan.FromMinutes(5));
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(true);
        Context.GetApp<Veranda>();
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "on");
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "off");
    }

    private void VerifyLightOff(Times times) =>
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.LightVeranda.EntityId), 0), times);

    [Fact]
    public void Veranda_MotionCleared_LightOffAfterDelay()
    {
        // Arrange / Act
        CreateVerandaAtNight();

        // Assert
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks - 1);
        VerifyLightOff(Times.Never());
        Scheduler.AdvanceBy(1);
        VerifyLightOff(Times.Once());
    }

    [Fact]
    public void Veranda_NewMotionWithinDelay_LightStaysOn()
    {
        // Arrange
        CreateVerandaAtNight();

        // Act
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(4).Ticks);
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "on");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        VerifyLightOff(Times.Never());
    }

    [Fact]
    public void Veranda_MotionLightOff_MotionDoesNothing()
    {
        // Arrange
        CreateVerandaAtNight();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);
        SetToggle(Settings.Motion.LightVeranda, false);
        LightControlMock.Invocations.Clear();

        // Act - the light may be on by the wall switch
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "on");
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionVeranda, "off");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        LightControlMock.Verify(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>()), Times.Never);
    }

    [Fact]
    public void Veranda_MotionLightTurnedOff_LightOnByMotion_OffAtOnce_Once()
    {
        // Arrange
        CreateVerandaAtNight();

        // Act
        SetToggle(Settings.Motion.LightVeranda, false);
        VerifyLightOff(Times.Once());
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        VerifyLightOff(Times.Once());
    }

    [Fact]
    public void Veranda_MotionLightTurnedOn_LightUntouched()
    {
        // Arrange
        CreateVerandaAtNight();

        // Act
        SetToggle(Settings.Motion.LightVeranda, true);

        // Assert
        VerifyLightOff(Times.Never());
    }
}
