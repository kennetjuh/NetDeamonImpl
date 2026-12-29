using NetDaemonImpl.Modules.Notify;
using NetDaemonInterface;
using Xunit;

namespace NetDaemonTest.Modules;

public class NotifyRecordTest
{
    [Fact]
    public void RecordNotifyAction_UriPrefix_SetsActionToURI()
    {
        // Arrange
        var notifyAction = new NotifyAction(NotifyActionEnum.UriDeurbel, "Open Camera", "https://example.com");

        // Act
        var record = new RecordNotifyAction(notifyAction);

        // Assert
        Assert.Equal("URI", record.action);
        Assert.Equal("Open Camera", record.title);
        Assert.Equal("https://example.com", record.uri);
    }

    [Fact]
    public void RecordNotifyAction_NonUriPrefix_SetsActionToIdString()
    {
        // Arrange
        var notifyAction = new NotifyAction(NotifyActionEnum.AnswerCall, "Answer Call", () => { });

        // Act
        var record = new RecordNotifyAction(notifyAction);

        // Assert
        Assert.Equal("AnswerCall", record.action);
        Assert.Equal("Answer Call", record.title);
        Assert.Null(record.uri);
    }

    [Fact]
    public void RecordNotifyAction_UriDashboard_SetsActionToURI()
    {
        // Arrange
        var notifyAction = new NotifyAction(NotifyActionEnum.UriDashboard, "Dashboard", "/dashboard-homecontrol/home");

        // Act
        var record = new RecordNotifyAction(notifyAction);

        // Assert
        Assert.Equal("URI", record.action);
        Assert.Equal("Dashboard", record.title);
        Assert.Equal("/dashboard-homecontrol/home", record.uri);
    }

}