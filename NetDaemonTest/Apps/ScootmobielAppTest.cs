using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

/// <summary>1 January 2026 is a charging day.</summary>
public class ScootmobielAppTest : TestBase
{
    private const string Plug = "switch.plug_garage";

    private readonly List<(DateTime Time, bool On)> _calls = [];
    private readonly Subject<bool> _enabledChanges = new();
    private readonly Subject<TimeOnly> _startChanges = new();
    private readonly Subject<double> _durationChanges = new();
    private readonly Subject<double> _intervalChanges = new();
    private bool _enabled = true;
    private TimeOnly _start = new(22, 0);
    private double _duration = 60;
    private double _interval = 2;

    private static DateTime At(int day, int hour, int minute = 0, int month = 1) => new(2026, month, day, hour, minute, 0, DateTimeKind.Local);

    private void GoTo(DateTime time) => Scheduler.AdvanceTo(new DateTimeOffset(time).UtcTicks);

    private ScootmobielApp Start(DateTime time, string plug = "off")
    {
        ResetAllMocks();
        GoTo(time);
        HaMock.Object.TriggerStateChange(Plug, plug);
        SettingsProviderMock.Setup(x => x.Get(Settings.Scootmobiel.ChargeOnSchedule)).Returns(() => _enabled);
        SettingsProviderMock.Setup(x => x.Get(Settings.Scootmobiel.StartTime)).Returns(() => _start);
        SettingsProviderMock.Setup(x => x.Get(Settings.Scootmobiel.ChargingTime)).Returns(() => _duration);
        SettingsProviderMock.Setup(x => x.Get(Settings.Scootmobiel.ChargeEvery)).Returns(() => _interval);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Scootmobiel.ChargeOnSchedule)).Returns(_enabledChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Scootmobiel.StartTime)).Returns(_startChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Scootmobiel.ChargingTime)).Returns(_durationChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Scootmobiel.ChargeEvery)).Returns(_intervalChanges);
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, service, target, _) =>
            {
                Assert.Equal(Plug, target!.EntityIds!.Single());
                var on = service == "turn_on";
                _calls.Add((Scheduler.Now.LocalDateTime, on));
                HaMock.Object.TriggerStateChange(Plug, on ? "on" : "off");
            });
        return Context.GetApp<ScootmobielApp>();
    }

    [Fact]
    public void Defaults_EveryOtherDay_From22To23()
    {
        Start(At(1, 14));

        GoTo(At(4, 12));

        Assert.Equal([(At(1, 22), true), (At(1, 23), false), (At(3, 22), true), (At(3, 23), false)], _calls);
    }

    [Fact]
    public void EndOfMonthWith31Days_StillEveryOtherDay()
    {
        Start(At(30, 12));

        GoTo(At(3, 12, month: 2));

        Assert.Equal([At(31, 22), At(2, 22, month: 2)], _calls.Where(x => x.On).Select(x => x.Time));
    }

    [Fact]
    public void Interval3_EveryThirdDay()
    {
        _interval = 3;
        Start(At(1, 14));

        GoTo(At(8, 12));

        Assert.Equal([At(1, 22), At(4, 22), At(7, 22)], _calls.Where(x => x.On).Select(x => x.Time));
    }

    [Theory]
    [InlineData(1, 22, 30, "off", true)]
    [InlineData(1, 22, 0, "off", true)]
    [InlineData(1, 22, 30, "unavailable", true)]
    [InlineData(1, 22, 30, "on", null)]
    [InlineData(1, 23, 0, "on", false)]
    [InlineData(2, 22, 30, "on", false)]
    [InlineData(1, 21, 0, "off", null)]
    public void Restart_PlugFollowsSchedule(int day, int hour, int minute, string plug, bool? switched)
    {
        Start(At(day, hour, minute), plug);

        Assert.Equal(switched is null ? [] : [switched.Value], _calls.Select(x => x.On));
    }

    [Fact]
    public void RestartWhileCharging_StopsAtTheNormalEnd()
    {
        Start(At(1, 22, 30));

        GoTo(At(2, 12));

        Assert.Equal([(At(1, 22, 30), true), (At(1, 23), false)], _calls);
    }

    [Fact]
    public void EndAfterMidnight_RestartAfterMidnight_ChargesUntilTheEnd()
    {
        _start = new TimeOnly(23, 0);
        _duration = 120;
        Start(At(2, 0, 30));

        GoTo(At(2, 12));

        Assert.Equal([(At(2, 0, 30), true), (At(2, 1), false)], _calls);
    }

    [Fact]
    public void TurnedOff_WhileCharging_PlugOffAtOnce_AndNoMoreCharging()
    {
        Start(At(1, 14));
        GoTo(At(1, 22, 10));

        _enabled = false;
        _enabledChanges.OnNext(false);
        GoTo(At(6, 12));

        Assert.Equal([(At(1, 22), true), (At(1, 22, 10), false)], _calls);
    }

    [Fact]
    public void TurnedOn_InChargingTime_StartsAtOnce()
    {
        _enabled = false;
        Start(At(1, 22, 20));
        Assert.Empty(_calls);

        _enabled = true;
        _enabledChanges.OnNext(true);
        GoTo(At(2, 12));

        Assert.Equal([(At(1, 22, 20), true), (At(1, 23), false)], _calls);
    }

    [Fact]
    public void SettingsChanged_NewTimesWorkAtOnce()
    {
        Start(At(1, 14));

        _start = new TimeOnly(20, 0);
        _startChanges.OnNext(_start);
        GoTo(At(1, 20, 30));
        _duration = 90;
        _durationChanges.OnNext(_duration);
        GoTo(At(2, 12));
        _interval = 1;
        _intervalChanges.OnNext(_interval);
        GoTo(At(2, 20, 1));

        Assert.Equal([(At(1, 20), true), (At(1, 21, 30), false), (At(2, 20), true)], _calls);
    }

    [Fact]
    public void SwitchedByHand_StaysUntilTheScheduleSwitches()
    {
        Start(At(2, 12));

        HaMock.Object.TriggerStateChange(Plug, "on");
        _duration = 30;
        _durationChanges.OnNext(_duration);
        GoTo(At(3, 21));
        Assert.Empty(_calls);

        // Already on at the start, off at the end
        GoTo(At(3, 23));
        Assert.Equal([(At(3, 22, 30), false)], _calls);
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("unknown")]
    public void PlugBackOnline_FollowsSchedule(string offline)
    {
        // Offline at the end of charging: the off command is lost
        Start(At(1, 22, 30));
        HaMock.Object.TriggerStateChange(Plug, offline);
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        GoTo(At(1, 23, 30));
        HaMock.Invocations.Clear();

        HaMock.Object.TriggerStateChange(Plug, "on");

        HaMock.VerifyServiceCalled(Entities.Switch.PlugGarage, "switch", "turn_off");
    }

    [Fact]
    public void Unloaded_NoMoreSwitching()
    {
        var app = Start(At(1, 14));

        app.Dispose();
        GoTo(At(2, 12));

        Assert.Empty(_calls);
    }
}
