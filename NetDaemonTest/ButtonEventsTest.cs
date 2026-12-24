using NetDaemonInterface.Buttons;
using Microsoft.Extensions.Logging;
using Microsoft.Reactive.Testing;
using Moq;
using NetDaemonImpl.IObservable;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest;

public class ButtonEventsTest
{
    private readonly HaContextMock _haMock;
    private readonly ButtonEvents _buttonEvents;
    private readonly Mock<ILogger<ButtonEvents>> _logger = new();
    private readonly TestScheduler _scheduler = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();

    public ButtonEventsTest()
    {
        _haMock = new HaContextMock(Moq.MockBehavior.Strict);
        _haMock.CallBase = true;

        _buttonEvents = new ButtonEvents(_haMock.Object, _logger.Object, _scheduler);
    }

    [Fact]
    public void ZhaEvent_SingleClick_PublishesButtonEvent()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { command = "single", device_id = "5a6c7fad830336920fe922bf816f2256" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        Assert.NotNull(received);
        Assert.Equal(ButtonAreas.Woonkamer.Bank, received.Button);
        Assert.Equal(ButtonEventType.Single, received.Event);
    }

    [Fact]
    public void ZhaEvent_DoubleClick_PublishesButtonEvent()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { command = "double", device_id = "5a6c7fad830336920fe922bf816f2256" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        Assert.NotNull(received);
        Assert.Equal(ButtonAreas.Woonkamer.Bank, received.Button);
        Assert.Equal(ButtonEventType.Double, received.Event);
    }

    [Fact]
    public void ZhaEvent_Hold_PublishesLongPress()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { command = "hold", device_id = "5a6c7fad830336920fe922bf816f2256" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        Assert.NotNull(received);
        Assert.Equal(ButtonAreas.Woonkamer.Bank, received.Button);
        Assert.Equal(ButtonEventType.LongPress, received.Event);
    }

    [Fact]
    public void ZhaEvent_UnknownCommand_DoesNotPublish()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { command = "unknown_cmd", device_id = "5a6c7fad830336920fe922bf816f2256" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        Assert.Null(received);
    }

    private void VerifyWarnings(Times times)
    {
        _logger.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);
    }

    [Fact]
    public void ZhaEvent_AttributeUpdatedFromSensor_NoWarning()
    {
        // Arrange - motion sensors send attribute_updated as zha_event
        var json = JsonSerializer.SerializeToElement(new { command = "attribute_updated", device_id = "f46e8123a4679e2003d325be889e51f5" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        VerifyWarnings(Times.Never());
    }

    [Fact]
    public void ZhaEvent_ReleaseFromKnownButton_NoWarning()
    {
        // Arrange
        var json = JsonSerializer.SerializeToElement(new { command = "release", device_id = "064f4bfe12d6d7743cde8b427f53cb5a" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        VerifyWarnings(Times.Never());
    }

    [Fact]
    public void ZhaEvent_ButtonPressFromUnknownDevice_Warns()
    {
        // Arrange
        var json = JsonSerializer.SerializeToElement(new { command = "single", device_id = "unknown_device" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        VerifyWarnings(Times.Once());
    }

    [Fact]
    public void ZhaEvent_UnknownDeviceId_DoesNotPublish()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { command = "single", device_id = "unknown_device" });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = json });

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void ZhaEvent_NullDataElement_DoesNotPublish()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = null });

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void OtherEventType_IsIgnored()
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        var json = JsonSerializer.SerializeToElement(new { id = "becbdc29ed9e8e39d220feed7e215e7a", @event = 1002 });

        // Act
        _haMock.TriggerEvent(new Event { EventType = "other_event", DataElement = json });

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void ZhaEvent_PreviousEvent_IsTimeOfLastPressOfThatButton()
    {
        // Arrange
        var received = new System.Collections.Generic.List<ButtonEvent>();
        _buttonEvents.Event.Subscribe(received.Add);
        void Press(ButtonDevice button) => _haMock.TriggerEvent(new Event
        {
            EventType = "zha_event",
            DataElement = JsonSerializer.SerializeToElement(new { command = "single", device_id = button.DeviceId })
        });
        var firstPress = _scheduler.Now.UtcDateTime;

        // Act
        Press(ButtonAreas.Woonkamer.Bank);
        _scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        Press(ButtonAreas.House.Inkom);
        Press(ButtonAreas.Woonkamer.Bank);

        // Assert - the first press of a button has no previous one, also when another button was pressed
        Assert.Equal([DateTime.MinValue, DateTime.MinValue, firstPress], received.ConvertAll(x => x.previousEvent));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{ \"device_id\": \"5a6c7fad830336920fe922bf816f2256\" }")]
    [InlineData("{ \"command\": \"single\" }")]
    public void ZhaEvent_IncompleteData_WarnsWithoutError(string data)
    {
        // Arrange
        ButtonEvent? received = null;
        _buttonEvents.Event.Subscribe(e => received = e);

        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = JsonSerializer.Deserialize<JsonElement>(data) });

        // Assert
        Assert.Null(received);
        VerifyWarnings(Times.Once());
        VerifyNoErrors();
    }

    [Fact]
    public void ZhaEvent_ButtonPressFromUnknownDevice_NoError()
    {
        // Act
        _haMock.TriggerEvent(new Event { EventType = "zha_event", DataElement = JsonSerializer.SerializeToElement(new { command = "single", device_id = "unknown_device" }) });

        // Assert
        VerifyNoErrors();
    }

    private void VerifyNoErrors() => _logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
        It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
}
