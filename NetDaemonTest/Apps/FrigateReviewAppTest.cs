using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Apps;

public class FrigateReviewAppTest : TestBase
{
    [Fact]
    public void FrigateReviewApp_FrigateReview_HouseHome_MarksReviewed()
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

        var app = Context.GetApp<FrigateReviewApp>();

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
    public void FrigateReviewApp_FrigateReview_NotHomeOrAutoReviewOff_DoesNotMarkReviewed(HouseStateEnum houseState, bool autoReview)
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

        var app = Context.GetApp<FrigateReviewApp>();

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
    public void FrigateReviewApp_Start_ListensToFrigateReviews()
    {
        // Arrange
        ResetAllMocks();
        TriggerManagerMock.Invocations.Clear();

        // Act
        var app = Context.GetApp<FrigateReviewApp>();

        // Assert
        var trigger = System.Text.Json.JsonSerializer.SerializeToElement(Assert.Single(TriggerManagerMock.Invocations).Arguments[0]);
        Assert.Equal("mqtt", trigger.GetProperty("platform").GetString());
        Assert.Equal("frigate/reviews", trigger.GetProperty("topic").GetString());
    }
}
