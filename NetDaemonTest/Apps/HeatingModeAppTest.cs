using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

public class HeatingModeAppTest : TestBase
{
    private const string TadoMode = "select.keuken_schedule_mode";
    private const string NextChange = "sensor.keuken_next_schedule_change";
    private const string Thermostat = "climate.tado_smart_thermostat_ru3248113920";
    private readonly Subject<string> _settingChanges = new();
    private string _helper = "Vakantie";

    private void Setup(string? tadoType, string helper)
    {
        ResetAllMocks();
        _helper = helper;
        if (tadoType is not null)
        {
            HaMock.Object.TriggerStateChange(TadoMode, tadoType);
        }
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns(() => _helper);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Heating.Mode)).Returns(_settingChanges);
        // Setting the helper or tado's select changes their state, as Home Assistant does.
        HaMock.Setup(x => x.CallService("input_select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<InputSelectSelectOptionParameters>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, _, data) =>
            {
                _helper = (string)((InputSelectSelectOptionParameters)data!).Option!;
                _settingChanges.OnNext(_helper);
            });
        HaMock.Setup(x => x.CallService("button", "press", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        HaMock.Setup(x => x.CallService("select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<SelectSelectOptionParameters>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, target, data) =>
                HaMock.Object.TriggerStateChange(target!.EntityIds!.Single(), (string)((SelectSelectOptionParameters)data!).Option!));
    }

    private void VerifyHelperSet(string name, Times times) =>
        HaMock.Verify(x => x.CallService("input_select", "select_option",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "input_select.heating_mode"),
            It.Is<InputSelectSelectOptionParameters>(p => (string)p.Option! == name)), times);

    private void VerifyTadoSet(string tadoType, Times times) =>
        HaMock.Verify(x => x.CallService("select", "select_option",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == TadoMode),
            It.Is<SelectSelectOptionParameters>(p => (string)p.Option! == tadoType)), times);

    private void VerifyTadoNeverSet() =>
        HaMock.Verify(x => x.CallService("select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<SelectSelectOptionParameters>()), Times.Never);

    [Fact]
    public void Names_CoverAllOptionsOfTheSetting()
    {
        Assert.Equal(Settings.Heating.Mode.Options.Order(),
            HeatingModeApp.TadoTypes.Keys.Concat(HeatingModeApp.Temperatures.Keys).Append(HeatingModeApp.Away).Order());
        Assert.Equal(["one_day", "seven_day", "three_day"], HeatingModeApp.TadoTypes.Values.Order());
    }

    [Fact]
    public void Start_DropdownFollowsTado_TadoUnchanged()
    {
        Setup("seven_day", helper: "Vakantie");

        Context.GetApp<HeatingModeApp>();

        VerifyHelperSet("Kantoor week", Times.Once());
        Assert.Equal("Kantoor week", _helper);
        VerifyTadoNeverSet();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown")]
    [InlineData("mixed")]
    public void Start_TadoUnknown_NothingChanged(string? tadoType)
    {
        Setup(tadoType, helper: "Kids week");

        Context.GetApp<HeatingModeApp>();

        VerifyHelperSet("Vakantie", Times.Never());
        VerifyHelperSet("Kantoor week", Times.Never());
        VerifyTadoNeverSet();
        Assert.Equal("Kids week", _helper);
    }

    [Fact]
    public void Start_AlreadyInStep_NothingChanged()
    {
        Setup("one_day", helper: "Vakantie");

        Context.GetApp<HeatingModeApp>();

        HaMock.Verify(x => x.CallService(It.IsAny<string>(), "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
    }

    [Theory]
    [InlineData("Vakantie", "one_day")]
    [InlineData("Kids week", "three_day")]
    [InlineData("Kantoor week", "seven_day")]
    public void ChooseName_SetsTadoType_Once(string name, string tadoType)
    {
        var start = tadoType == "one_day" ? "seven_day" : "one_day";
        Setup(start, helper: start == "one_day" ? "Vakantie" : "Kantoor week");
        Context.GetApp<HeatingModeApp>();

        _helper = name;
        _settingChanges.OnNext(name);

        VerifyTadoSet(tadoType, Times.Once());
        Assert.Equal(tadoType, HaMock.Object.GetState(TadoMode)!.State);
        Assert.Equal(name, _helper);
    }

    [Fact]
    public void ChooseName_TadoAlreadyThere_NotSentAgain()
    {
        Setup("three_day", helper: "Kids week");
        Context.GetApp<HeatingModeApp>();

        _settingChanges.OnNext("Kids week");
        _settingChanges.OnNext("Not a schedule");

        VerifyTadoNeverSet();
    }

    [Fact]
    public void TadoChangedInApp_DropdownFollows_TadoNotSetBack()
    {
        Setup("one_day", helper: "Vakantie");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(TadoMode, "three_day");

        VerifyHelperSet("Kids week", Times.Once());
        Assert.Equal("Kids week", _helper);
        VerifyTadoNeverSet();
    }

    [Fact]
    public void TadoUnavailable_DropdownKept()
    {
        Setup("one_day", helper: "Vakantie");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(TadoMode, "unavailable");

        HaMock.Verify(x => x.CallService("input_select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Assert.Equal("Vakantie", _helper);
    }

    [Fact]
    public void TadoEntityRemoved_DropdownKept()
    {
        Setup("one_day", helper: "Vakantie");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.StateAllChangeSubject.OnNext(new StateChange(new Entity(HaMock.Object, TadoMode), new EntityState { State = "one_day" }, null));

        HaMock.Verify(x => x.CallService(It.IsAny<string>(), "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Assert.Equal("Vakantie", _helper);
    }

    [Fact]
    public void Dispose_StopsFollowing()
    {
        Setup("one_day", helper: "Vakantie");
        var app = Context.GetApp<HeatingModeApp>();

        app.Dispose();
        HaMock.Object.TriggerStateChange(TadoMode, "seven_day");
        _settingChanges.OnNext("Kids week");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        HaMock.Verify(x => x.CallService(It.IsAny<string>(), "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        VerifyPlansFetched(Times.Never());
    }
    private void VerifyPlansFetched(Times times) =>
        HaMock.Verify(x => x.CallService("button", "press",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "button.tado_home_refresh_all_zone_plans"), It.IsAny<object>()), times);

    private string InHours(double hours) => Scheduler.Now.AddHours(hours).ToString("O");

    [Fact]
    public void Start_NextSwitchPointUnknown_FetchedOnceAfterAMinute()
    {
        Setup("one_day", helper: "Vakantie");
        Context.GetApp<HeatingModeApp>();

        Scheduler.AdvanceBy(TimeSpan.FromSeconds(59).Ticks);
        VerifyPlansFetched(Times.Never());
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        VerifyPlansFetched(Times.Once());
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void Start_NextSwitchPointPast_Fetched()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(-1));
        Context.GetApp<HeatingModeApp>();

        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void SwitchPoint_FetchedOneMinuteAfterAndAMinuteQuiet()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(2));
        Context.GetApp<HeatingModeApp>();

        Scheduler.AdvanceBy(TimeSpan.FromHours(2).Add(TimeSpan.FromMinutes(1)).Ticks);
        VerifyPlansFetched(Times.Never());
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void SwitchPointMoved_OnlyNewOneFetched()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(2));
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(NextChange, InHours(5));
        Scheduler.AdvanceBy(TimeSpan.FromHours(4).Ticks);
        VerifyPlansFetched(Times.Never());
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Add(TimeSpan.FromMinutes(2)).Ticks);
        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void SetpointAndScheduleTypeChanges_OneFetch()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(5));
        HaMock.Object.TriggerStateChange(Thermostat, "heat", new { temperature = 15.0 });
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(Thermostat, "heat", new { temperature = 15.0 });
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(2).Ticks);
        VerifyPlansFetched(Times.Never());

        HaMock.Object.TriggerStateChange(Thermostat, "heat", new { temperature = 19.0 });
        HaMock.Object.TriggerStateChange(TadoMode, "three_day");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(2).Ticks);
        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void SetpointChange_Fetched()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(5));
        HaMock.Object.TriggerStateChange(Thermostat, "heat", new { temperature = 15.0 });
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(Thermostat, "heat", new { temperature = 19.0 });
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void ScheduleTypeChange_Fetched()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(5));
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(TadoMode, "three_day");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        VerifyPlansFetched(Times.Once());
    }

    [Fact]
    public void Start_NextSwitchPointIsNow_FetchedAfterAMinute()
    {
        Setup("one_day", helper: "Vakantie");
        HaMock.Object.TriggerStateChange(NextChange, InHours(0));
        Context.GetApp<HeatingModeApp>();

        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        VerifyPlansFetched(Times.Once());
    }

    private const string ZoneMode = "sensor.keuken_zone_mode";
    private const string Presence = "select.tado_home_presence_mode";
    private TadoHijackSetModeParameters? _setMode;

    private void SetupOverride(string helper, string presence = "home", string tadoType = "three_day")
    {
        Setup(tadoType, helper);
        HaMock.Object.TriggerStateChange(Presence, presence);
        HaMock.Setup(x => x.CallService("tado_hijack", "set_mode", It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, _, data) => _setMode = (TadoHijackSetModeParameters)data!);
    }

    private void Choose(string name)
    {
        _helper = name;
        _settingChanges.OnNext(name);
    }

    private string PresenceNow => HaMock.Object.GetState(Presence)!.State!;

    private void VerifyResumed(Times times) =>
        HaMock.Verify(x => x.CallService("button", "press",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "button.keuken_resume_schedule"), It.IsAny<object>()), times);

    [Theory]
    [InlineData("17°", 17)]
    [InlineData("18°", 18)]
    public void ChooseTemperature_ManualWithoutEnd(string name, double temperature)
    {
        SetupOverride("Kids week");
        Context.GetApp<HeatingModeApp>();

        Choose(name);

        Assert.Equal(temperature, _setMode!.Temperature);
        Assert.Equal("heat", _setMode.HvacMode);
        Assert.Equal("manual", _setMode.Overlay);
        Assert.Null(_setMode.Duration);
        Assert.Equal("climate.tado_home_ru3248113920_local_climate", _setMode.EntityId);
        VerifyTadoNeverSet();
    }

    [Fact]
    public void ChooseAwayAndBack_PresenceFollows_ScheduleTypeKept()
    {
        SetupOverride("Kids week");
        Context.GetApp<HeatingModeApp>();

        Choose("Away");
        Assert.Equal("away", PresenceNow);
        Choose("Kids week");

        Assert.Equal("home", PresenceNow);
        VerifyTadoSet("three_day", Times.Never());
        VerifyResumed(Times.Never());
        Assert.Null(_setMode);
    }

    [Fact]
    public void TemperatureToSameSchedule_ResumesSchedule()
    {
        SetupOverride("18°");
        Context.GetApp<HeatingModeApp>();

        Choose("Kids week");

        VerifyResumed(Times.Once());
        VerifyTadoNeverSet();
    }

    [Fact]
    public void TemperatureToOtherSchedule_SwitchingIsEnough()
    {
        SetupOverride("18°");
        Context.GetApp<HeatingModeApp>();

        Choose("Kantoor week");

        VerifyTadoSet("seven_day", Times.Once());
        VerifyResumed(Times.Never());
        Assert.Equal("Kantoor week", _helper);
    }

    [Fact]
    public void TemperatureToAway_TemperatureEnds()
    {
        SetupOverride("17°");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(ZoneMode, "manual");
        Choose("Away");

        VerifyResumed(Times.Once());
        Assert.Equal("home", PresenceNow);
        HaMock.Object.TriggerStateChange(ZoneMode, "unavailable");
        Assert.Equal("home", PresenceNow);
        HaMock.Object.TriggerStateChange(ZoneMode, "schedule");
        Assert.Equal("away", PresenceNow);
    }

    [Fact]
    public void TemperatureToAway_ZoneModeNeverReported_AwayAfterTimeout()
    {
        SetupOverride("17°");
        // Old value: the sensor did not see the temperature yet
        HaMock.Object.TriggerStateChange(ZoneMode, "schedule");
        Context.GetApp<HeatingModeApp>();

        Choose("Away");

        Scheduler.AdvanceBy((HeatingModeApp.ResumeTimeout - TimeSpan.FromSeconds(1)).Ticks);
        Assert.Equal("home", PresenceNow);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        Assert.Equal("away", PresenceNow);
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        Assert.Equal("Away", _helper);
    }

    [Theory]
    [InlineData("Kids week")]
    [InlineData("18°")]
    public void TemperatureToAway_OtherChoiceWhileWaiting_NeverAway(string choice)
    {
        SetupOverride("17°");
        HaMock.Object.TriggerStateChange(ZoneMode, "manual");
        Context.GetApp<HeatingModeApp>();

        Choose("Away");
        Choose(choice);
        HaMock.Object.TriggerStateChange(ZoneMode, "schedule");
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        Assert.Equal("home", PresenceNow);
        Assert.Equal(choice, _helper);
    }

    [Fact]
    public void AwayToTemperatureAndBack_PresenceSettlesWhileWaiting_StaysAway()
    {
        SetupOverride("Away", presence: "away");
        Context.GetApp<HeatingModeApp>();

        Choose("17°");
        HaMock.Object.TriggerStateChange(ZoneMode, "manual");
        Choose("Away");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(2).Ticks);
        Assert.Equal("Away", _helper);
        HaMock.Object.TriggerStateChange(ZoneMode, "schedule");

        Assert.Equal("away", PresenceNow);
        Assert.Equal("Away", _helper);
    }

    [Fact]
    public void AwayToTemperature_HomeAndTemperature()
    {
        SetupOverride("Away", presence: "away");
        Context.GetApp<HeatingModeApp>();

        Choose("17°");

        Assert.Equal("home", PresenceNow);
        Assert.Equal(17, _setMode!.Temperature);
        VerifyResumed(Times.Never());
    }

    [Theory]
    [InlineData("Away", "away")]
    [InlineData("17°", "home")]
    public void Start_OverrideKept(string option, string presence)
    {
        SetupOverride(option, presence);

        Context.GetApp<HeatingModeApp>();
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        Assert.Equal(option, _helper);
        Assert.Null(_setMode);
        VerifyTadoNeverSet();
    }

    [Fact]
    public void ScheduleTypeBackFromUnavailable_TemperatureKept()
    {
        SetupOverride("17°");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(TadoMode, "unavailable");
        HaMock.Object.TriggerStateChange(TadoMode, "three_day");
        Assert.Equal("17°", _helper);

        HaMock.Object.TriggerStateChange(TadoMode, "one_day");
        Assert.Equal("Vakantie", _helper);
    }

    [Fact]
    public void ScheduleTypeChangedWhileAway_AwayKept()
    {
        SetupOverride("Away", presence: "away");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(TadoMode, "one_day");

        Assert.Equal("Away", _helper);
    }

    [Theory]
    [InlineData("home")]
    [InlineData("auto")]
    public void AwayInTadoApp_DropdownFollows_BothWays(string back)
    {
        SetupOverride("Kids week");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(Presence, "away");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        Assert.Equal("Away", _helper);

        HaMock.Object.TriggerStateChange(Presence, back);
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        Assert.Equal("Kids week", _helper);
        Assert.Equal(back, PresenceNow);
    }

    [Fact]
    public void PresenceWrongForAMoment_AwayKept()
    {
        SetupOverride("Away", presence: "away");
        Context.GetApp<HeatingModeApp>();

        HaMock.Object.TriggerStateChange(Presence, "auto");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);
        HaMock.Object.TriggerStateChange(Presence, "away");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);
        HaMock.Object.TriggerStateChange(Presence, "unavailable");
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);

        Assert.Equal("Away", _helper);
    }
}
