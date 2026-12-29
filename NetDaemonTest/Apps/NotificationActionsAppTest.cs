using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

public class NotificationActionsAppTest : TestBase
{
    private Mock<ILogger<NotificationActionsApp>> LoggerMock => Context.GetRequiredService<Mock<ILogger<NotificationActionsApp>>>();

    private void SendNotificationAction(object data, string eventType = "mobile_app_notification_action")
    {
        HaMock.TriggerEvent(new Event { EventType = eventType, DataElement = JsonSerializer.SerializeToElement(data) });
    }

    [Theory]
    [InlineData("RefreshHouseState", NotifyActionEnum.RefreshHouseState)]
    [InlineData("AnswerCall", NotifyActionEnum.AnswerCall)]
    public void NotificationAction_KnownAction_HandledByNotify(string action, NotifyActionEnum expected)
    {
        // Arrange
        ResetAllMocks();
        NotifyMock.Setup(x => x.HandleNotificationEvent(expected));
        var app = Context.GetApp<NotificationActionsApp>();

        // Act - the button the user pressed in the notification on the phone
        SendNotificationAction(new { title = "De deurbel gaat!", message = "", action, device_id = "phone" });

        // Assert
        NotifyMock.Verify(x => x.HandleNotificationEvent(expected), Times.Once);
    }

    [Fact]
    public void NotificationAction_UnknownAction_Ignored()
    {
        // Arrange - strict mock: any call to notify fails the test
        ResetAllMocks();
        var app = Context.GetApp<NotificationActionsApp>();

        // Act
        SendNotificationAction(new { action = "SomethingElse" });

        // Assert
        NotifyMock.Verify(x => x.HandleNotificationEvent(It.IsAny<NotifyActionEnum>()), Times.Never);
    }

    [Fact]
    public void NotificationAction_WithoutAction_LogsWarning()
    {
        // Arrange
        ResetAllMocks();
        LoggerMock.Invocations.Clear();
        var app = Context.GetApp<NotificationActionsApp>();

        // Act
        SendNotificationAction(new { title = "Test" });

        // Assert
        NotifyMock.Verify(x => x.HandleNotificationEvent(It.IsAny<NotifyActionEnum>()), Times.Never);
        LoggerMock.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public void OtherEventType_Ignored()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<NotificationActionsApp>();

        // Act
        SendNotificationAction(new { action = "RefreshHouseState" }, eventType: "zha_event");

        // Assert
        NotifyMock.Verify(x => x.HandleNotificationEvent(It.IsAny<NotifyActionEnum>()), Times.Never);
    }

    [Fact]
    public void NotificationAction_NullData_Ignored()
    {
        // Arrange
        ResetAllMocks();
        var app = Context.GetApp<NotificationActionsApp>();

        // Act - must not throw
        SendNotificationAction(null!);

        // Assert
        NotifyMock.Verify(x => x.HandleNotificationEvent(It.IsAny<NotifyActionEnum>()), Times.Never);
    }
}
