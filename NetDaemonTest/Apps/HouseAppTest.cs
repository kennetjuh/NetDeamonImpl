using NetDaemonInterface.Buttons;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

public class HouseAppTest : TestBase
{
    private readonly Subject<DayNightEvent> dayNightSubject = new();
    private readonly Subject<HouseStateEvent> houseStateSubject = new();
    private readonly Subject<ButtonEvent> buttonSubject = new();

    private void SetupObservables()
    {
        DayNightEventsMock.Setup(x => x.DayNightEvent).Returns(dayNightSubject);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStateSubject);
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        // RegisterServiceCallBack internally calls CallService("netdaemon", "register_service", ...)
        HaMock.Setup(x => x.CallService("netdaemon", "register_service", null, It.IsAny<object>()));
    }

    private void SetupAwayAction()
    {
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), 0)).Returns(false);
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.IsAny<ServiceTarget>(), null));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
    }

    private void SetupSetHouseState(HouseStateEnum state)
    {
        HaMock.Setup(x => x.CallService("input_text", "set_value",
            It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.InputText.Housestate.EntityId),
            It.Is<InputTextSetValueParameters>(p => p.Value == state.ToString())));
    }

    private void VerifySetLight(LightEntity light, double? brightness, Times times)
    {
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == light.EntityId), brightness), times);
    }

    /// <summary>
    /// Every light and plug that must be off when nobody is home. Deliberately a separate list:
    /// a light that is forgotten in the app fails the test.
    /// </summary>
    private void VerifyEverythingOff(LightEntity? except = null)
    {
        LightEntity[] lights =
        [
            Entities.Light.WoonkamerBank, Entities.Light.WoonkamerBureau, Entities.Light.WoonkamerNis,
            Entities.Light.LightKeuken, Entities.Light.LightKeukenEiland, Entities.Light.Eetkamer,
            Entities.Light.Inkom, Entities.Light.Washal,
            Entities.Light.LightBadkamer, Entities.Light.LightBadkamerNis,
            Entities.Light.HalBoven, Entities.Light.HalBovenZij,
            Entities.Light.SlaapkamerCaitlyn, Entities.Light.SlaapkamerDamon, Entities.Light.SlaapkamerKen, Entities.Light.Rommelkamer,
            Entities.Light.LightVeranda, Entities.Light.SfeerGarage,
            Entities.Light.LightGarageLinks, Entities.Light.LightGarageRechts1, Entities.Light.LightGarageRechts2,
        ];
        foreach (var light in lights)
        {
            VerifySetLight(light, 0, light.EntityId == except?.EntityId ? Times.Never() : Times.Once());
        }

        SwitchEntity[] plugs =
        [
            Entities.Switch.PlugKelder, Entities.Switch.PlugWoonkamerKast,
            Entities.Switch.Kerstboom, Entities.Switch.PlugKerst2, Entities.Switch.PlugKerst3,
        ];
        foreach (var plug in plugs)
        {
            HaMock.VerifyServiceCalled(plug, "switch", "turn_off");
        }
    }

    private void SetupAwake()
    {
        SetupSetHouseState(HouseStateEnum.Awake);
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(false);
        HaMock.Setup(x => x.CallService("switch", "turn_on", It.IsAny<ServiceTarget>(), null));
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.IsAny<ServiceTarget>(), null));
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
    }

    [Fact]
    public void HouseApp_Constructor_DefaultDay_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        // Default DayNight state = Day → SetLight(WandlampVoordeur, 0)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        // Act
        var app = Context.GetApp<HouseApp>();

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void HouseApp_Constructor_Night_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        HaMock.TriggerStateChange(Entities.InputSelect.DayNight.EntityId, new EntityState() { State = "Night" });
        // Night state → SetLight(WandlampVoordeur, 1)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 1)).Returns(false);

        // Act
        var app = Context.GetApp<HouseApp>();

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void HouseApp_DayNightEvent_Day_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        // Also set up for the event trigger (brightness 1 for Night, then 0 for Day)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        // Act
        dayNightSubject.OnNext(new DayNightEvent(DayNightEnum.Day));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void HouseApp_DayNightEvent_Night_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        // Constructor Day → SetLight(WandlampVoordeur, 0)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        // Set up for Night event → SetLight(WandlampVoordeur, 1)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 1)).Returns(false);

        // Act
        dayNightSubject.OnNext(new DayNightEvent(DayNightEnum.Night));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void HouseApp_HouseState_Away_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        SetupSetHouseState(HouseStateEnum.Away);
        SetupAwayAction();

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Away,
            new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        // Assert
        VerifyAllMocks();
        VerifyEverythingOff();
    }

    [Fact]
    public void HouseApp_HouseState_Awake_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        // Awake calls AwayAction (SetLight 0) + Awake-specific lights + TurnOn/TurnOff switches
        SetupAwake();

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake,
            new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        // Assert - Awake lights replace the off action of AwayAction
        VerifyAllMocks();
        VerifySetLight(Entities.Light.LightKeukenEiland, 50, Times.Once());
        VerifySetLight(Entities.Light.LightKeukenEiland, 0, Times.Never());
        VerifySetLight(Entities.Light.WoonkamerNis, 10, Times.Once());
        VerifySetLight(Entities.Light.WoonkamerNis, 0, Times.Never());
        VerifySetLight(Entities.Light.WoonkamerBank, 0, Times.Once());
        // Voordeur button: the inkom light stays off
        VerifySetLight(Entities.Light.Inkom, 0, Times.Once());
        HaMock.Verify(x => x.CallService("switch", "turn_on",
            It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Switch.PlugWoonkamerKast.EntityId), null), Times.Once);
    }

    [Fact]
    public void HouseApp_HouseState_AwakeFromInkom_FirstPress_InkomLightOn()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);
        var app = Context.GetApp<HouseApp>();
        SetupAwake();

        // Act - previous press of the inkom button was long ago
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake,
            new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, Scheduler.Now.UtcDateTime.AddSeconds(-3))));

        // Assert
        VerifySetLight(Entities.Light.Inkom, 10, Times.Once());
        VerifySetLight(Entities.Light.Inkom, 0, Times.Never());
    }

    [Fact]
    public void HouseApp_HouseState_AwakeFromInkom_SecondPressWithin2Seconds_InkomLightOff()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);
        var app = Context.GetApp<HouseApp>();
        SetupAwake();

        // Act - pressed again within 2 seconds
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake,
            new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, Scheduler.Now.UtcDateTime.AddSeconds(-1))));

        // Assert
        VerifySetLight(Entities.Light.Inkom, 10, Times.Never());
        VerifySetLight(Entities.Light.Inkom, 0, Times.Once());
    }

    [Fact]
    public void HouseApp_HouseState_Sleeping_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        SetupSetHouseState(HouseStateEnum.Sleeping);
        SetupAwayAction();
        // Sleeping-specific: SetLight(SlaapkamerKen, 1)
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.SlaapkamerKen.EntityId), 1)).Returns(false);

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Sleeping,
            new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        // Assert - everything off, only the light in the bedroom stays on at the lowest level
        VerifyAllMocks();
        VerifyEverythingOff(except: Entities.Light.SlaapkamerKen);
    }

    [Fact]
    public void HouseApp_HouseState_Holiday_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        SetupSetHouseState(HouseStateEnum.Holiday);
        SetupAwayAction();

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Holiday,
            new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        // Assert
        VerifyAllMocks();
        VerifyEverythingOff();
    }

    [Theory]
    [InlineData("Away", 1)]
    [InlineData("NotAState", 0)]
    public void HouseApp_ChangeHouseStateService_SetsState(string state, int calls)
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(
            It.Is<LightEntity>(l => l.EntityId == Entities.Light.WandlampVoordeur.EntityId), 0)).Returns(false);

        var app = Context.GetApp<HouseApp>();

        SetupSetHouseState(HouseStateEnum.Away);
        SetupAwayAction();

        // Act
        var data = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            domain = "netdaemon",
            service = "ChangeHouseState",
            service_data = new { state },
        });
        HaMock.TriggerEvent(new Event { EventType = "call_service", DataElement = data });

        // Assert
        HaMock.Verify(x => x.CallService("input_text", "set_value",
            It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.InputText.Housestate.EntityId),
            It.IsAny<InputTextSetValueParameters>()), Times.Exactly(calls));
    }

    [Fact]
    public void HouseApp_ChangeHouseStateService_Holiday_PublishedWithAlarm()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), 0)).Returns(false);
        HouseStateEventsMock.Setup(x => x.Publish(It.IsAny<HouseStateEvent>())).Callback<HouseStateEvent>(houseStateSubject.OnNext);
        var app = Context.GetApp<HouseApp>();
        SetupSetHouseState(HouseStateEnum.Holiday);
        SetupAwayAction();

        // Act
        var data = System.Text.Json.JsonSerializer.SerializeToElement(new
        {
            domain = "netdaemon",
            service = "ChangeHouseState",
            service_data = new { state = "Holiday" },
        });
        HaMock.TriggerEvent(new Event { EventType = "call_service", DataElement = data });

        // Assert - other apps get it once and the alarm is armed; the house itself changes once
        HouseStateEventsMock.Verify(x => x.Publish(It.Is<HouseStateEvent>(e => e.State == HouseStateEnum.Holiday && e.ArmAlarm)), Times.Once);
        HaMock.Verify(x => x.CallService("input_text", "set_value", It.IsAny<ServiceTarget>(),
            It.Is<InputTextSetValueParameters>(p => p.Value == "Holiday")), Times.Once);
        VerifyEverythingOff();
    }

    private void CreateHouseAppAndPress(ButtonEvent press)
    {
        ResetAllMocks();
        SetupObservables();
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(false);
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), null));
        Context.GetApp<HouseApp>();
        LightControlMock.Invocations.Clear();
        HaMock.Invocations.Clear();

        buttonSubject.OnNext(press);
    }

    [Fact]
    public void HouseApp_BankButton_Single_RestOfTheHouseOff()
    {
        // Act
        CreateHouseAppAndPress(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Single, DateTime.MinValue));

        // Assert - every light outside the living room goes off, only the Eiland light is on like in Awake
        LightEntity[] off =
        [
            Entities.Light.LightKeuken, Entities.Light.Eetkamer,
            Entities.Light.Inkom, Entities.Light.Washal,
            Entities.Light.LightBadkamer, Entities.Light.LightBadkamerNis,
            Entities.Light.HalBoven, Entities.Light.HalBovenZij,
            Entities.Light.SlaapkamerCaitlyn, Entities.Light.SlaapkamerDamon, Entities.Light.SlaapkamerKen, Entities.Light.Rommelkamer,
            Entities.Light.LightVeranda, Entities.Light.SfeerGarage,
            Entities.Light.LightGarageLinks, Entities.Light.LightGarageRechts1, Entities.Light.LightGarageRechts2,
        ];
        foreach (var light in off)
        {
            VerifySetLight(light, 0, Times.Once());
        }
        VerifySetLight(Entities.Light.LightKeukenEiland, 50, Times.Once());
        HaMock.VerifyServiceCalled(Entities.Switch.PlugKelder, "switch", "turn_off");

        // Assert - nothing else: not the lights of the Woonkamer app, the christmas plugs or the house state
        LightControlMock.Verify(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>()), Times.Exactly(off.Length + 1));
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Once);
    }

    [Fact]
    public void HouseApp_OtherPresses_NothingChanges()
    {
        ButtonEvent[] presses =
        [
            new(ButtonAreas.Woonkamer.Bank, ButtonEventType.Double, DateTime.MinValue),
            new(ButtonAreas.Woonkamer.Bank, ButtonEventType.LongPress, DateTime.MinValue),
            new(ButtonAreas.Woonkamer.Woonkamer, ButtonEventType.Single, DateTime.MinValue),
        ];
        foreach (var press in presses)
        {
            // Act
            CreateHouseAppAndPress(press);

            // Assert
            LightControlMock.Verify(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>()), Times.Never);
            HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        }
    }

    [Fact]
    public void HouseApp_Awake_ChristmasPlugsOn()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        SetupAwake();
        var app = Context.GetApp<HouseApp>();

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake,
            new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        // Assert
        foreach (var plug in new[] { Entities.Switch.Kerstboom, Entities.Switch.PlugKerst2, Entities.Switch.PlugKerst3 })
        {
            HaMock.VerifyServiceCalled(plug, "switch", "turn_on");
            HaMock.VerifyServiceCalled(plug, "switch", "turn_off", null, Times.Never());
        }
    }

    [Fact]
    public void HouseApp_AwakeFromInkom_SecondPressAfterExactly2Seconds_InkomLightOff()
    {
        // Arrange
        ResetAllMocks();
        SetupObservables();
        SetupAwake();
        var app = Context.GetApp<HouseApp>();

        // Act
        houseStateSubject.OnNext(new HouseStateEvent(HouseStateEnum.Awake,
            new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, Scheduler.Now.UtcDateTime.AddSeconds(-2))));

        // Assert
        VerifySetLight(Entities.Light.Inkom, 0, Times.Once());
        VerifySetLight(Entities.Light.Inkom, 10, Times.Never());
    }

    private SwitchEntity[] ChristmasPlugs => [Entities.Switch.Kerstboom, Entities.Switch.PlugKerst2, Entities.Switch.PlugKerst3];

    private void VerifyChristmasPlugs(string service, Times times)
    {
        foreach (var plug in ChristmasPlugs)
        {
            HaMock.VerifyServiceCalled(plug, "switch", service, null, times);
        }
    }

    private void StartHouse(HouseStateEnum state)
    {
        ResetAllMocks();
        SetupObservables();
        SetupAwake();
        HaMock.Setup(x => x.CallService("input_text", "set_value", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        HaMock.Setup(x => x.CallService("input_boolean", "turn_on", It.IsAny<ServiceTarget>(), null));
        HaMock.TriggerStateChange(Entities.InputText.Housestate, state.ToString());
        Context.GetApp<HouseApp>();
    }

    private void Press(HouseStateEnum state) =>
        houseStateSubject.OnNext(new HouseStateEvent(state, new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

    [Theory]
    [InlineData(HouseStateEnum.Awake)]
    [InlineData(HouseStateEnum.Away)]
    [InlineData(HouseStateEnum.Sleeping)]
    [InlineData(HouseStateEnum.Holiday)]
    public void ChristmasOff_HouseStateLeavesThePlugsAlone(HouseStateEnum state)
    {
        StartHouse(HouseStateEnum.Awake);
        SetToggle(Settings.Christmas.Mode, false);
        HaMock.Invocations.Clear();

        Press(state);

        VerifyChristmasPlugs("turn_on", Times.Never());
        VerifyChristmasPlugs("turn_off", Times.Never());
    }

    [Theory]
    [InlineData(HouseStateEnum.Awake, true)]
    [InlineData(HouseStateEnum.Away, false)]
    [InlineData(HouseStateEnum.Sleeping, false)]
    public void ChristmasTurnedOn_PlugsOnAtOnce_OnlyWhileAwake(HouseStateEnum state, bool on)
    {
        StartHouse(state);

        SetToggle(Settings.Christmas.Mode, true);

        VerifyChristmasPlugs("turn_on", on ? Times.Once() : Times.Never());
        VerifyChristmasPlugs("turn_off", Times.Never());
    }

    [Fact]
    public void ChristmasTurnedOff_PlugsOffAtOnce()
    {
        StartHouse(HouseStateEnum.Awake);

        SetToggle(Settings.Christmas.Mode, false);

        VerifyChristmasPlugs("turn_off", Times.Once());
        VerifyChristmasPlugs("turn_on", Times.Never());
    }

    [Theory]
    [InlineData(HouseStateEnum.Sleeping, false, 1)]
    [InlineData(HouseStateEnum.Sleeping, true, 0)]
    [InlineData(HouseStateEnum.Away, false, 0)]
    [InlineData(HouseStateEnum.Awake, false, 0)]
    public void MotionLightsOff_OnAgainAtSleeping(HouseStateEnum state, bool motionLights, int calls)
    {
        StartHouse(HouseStateEnum.Awake);
        SetToggle(Settings.Motion.Lights, motionLights);

        Press(state);

        HaMock.Verify(x => x.CallService("input_boolean", "turn_on",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "input_boolean.motion_lights"), null), Times.Exactly(calls));
    }
}
