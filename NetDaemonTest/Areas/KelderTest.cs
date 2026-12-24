using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps.Areas;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Areas;

public class KelderTest : TestBase
{
    [Fact]
    public void Kelder_Open_TurnsPlugOnAfterHalfASecond()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), null));
        var app = Context.GetApp<Kelder>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.OpencloseKelderOpening, "on");

        // Assert
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(500).Ticks - 1);
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_on", null, Times.Never());
        Scheduler.AdvanceBy(1);
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_on");
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_off", null, Times.Never());
    }

    [Fact]
    public void Kelder_ClosedWithinHalfASecond_PlugStaysOff()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), null));
        var app = Context.GetApp<Kelder>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.OpencloseKelderOpening, "on");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(200).Ticks);
        HaMock.TriggerStateChange(Entities.BinarySensor.OpencloseKelderOpening, "off");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(10).Ticks);

        // Assert
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_on", null, Times.Never());
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_off");
    }

    [Fact]
    public void Kelder_OpenCloseSensorClose_TurnsPlugOff()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Switch.PlugKelder.EntityId), null));

        var app = Context.GetApp<Kelder>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.OpencloseKelderOpening, "off");

        // Assert
        VerifyAllMocks();
    }
}
