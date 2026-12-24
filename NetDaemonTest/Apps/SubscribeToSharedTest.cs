using NetDaemonInterface.Buttons;
using Microsoft.Extensions.Logging;
using Moq;
using NetDaemonImpl.apps;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Reactive.Concurrency;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

/// <summary>
/// One app that fails while handling a shared event must not affect the other apps,
/// and must keep receiving the next events.
/// </summary>
public class SubscribeToSharedTest : TestBase
{
    private class SharedApp(IHaContext haContext, IScheduler scheduler, ILogger logger, ISettingsProvider settingsProvider)
        : MyNetDaemonBaseApp(haContext, scheduler, logger, settingsProvider)
    {
        public void Listen<T>(IObservable<T> stream, Action<T> handler) => SubscribeToShared(stream, handler);
        public void Listen(NumberSetting setting, Action<double> handler, bool runNow = false) => SubscribeToSetting(setting, handler, runNow);
        public void Listen(ToggleSetting setting, Action<bool> handler, bool runNow = false) => SubscribeToSetting(setting, handler, runNow);
    }

    private class ButtonArea(IHaContext haContext, IScheduler scheduler, ILogger logger, ISettingsProvider settingsProvider, IDelayProvider delayProvider,
        ILightControl lightControl, IButtonEvents buttonEvents, IHouseStateEvents houseStateEvents)
        : AreaBase(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, buttonEvents, houseStateEvents)
    {
        public List<ButtonEvent> Presses { get; } = new();
        public bool FailNext { get; set; }

        public override void ButtonPressed(ButtonEvent buttonEvent)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("light unavailable");
            }
            Presses.Add(buttonEvent);
        }
    }

    private readonly Mock<ILogger> logger1 = new();
    private readonly Mock<ILogger> logger2 = new();

    private SharedApp CreateApp(Mock<ILogger> logger) => new(HaMock.Object, Scheduler, logger.Object, SettingsProviderMock.Object);

    private ButtonArea CreateArea(Mock<ILogger> logger) => new(HaMock.Object, Scheduler, logger.Object, SettingsProviderMock.Object, DelayProviderMock.Object,
        LightControlMock.Object, DeconzButtonEventsMock.Object, HouseStateEventsMock.Object);

    private static void VerifyErrorLogged(Mock<ILogger> logger, Times times) =>
        logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);

    [Fact]
    public void HandlerFails_OtherAppsStillGetEvent_FailingAppKeepsListening()
    {
        // Arrange - app 1 subscribes first and fails on the first event
        var stream = new Subject<int>();
        var received1 = new List<int>();
        var received2 = new List<int>();
        var app1 = CreateApp(logger1);
        var app2 = CreateApp(logger2);
        app1.Listen<int>(stream, x =>
        {
            if (x == 1) throw new InvalidOperationException("boom");
            received1.Add(x);
        });
        app2.Listen<int>(stream, received2.Add);

        // Act
        stream.OnNext(1);
        stream.OnNext(2);

        // Assert
        Assert.Equal([1, 2], received2);
        Assert.Equal([2], received1);
        VerifyErrorLogged(logger1, Times.Once());
        VerifyErrorLogged(logger2, Times.Never());
    }

    [Fact]
    public void AppDisposed_StopsListening()
    {
        // Arrange
        var stream = new Subject<int>();
        var received = new List<int>();
        var app = CreateApp(logger1);
        app.Listen<int>(stream, received.Add);
        stream.OnNext(1);

        // Act
        app.Dispose();
        stream.OnNext(2);

        // Assert
        Assert.Equal([1], received);
        Assert.False(stream.HasObservers);
    }

    [Fact]
    public void ButtonHandlerFails_OtherAreaWithSameButtonStillReacts_FailingAreaKeepsReacting()
    {
        // Arrange - two areas on the same button; the first one fails on the first press
        var buttons = new Subject<ButtonEvent>();
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttons);
        var area1 = CreateArea(logger1);
        var area2 = CreateArea(logger2);
        area1.SubscribeToButtons(ButtonAreas.Woonkamer);
        area2.SubscribeToButtons(ButtonAreas.Woonkamer);
        area1.FailNext = true;
        var press = new ButtonEvent(ButtonAreas.Woonkamer.Woonkamer, ButtonEventType.Single, DateTime.MinValue);

        // Act
        buttons.OnNext(press);
        buttons.OnNext(press);

        // Assert - area 2 got both presses, area 1 failed once and then reacted again
        Assert.Equal(2, area2.Presses.Count);
        Assert.Single(area1.Presses);
        VerifyErrorLogged(logger1, Times.Once());
    }

    [Fact]
    public void SubscribeToButtons_OnlyButtonsOfThatArea()
    {
        // Arrange
        var buttons = new Subject<ButtonEvent>();
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttons);
        var area = CreateArea(logger1);
        area.SubscribeToButtons(ButtonAreas.Woonkamer);

        // Act
        buttons.OnNext(new ButtonEvent(ButtonAreas.Keuken.Keuken1, ButtonEventType.Single, DateTime.MinValue));
        buttons.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        Assert.Single(area.Presses);
        Assert.Equal(ButtonAreas.Woonkamer.Bank, area.Presses[0].Button);
    }

    [Fact]
    public void SubscribeToSetting_NumberAndToggle_GetNewValues()
    {
        // Arrange
        var number = new NumberSetting("Test number", 0, 100, Default: 5);
        var toggle = new ToggleSetting("Test toggle");
        var numberChanges = new Subject<double>();
        var toggleChanges = new Subject<bool>();
        SettingsProviderMock.Setup(x => x.Changes(number)).Returns(numberChanges);
        SettingsProviderMock.Setup(x => x.Changes(toggle)).Returns(toggleChanges);
        var numbers = new List<double>();
        var toggles = new List<bool>();
        var app = CreateApp(logger1);
        app.Listen(number, numbers.Add);
        app.Listen(toggle, toggles.Add);

        // Act
        numberChanges.OnNext(42);
        toggleChanges.OnNext(true);

        // Assert
        Assert.Equal([42], numbers);
        Assert.Equal([true], toggles);
    }

    [Fact]
    public void SubscribeToSetting_RunNow_CallsHandlerWithCurrentValueFirst()
    {
        // Arrange
        var number = new NumberSetting("Test number", 0, 100, Default: 5);
        var toggle = new ToggleSetting("Test toggle");
        var numberChanges = new Subject<double>();
        SettingsProviderMock.Setup(x => x.Changes(number)).Returns(numberChanges);
        SettingsProviderMock.Setup(x => x.Changes(toggle)).Returns(new Subject<bool>());
        SettingsProviderMock.Setup(x => x.Get(number)).Returns(30);
        SettingsProviderMock.Setup(x => x.Get(toggle)).Returns(true);
        var numbers = new List<double>();
        var toggles = new List<bool>();
        var app = CreateApp(logger1);

        // Act
        app.Listen(number, numbers.Add, runNow: true);
        app.Listen(toggle, toggles.Add, runNow: true);
        numberChanges.OnNext(42);

        // Assert
        Assert.Equal([30, 42], numbers);
        Assert.Equal([true], toggles);
    }
}
