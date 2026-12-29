using Microsoft.Extensions.Options;
using Moq;
using NetDaemonImpl.Modules.Notify;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Modules;

public class NotifyActionsTest
{
    [Fact]
    public void NotifyActions_Constructor_CreatesAnActionPerEnumValue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var notifyMock = new Mock<INotify>(MockBehavior.Strict);
        var thinginoClientMock = new Mock<IThinginoClient>();

        // Act
        var optionsMock = new Mock<IOptions<ThinginoSettings>>();
        optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
        var actions = new NotifyActions(haMock.Object, notifyMock.Object, thinginoClientMock.Object, optionsMock.Object, Options.Create(new FrigateSettings { VoordeurUrl = "https://frigate.example.com" }));   

        // Assert
        Assert.Equal(Enum.GetValues<NotifyActionEnum>().Order(), actions.Actions.Keys.Order());
        Assert.Equal("https://frigate.example.com/", actions.Actions[NotifyActionEnum.UriFrigate].Uri);
        Assert.Equal("/dashboard-alarm/alarm", actions.Actions[NotifyActionEnum.UriAlarmDashboard].Uri);
        Assert.Null(actions.Actions[NotifyActionEnum.AlarmDisarm].Uri);
    }

    [Fact]
    public void NotifyActions_Constructor_ContainsRefresh()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var notifyMock = new Mock<INotify>(MockBehavior.Strict);
        var thinginoClientMock = new Mock<IThinginoClient>();

        // Act
        var optionsMock = new Mock<IOptions<ThinginoSettings>>();
        optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
        var actions = new NotifyActions(haMock.Object, notifyMock.Object, thinginoClientMock.Object, optionsMock.Object, Options.Create(new FrigateSettings { VoordeurUrl = "https://frigate.example.com" }));

        // Assert
        var refresh = actions.Actions[NotifyActionEnum.RefreshHouseState];
        Assert.Equal("Vernieuwen", refresh.Text);
        Assert.Null(refresh.Action);
        Assert.Null(refresh.Uri);
    }

    [Fact]
    public void NotifyActions_Constructor_ContainsDashboard()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var notifyMock = new Mock<INotify>(MockBehavior.Strict);
        var thinginoClientMock = new Mock<IThinginoClient>();

        // Act
        var optionsMock = new Mock<IOptions<ThinginoSettings>>();
        optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
        var actions = new NotifyActions(haMock.Object, notifyMock.Object, thinginoClientMock.Object, optionsMock.Object, Options.Create(new FrigateSettings { VoordeurUrl = "https://frigate.example.com" }));

        // Assert
        var dashboard = actions.Actions[NotifyActionEnum.UriDashboard];
        Assert.Equal("Dashboard", dashboard.Text);
        Assert.Equal("/dashboard-homecontrol/home", dashboard.Uri);
    }

    [Fact]
    public void NotifyActions_Constructor_ContainsUriActions()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var notifyMock = new Mock<INotify>(MockBehavior.Strict);
        var thinginoClientMock = new Mock<IThinginoClient>();

        // Act
        var optionsMock = new Mock<IOptions<ThinginoSettings>>();
        optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
        var actions = new NotifyActions(haMock.Object, notifyMock.Object, thinginoClientMock.Object, optionsMock.Object, Options.Create(new FrigateSettings { VoordeurUrl = "https://frigate.example.com" }));   

        // Assert
        Assert.True(actions.Actions.ContainsKey(NotifyActionEnum.UriDashboard));
        Assert.True(actions.Actions.ContainsKey(NotifyActionEnum.UriDeurbel));
    }

    [Fact]
    public void NotifyActions_AnswerCall_HasText()
    {
        var actions = new NotifyActions(new HaContextMock(MockBehavior.Strict).Object, Mock.Of<INotify>(), Mock.Of<IThinginoClient>(),
            Options.Create(new ThinginoSettings()), Options.Create(new FrigateSettings()));

        Assert.Equal("Opnemen", actions.Actions[NotifyActionEnum.AnswerCall].Text);
    }
}
