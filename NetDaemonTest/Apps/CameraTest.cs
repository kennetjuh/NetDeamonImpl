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

public class CameraTest : TestBase
{
    internal override void ResetAllMocks()
    {
        base.ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Connect(It.IsAny<string>()));
        ThinginoClientMock.Setup(x => x.StopAndReset(It.IsAny<string>()));
    }
    [Fact]
    public void Camera_Constructor_NoEvents()
    {
        // Arrange
        ResetAllMocks();

        // Act
        var app = Context.GetApp<Camera>();

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Camera_DeurbelOn_NotifiesAndActivatesSequence()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off",
            It.Is<ServiceTarget>(s => s.EntityIds!.Single() == Entities.Light.Deurbel.EntityId),
            It.IsAny<object>()));

        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(500).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Camera_DeurbelOn_TurnsOffAfterDelay()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        var app = Context.GetApp<Camera>();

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
    public void Camera_DeurbelOn_NotifiesAfterImageIsSaved()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var imageSaved = new TaskCompletionSource();
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(imageSaved.Task);
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - the notification waits for the image
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(It.IsAny<string>()), Times.Never);
        imageSaved.SetResult();
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Once);
    }

    [Fact]
    public void Camera_DeurbelOn_ImageFails_NotifiesWithoutImage()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel(string.Empty));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).ThrowsAsync(new Exception("Frigate offline"));
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert - no old image from a previous ring
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(string.Empty), Times.Once);
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Never);
    }

    [Fact]
    public void Camera_DeurbelOnTwiceWithinOneSecond_NotifiesOnlyOnce()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off",
            It.Is<ServiceTarget>(s => s.EntityIds!.Single() == Entities.Light.Deurbel.EntityId),
            It.IsAny<object>()));

        var app = Context.GetApp<Camera>();        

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
    public void Camera_DeurbelOnAgainAfterOneSecond_NotifiesTwice()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");
        Scheduler.AdvanceBy(TimeSpan.FromMilliseconds(1100).Ticks);
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Exactly(2));
    }

    [Fact]
    public void Camera_DeurbelOff_NoNotification()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");

        // Assert - no frigate/thingino/notify calls expected
        VerifyAllMocks();
    }

    [Fact]
    public void Camera_FrigateReview_HouseHome_MarksReviewed()
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate, HouseStateEnum.Home.ToString());

        var reviewId = "review-123";
        var detectionId = "detection-456";

        FrigateClientMock.Setup(x => x.MarkReviewedAsync(reviewId)).Returns(Task.CompletedTask);
        FrigateClientMock.Setup(x => x.MarkReviewedWithLoginAsync(reviewId)).Returns(Task.CompletedTask);
        FrigateClientMock.Setup(x => x.MarkReviewedAsync(detectionId)).Returns(Task.CompletedTask);
        FrigateClientMock.Setup(x => x.MarkReviewedWithLoginAsync(detectionId)).Returns(Task.CompletedTask);

        var triggerSubject = new System.Reactive.Subjects.Subject<FrigateTriggerMessage?>();
        TriggerManagerMock
            .Setup(x => x.RegisterTrigger(It.IsAny<object>()))
            .Returns(triggerSubject.Select(m =>
            {
                var json = System.Text.Json.JsonSerializer.Serialize(m);
                return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
            }));

        var app = Context.GetApp<Camera>();

        // Act
        triggerSubject.OnNext(new FrigateTriggerMessage(
            null, null, null, null, null, null, null, null,
            new FrigateReviewPayload(null, null,
                new FrigateReviewEntry(reviewId, null, null, null, null, null,
                    new FrigateReviewData(
                        new List<string> { detectionId },
                        null, null, null, null, null, null, null)))));

        // Assert
        FrigateClientMock.Verify(x => x.MarkReviewedAsync(reviewId), Times.Once);
        FrigateClientMock.Verify(x => x.MarkReviewedWithLoginAsync(reviewId), Times.Once);
        FrigateClientMock.Verify(x => x.MarkReviewedAsync(detectionId), Times.Once);
        FrigateClientMock.Verify(x => x.MarkReviewedWithLoginAsync(detectionId), Times.Once);
    }

    [Theory]
    [InlineData(HouseStateEnum.Away, true)]
    [InlineData(HouseStateEnum.Home, false)]
    public void Camera_FrigateReview_NotHomeOrAutoReviewOff_DoesNotMarkReviewed(HouseStateEnum houseState, bool autoReview)
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate, houseState.ToString());
        SetToggle(Settings.Camera.MarkReviewedWhenHome, autoReview);

        var triggerSubject = new System.Reactive.Subjects.Subject<FrigateTriggerMessage?>();
        TriggerManagerMock
            .Setup(x => x.RegisterTrigger(It.IsAny<object>()))
            .Returns(triggerSubject.Select(m =>
            {
                var json = System.Text.Json.JsonSerializer.Serialize(m);
                return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
            }));

        var app = Context.GetApp<Camera>();

        // Act
        triggerSubject.OnNext(new FrigateTriggerMessage(
            null, null, null, null, null, null, null, null,
            new FrigateReviewPayload(null, null,
                new FrigateReviewEntry("review-123", null, null, null, null, null,
                    new FrigateReviewData(
                        new List<string> { "detection-456" },
                        null, null, null, null, null, null, null)))));

        // Assert - no MarkReviewed calls should have been made
        FrigateClientMock.Verify(x => x.MarkReviewedAsync(It.IsAny<string>()), Times.Never);
        FrigateClientMock.Verify(x => x.MarkReviewedWithLoginAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Camera_Start_ConnectsToConfiguredCameraAndListensToFrigateReviews()
    {
        // Arrange
        ResetAllMocks();
        Context.GetRequiredService<IOptions<ThinginoSettings>>().Value.Voordeur = "camera";
        TriggerManagerMock.Invocations.Clear();

        // Act
        var app = Context.GetApp<Camera>();

        // Assert
        ThinginoClientMock.Verify(x => x.Connect("camera"), Times.Once);
        ThinginoClientMock.Verify(x => x.StopAndReset("camera"), Times.Once);
        var trigger = System.Text.Json.JsonSerializer.SerializeToElement(Assert.Single(TriggerManagerMock.Invocations).Arguments[0]);
        Assert.Equal("mqtt", trigger.GetProperty("platform").GetString());
        Assert.Equal("frigate/reviews", trigger.GetProperty("topic").GetString());
    }

    [Fact]
    public void Camera_DeurbelOnAgainAfterExactlyOneSecond_NotifiesTwice()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        NotifyMock.Setup(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "off");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel("/local/deurbel.png"), Times.Exactly(2));
    }

    [Fact]
    public void Camera_DeurbelOn_NotificationOff_BellStillRings()
    {
        // Arrange
        ResetAllMocks();
        SetToggle(Settings.PhoneNotifications.Doorbell, false);
        ThinginoClientMock.Setup(x => x.Deurbel(It.IsAny<string>()));
        FrigateClientMock.Setup(x => x.SaveLatestImageAsync("deurbel.png")).Returns(Task.CompletedTask);
        var app = Context.GetApp<Camera>();

        // Act
        HaMock.TriggerStateChange(Entities.Light.Deurbel, "on");

        // Assert
        ThinginoClientMock.Verify(x => x.Deurbel(It.IsAny<string>()), Times.Once);
        NotifyMock.Verify(x => x.NotifyGsmKenDeurbel(It.IsAny<string>()), Times.Never);
    }
}
