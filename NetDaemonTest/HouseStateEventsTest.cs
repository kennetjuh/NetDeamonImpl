using System.Collections.Generic;
using NetDaemonInterface.Buttons;
using Microsoft.Extensions.Logging;
using Moq;
using NetDaemonImpl.IObservable;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest;

public class HouseStateEventsTest
{
    private readonly HaContextMock _haMock;
    private readonly Subject<ButtonEvent> _buttonSubject = new();
    private readonly HouseStateEvents _houseStateEvents;

    public HouseStateEventsTest()
    {
        _haMock = new HaContextMock(Moq.MockBehavior.Strict);
        _haMock.CallBase = true;

        var logger = new Mock<ILogger<HouseStateEvents>>();
        var luxMock = new Mock<ILuxBasedBrightness>(MockBehavior.Strict);
        var buttonEventsMock = new Mock<IButtonEvents>(MockBehavior.Strict);
        buttonEventsMock.Setup(x => x.Event).Returns(_buttonSubject);

        _houseStateEvents = new HouseStateEvents(_haMock.Object, logger.Object, luxMock.Object, buttonEventsMock.Object);
    }

    [Fact]
    public void SingleClick_HouseInkom_PublishesAwake()
    {
        // Arrange
        HouseStateEvent? received = null;
        _houseStateEvents.Event.Subscribe(e => received = e);

        // Act
        _buttonSubject.OnNext(new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        Assert.NotNull(received);
        Assert.Equal(HouseStateEnum.Awake, received.State);
    }

    [Fact]
    public void DoubleClick_HouseInkom_PublishesAway()
    {
        // Arrange
        HouseStateEvent? received = null;
        _houseStateEvents.Event.Subscribe(e => received = e);

        // Act
        _buttonSubject.OnNext(new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Double, DateTime.MinValue));

        // Assert
        Assert.NotNull(received);
        Assert.Equal(HouseStateEnum.Away, received.State);
    }

    private List<HouseStateEvent> Collect()
    {
        var received = new List<HouseStateEvent>();
        _houseStateEvents.Event.Subscribe(received.Add);
        return received;
    }

    private void Press(ButtonDevice button, ButtonEventType type) =>
        _buttonSubject.OnNext(new ButtonEvent(button, type, DateTime.MinValue));

    [Fact]
    public void LongPress_HouseInkom_PublishesAwayAndArms()
    {
        // Arrange
        var received = Collect();

        // Act
        Press(ButtonAreas.House.Inkom, ButtonEventType.LongPress);

        // Assert
        var e = Assert.Single(received);
        Assert.Equal(HouseStateEnum.Away, e.State);
        Assert.True(e.ArmAlarm);
    }

    [Fact]
    public void LongPress_HouseVoordeur_PublishesSleepingAndArms()
    {
        // Arrange
        var received = Collect();

        // Act
        Press(ButtonAreas.House.Voordeur, ButtonEventType.LongPress);

        // Assert
        var e = Assert.Single(received);
        Assert.Equal(HouseStateEnum.Sleeping, e.State);
        Assert.True(e.ArmAlarm);
    }

    [Fact]
    public void DoubleClick_DoesNotArm()
    {
        // Arrange
        var received = Collect();

        // Act
        Press(ButtonAreas.House.Inkom, ButtonEventType.Double);

        // Assert
        Assert.False(Assert.Single(received).ArmAlarm);
    }

    [Fact]
    public void Publish_SendsEvent()
    {
        // Arrange
        var received = Collect();
        var e = new HouseStateEvent(HouseStateEnum.Awake, new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue));

        // Act
        _houseStateEvents.Publish(e);

        // Assert
        Assert.Same(e, Assert.Single(received));
    }

    [Fact]
    public void SingleClick_HouseVoordeur_PublishesAwake()
    {
        // Arrange
        HouseStateEvent? received = null;
        _houseStateEvents.Event.Subscribe(e => received = e);

        // Act
        _buttonSubject.OnNext(new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        Assert.NotNull(received);
        Assert.Equal(HouseStateEnum.Awake, received.State);
    }

    [Fact]
    public void OtherButton_IsIgnored()
    {
        // Arrange
        HouseStateEvent? received = null;
        _houseStateEvents.Event.Subscribe(e => received = e);

        // Act
        _buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Keuken.Keuken1, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void ButtonEvent_IncludesOriginalButtonEvent()
    {
        // Arrange
        HouseStateEvent? received = null;
        _houseStateEvents.Event.Subscribe(e => received = e);
        var buttonEvent = new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue);

        // Act
        _buttonSubject.OnNext(buttonEvent);

        // Assert
        Assert.NotNull(received);
        Assert.Equal(buttonEvent, received.button);
    }
}
