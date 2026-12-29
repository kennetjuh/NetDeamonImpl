using NetDaemonInterface.Models;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Apps;

public class DoorbellAppTest : TestBase
{
    internal override void ResetAllMocks()
    {
        base.ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Connect(It.IsAny<string>()));
        ThinginoClientMock.Setup(x => x.StopAndReset(It.IsAny<string>()));
    }
    [Fact]
    public void DoorbellApp_Constructor_NoEvents()
    {
        // Arrange
        ResetAllMocks();

        // Act
        var app = Context.GetApp<DoorbellApp>();

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void DoorbellApp_DeurbelOn_NotifiesAndActivatesSequence()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off",
            It.Is<ServiceTarget>(s => s.EntityIds!.Single() == Entities.Light.Deurbel.EntityId),
            It.IsAny<object>()));

        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(500).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void DoorbellApp_DeurbelOn_TurnsOffAfterDelay()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - not yet turned off, only after 500 ms
        HaMock.Verify(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(500).Ticks);
        HaMock.Verify(x => x.CallService("light", "turn_off",
            It.Is<ServiceTarget>(s => s.EntityIds!.Single() == Entities.Light.Deurbel.EntityId),
            It.IsAny<object>()), Times.Once);
    }

    [Fact]
    public void DoorbellApp_DeurbelOn_NotifiesAfterImageIsSaved()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var imageSaved = new TaskCompletionSource();
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(imageSaved.Task);
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - the notification waits for the image
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(It.IsAny<string>()), Times.Never);
        imageSaved.SetResult();
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Once);
    }

    [Fact]
    public void DoorbellApp_DeurbelOn_ImageFails_NotifiesWithoutImage()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel(string.Empty));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).ThrowsAsync(new Exception("Frigate offline"));
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - no old image from a previous ring
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(string.Empty), Times.Once);
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Never);
    }

    [Fact]
    public void DoorbellApp_DeurbelOnTwiceWithinOneSecond_NotifiesOnlyOnce()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off",
            It.Is<ServiceTarget>(s => s.EntityIds!.Single() == Entities.Light.Deurbel.EntityId),
            It.IsAny<object>()));

        var app = Context.GetApp<DoorbellApp>();        

        // Act - first trigger
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(500).Ticks);
        // Act - second trigger within 1 second should be debounced (TurnOff still fires, but notify/thingino/frigate don't)
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - notify/thingino/frigate called only once
        ThinginoClientMock.Verify(x => x.Deurbel(It.IsAny<string>()), Times.Once);
        FrigateClientMock.Verify(x => x.SaveLatestImageAsync("deurbel.png"), Times.Once);
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Once);
    }

    [Fact]
    public void DoorbellApp_DeurbelOnAgainAfterOneSecond_NotifiesTwice()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(1100).Ticks);
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Exactly(2));
    }

    [Fact]
    public void DoorbellApp_DeurbelOff_NoNotification()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");

        // Assert - no frigate/thingino/notify calls expected
        VerifyAllMocks();
    }

    [Fact]
    public void DoorbellApp_Start_ConnectsToConfiguredCamera()
    {
        // Arrange
        ResetAllMocks();
        Context.GetRequiredService<IOptions<ThinginoSettings>>().Value.Voordeur = "camera";

        // Act
        var app = Context.GetApp<DoorbellApp>();

        // Assert
        ThinginoClientMock.Verify(x => x.Connect("camera"), Times.Once);
        ThinginoClientMock.Verify(x => x.StopAndReset("camera"), Times.Once);
    }

    [Fact]
    public void DoorbellApp_DeurbelOnAgainAfterExactlyOneSecond_NotifiesTwice()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Exactly(2));
    }

    [Fact]
    public void DoorbellApp_DeurbelOn_NotificationOff_BellStillRings()
    {
        // Arrange
        ResetAllMocks();
        SetToggle(Settings.PhoneNotifications.Doorbell, false);
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        var app = Context.GetApp<DoorbellApp>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        ThinginoClientMock.Verify(x => x.Deurbel(It.IsAny<string>()), Times.Once);
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(It.IsAny<string>()), Times.Never);
    }
}
