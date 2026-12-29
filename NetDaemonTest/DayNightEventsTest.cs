using NetDaemonInterface.Buttons;
using Microsoft.Extensions.Logging;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.IObservable;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest;

public class DayNightEventsTest
{
    private readonly HaContextMock _haMock;
    private readonly Entities _entities;
    private readonly Mock<ILuxBasedBrightness> _luxMock;
    private readonly Subject<HouseStateEvent> _houseStateSubject = new();
    private readonly DayNightEvents _dayNightEvents;

    private static readonly HouseStateEvent DummyHouseStateEvent =
        new(HouseStateEnum.Home, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue));

    public DayNightEventsTest()
    {
        _haMock = new HaContextMock(Moq.MockBehavior.Strict);
        _haMock.CallBase = true;
        _haMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget?>(), It.IsAny<object?>())).CallBase();
        _entities = new Entities(_haMock.Object);

        var logger = new Mock<ILogger<DayNightEvents>>();
        _luxMock = new Mock<ILuxBasedBrightness>(MockBehavior.Strict);
        _luxMock.Setup(x => x.GetLux()).Returns(50);

        var houseStateMock = new Mock<IHouseStateEvents>(MockBehavior.Strict);
        houseStateMock.Setup(x => x.Event).Returns(_houseStateSubject);

        _dayNightEvents = new DayNightEvents(_haMock.Object, logger.Object, _luxMock.Object, houseStateMock.Object, new NetDaemonImpl.Modules.SettingsProvider(_haMock.Object));
    }

    /// <summary>Sets the current Day night state without a state change event, as it is at start.</summary>
    private void SetDayNight(string state) =>
        _haMock.Object._entityStates[_entities.InputSelect.DayOrNight.EntityId] = new EntityState { State = state };

    private void SetSunState(double elevation, bool rising)
    {
        var attrs = new { elevation, rising }.AsJsonElement();
        var state = new EntityState() { State = "below_horizon", AttributesJson = attrs };
        _haMock.Object._entityStates["sun.sun"] = state;
    }

    [Fact]
    public void DayToNight_ConditionsMet_PublishesNight()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);

        // Act - trigger CheckDayNight via house state event
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.NotNull(received);
        Assert.Equal(DayNightEnum.Night, received.State);
    }

    [Fact]
    public void NightToDay_ConditionsMet_PublishesDay()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        SetSunState(elevation: -3.0, rising: true);
        SetDayNight("Night");
        _luxMock.Setup(x => x.GetLux()).Returns(30);

        // Act - trigger CheckDayNight via house state event
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.NotNull(received);
        Assert.Equal(DayNightEnum.Day, received.State);
    }

    [Fact]
    public void DayToNight_LuxTooHigh_NoTransition()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(50);

        // Act - lux 50 > 30, should not transition
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void NightToDay_LuxTooLow_NoTransition()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        SetSunState(elevation: -3.0, rising: true);
        SetDayNight("Night");
        _luxMock.Setup(x => x.GetLux()).Returns(10);

        // Act - lux 10 <= 20, should not transition
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void DayToNight_ElevationPositive_NoTransition()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        SetSunState(elevation: 5.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);

        // Act - elevation 5 >= 0, should not transition
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void NightLuxSetting_Changed_UsesNewThresholdAtOnce()
    {
        // Arrange - lux 50 is above the default night lux of 30, so it stays day
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _houseStateSubject.OnNext(DummyHouseStateEvent);
        Assert.Null(received);

        // Act - raise the night lux setting in Home Assistant
        _haMock.TriggerStateChange(Settings.DayAndNight.NightLightBelow.EntityId, new EntityState { State = "60.0" });

        // Assert
        Assert.NotNull(received);
        Assert.Equal(DayNightEnum.Night, received.State);
    }

    [Fact]
    public void DayElevationSetting_Changed_UsesNewThresholdAtOnce()
    {
        // Arrange - elevation -6 is below the default day elevation of -5, so it stays night
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetSunState(elevation: -6.0, rising: true);
        SetDayNight("Night");
        _houseStateSubject.OnNext(DummyHouseStateEvent);
        Assert.Null(received);

        // Act
        _haMock.TriggerStateChange(Settings.DayAndNight.DaySunAbove.EntityId, new EntityState { State = "-8" });

        // Assert
        Assert.NotNull(received);
        Assert.Equal(DayNightEnum.Day, received.State);
    }

    private void VerifyStored(string service, Entity entity, Func<object, bool> data) =>
        _haMock.Verify(x => x.CallService(It.IsAny<string>(), service,
            It.Is<ServiceTarget?>(t => t!.EntityIds!.Single() == entity.EntityId), It.Is<object?>(d => data(d!))), Times.Once);

    [Fact]
    public void DayToNight_StoresStateInHomeAssistant()
    {
        // Arrange
        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);

        // Act
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        VerifyStored("select_option", _entities.InputSelect.DayOrNight, d => d is InputSelectSelectOptionParameters { Option: "Night" });
    }

    [Fact]
    public void NightToDay_StoresStateInHomeAssistant()
    {
        // Arrange
        SetSunState(elevation: -3.0, rising: true);
        SetDayNight("Night");
        _luxMock.Setup(x => x.GetLux()).Returns(30);

        // Act
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        VerifyStored("select_option", _entities.InputSelect.DayOrNight, d => d is InputSelectSelectOptionParameters { Option: "Day" });
    }

    [Theory]
    [InlineData("Day", -1.0, true, 10)]   // dark, but the sun is rising
    [InlineData("Night", -3.0, false, 30)] // light, but the sun is setting
    public void WrongSunDirection_NoTransition(string current, double elevation, bool rising, double lux)
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetSunState(elevation, rising);
        SetDayNight(current);
        _luxMock.Setup(x => x.GetLux()).Returns(lux);

        // Act
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.Null(received);
    }

    [Theory]
    [InlineData("lux1")]
    [InlineData("lux2")]
    [InlineData("sun")]
    public void SensorChange_ChecksDayNight(string source)
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);
        Assert.Null(received);

        // Act
        switch (source)
        {
            case "lux1": _haMock.TriggerStateChange(_entities.Sensor.SensorLux1, "10"); break;
            case "lux2": _haMock.TriggerStateChange(_entities.Sensor.SensorLux2, "10"); break;
            default: _haMock.TriggerStateChange(_entities.Sun.Sun, "below_horizon", new { elevation = -1.5, rising = false }); break;
        }

        // Assert
        Assert.NotNull(received);
        Assert.Equal(DayNightEnum.Night, received.State);
    }

    [Theory]
    [InlineData("Day", "Night", DayNightEnum.Night)]
    [InlineData("Night", "Day", DayNightEnum.Day)]
    public void ChangedByHand_PublishesAtOnce(string from, string to, DayNightEnum expected)
    {
        // Arrange - lux and sun give no transition
        SetSunState(elevation: 5.0, rising: false);
        SetDayNight(from);
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);

        // Act - the owner picks another value in the dropdown
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, to);

        // Assert
        Assert.NotNull(received);
        Assert.Equal(expected, received.State);
    }

    [Fact]
    public void OwnChange_EchoFromHomeAssistant_NotPublishedTwice()
    {
        // Arrange
        var received = new List<DayNightEnum>();
        _dayNightEvents.DayNightEvent.Subscribe(e => received.Add(e.State));
        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Act - Home Assistant reports the value NetDaemon just stored
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, "Night");

        // Assert
        Assert.Equal([DayNightEnum.Night], received);
    }

    [Fact]
    public void ChangedByHand_BackAndForth_PublishesEachChange()
    {
        // Arrange
        var received = new List<DayNightEnum>();
        _dayNightEvents.DayNightEvent.Subscribe(e => received.Add(e.State));
        SetSunState(elevation: 5.0, rising: false);
        SetDayNight("Day");

        // Act
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, "Night");
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, "Day");
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, "Night");

        // Assert
        Assert.Equal([DayNightEnum.Night, DayNightEnum.Day, DayNightEnum.Night], received);
    }

    [Fact]
    public void InvalidValue_Ignored()
    {
        // Arrange
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetSunState(elevation: 5.0, rising: false);
        SetDayNight("Day");

        // Act
        _haMock.TriggerStateChange(_entities.InputSelect.DayOrNight, "unavailable");

        // Assert
        Assert.Null(received);
    }

    [Fact]
    public void Start_ConditionsAlreadyMet_SwitchesAtOnce()
    {
        // Arrange - NetDaemon starts after sunset, Home Assistant still says Day
        SetSunState(elevation: -1.0, rising: false);
        SetDayNight("Day");
        _luxMock.Setup(x => x.GetLux()).Returns(10);

        // Act
        _ = new DayNightEvents(_haMock.Object, Mock.Of<ILogger<DayNightEvents>>(), _luxMock.Object,
            Mock.Of<IHouseStateEvents>(x => x.Event == _houseStateSubject), new NetDaemonImpl.Modules.SettingsProvider(_haMock.Object));

        // Assert
        VerifyStored("select_option", _entities.InputSelect.DayOrNight, d => d is InputSelectSelectOptionParameters { Option: "Night" });
    }

    [Theory]
    [InlineData("Day", true)]
    [InlineData("Day", false)]
    [InlineData("Night", true)]
    [InlineData("Night", false)]
    public void ExactlyAtTheThreshold_NoTransition(string current, bool elevationAtThreshold)
    {
        // Arrange - one value exactly at its setting, the other well past it
        var day = current == "Day";
        var elevation = day ? Settings.DayAndNight.NightSunBelow.Default : Settings.DayAndNight.DaySunAbove.Default;
        var lux = day ? Settings.DayAndNight.NightLightBelow.Default : Settings.DayAndNight.DayLightAbove.Default;
        var past = day ? -1 : 1;
        DayNightEvent? received = null;
        _dayNightEvents.DayNightEvent.Subscribe(e => received = e);
        SetDayNight(current);
        SetSunState(elevationAtThreshold ? elevation : elevation + past, rising: !day);
        _luxMock.Setup(x => x.GetLux()).Returns(elevationAtThreshold ? lux + past : lux);

        // Act
        _houseStateSubject.OnNext(DummyHouseStateEvent);

        // Assert
        Assert.Null(received);
    }
}
