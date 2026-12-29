using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

/// <summary>Random times are always the middle of their range (MiddleRandom), so with 20 minutes variation the day runs from 10:10 to 22:00.</summary>
public class PresenceSimulationAppTest : TestBase
{
    private const string LongLight = "light.example_1";
    private const string ShortLight = "light.example_2";
    private const string Radio = "radio";

    private readonly List<(DateTime Time, string Name, double Value)> _calls = [];
    private bool _simulation = true;
    private bool _radio = true;
    private string _alarm = "Armed";
    private TimeOnly _bedtime = new(22, 0);

    private DateTime Now => Scheduler.Now.LocalDateTime;

    private static DateTime At(int hour, int minute = 0, int day = 2) => new(2026, 1, day, hour, minute, 0, DateTimeKind.Local);

    private void GoTo(DateTime time) => Scheduler.AdvanceTo(new DateTimeOffset(time).UtcTicks);

    private void Set(string entity, string state) => HaMock.Object.TriggerStateChange(entity, state);

    private PresenceSimulationApp Start(DateTime time, string houseState = "Holiday", string dayNight = "Night")
    {
        ResetAllMocks();
        GoTo(time);
        Set("input_text.housestate", houseState);
        Set("input_select.day_or_night", dayNight);
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns(() => _alarm);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.SimulateSomeoneHome)).Returns(() => _simulation);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.EarliestStart)).Returns(new TimeOnly(10, 0));
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.Bedtime)).Returns(() => _bedtime);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.RandomTimeShift)).Returns(20);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidayLights.Brightness)).Returns(21);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidayRadio.PlayRadio)).Returns(() => _radio);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidayRadio.Volume)).Returns(15);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidayRadio.StartsAboutEvery)).Returns(60);
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidayRadio.PlaysFor)).Returns(20);
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>()))
            .Callback<LightEntity, double?>((l, b) => _calls.Add((Now, l.EntityId, b!.Value))).Returns(true);
        HaMock.Setup(x => x.CallService("media_player", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, service, target, data) =>
            {
                Assert.Equal("media_player.example", target!.EntityIds!.Single());
                switch (service)
                {
                    case "volume_set":
                        Assert.Equal(0.15, ((MediaPlayerVolumeSetParameters)data!).VolumeLevel);
                        break;
                    case "play_media":
                        Assert.Contains("https://example.com/radio.mp3", JsonSerializer.Serialize(data));
                        _calls.Add((Now, Radio, 1));
                        break;
                    case "media_stop":
                        _calls.Add((Now, Radio, 0));
                        break;
                    default:
                        Assert.Fail(service);
                        break;
                }
            });
        return Context.GetApp<PresenceSimulationApp>();
    }

    private List<(DateTime Time, double Value)> Calls(string name) => _calls.Where(x => x.Name == name).Select(x => (x.Time, x.Value)).ToList();

    [Fact]
    public void Evening_LongLightOnUntilBedtime()
    {
        Start(At(18));

        GoTo(At(7, 0, day: 3));

        // First the certain off, then on after half the variation, off at bedtime
        Assert.Equal([(At(18, 2), 0), (At(18, 12), 21), (At(22), 0)], Calls(LongLight));
    }

    [Fact]
    public void Evening_ShortLight_AFewTimes()
    {
        Start(At(18));

        GoTo(At(7, 0, day: 3));

        Assert.Equal([(At(18, 2), 0), (At(18, 32), 21), (At(18, 52), 0), (At(19, 52), 21), (At(20, 12), 0), (At(21, 12), 21), (At(21, 32), 0)], Calls(ShortLight));
    }

    [Fact]
    public void Day_OnlyRadio_EveryInterval()
    {
        Start(At(9), dayNight: "Day");

        GoTo(At(13));

        Assert.DoesNotContain(_calls, x => x.Value > 0 && x.Name != Radio);
        var on = Calls(Radio).Where(x => x.Value == 1).Select(x => x.Time).ToList();
        Assert.True(on.Count >= 2);
        Assert.True(on[0] >= At(10, 10));
        Assert.All(on.Zip(on.Skip(1)), x => Assert.Equal(TimeSpan.FromMinutes(60), x.Second - x.First));
        Assert.All(on.SkipLast(1), x => Assert.Contains((x.AddMinutes(20), 0), Calls(Radio)));
    }

    [Fact]
    public void Night_NothingGoesOn_NextDayStartsAgain()
    {
        Start(At(23, 30));

        GoTo(At(10, 9, day: 3));
        Assert.DoesNotContain(_calls, x => x.Value > 0);
        GoTo(At(11, 0, day: 3));

        Assert.Contains(_calls, x => x.Name == LongLight && x.Value == 21);
        Assert.Contains(_calls, x => x.Name == Radio && x.Value == 1);
    }

    [Fact]
    public void BecomesDay_LightsOff_RadioGoesOn()
    {
        Start(At(18));
        GoTo(At(19));
        Set("input_select.day_or_night", "Day");
        GoTo(At(19, 1));

        Assert.Equal(0, Calls(LongLight)[^1].Value);
        var before = Calls(Radio).Count;
        GoTo(At(21));
        Assert.True(Calls(Radio).Count > before);
    }

    [Fact]
    public void BedtimeAfterMidnight_BelongsToTheEvening()
    {
        _bedtime = new TimeOnly(0, 30);
        Start(At(22));

        GoTo(At(7, 0, day: 3));

        Assert.Equal((At(0, 30, day: 3), 0), Calls(LongLight)[^1]);
    }

    [Theory]
    [InlineData("Home")]
    [InlineData("Away")]
    [InlineData("Sleeping")]
    public void NotHoliday_NothingHappens(string houseState)
    {
        Start(At(18), houseState);

        GoTo(At(22));

        Assert.Empty(_calls);
    }

    [Fact]
    public void HolidayStarts_WaitsForLightsOfTheHouseState()
    {
        Start(At(18), "Home");
        Set("input_text.housestate", "Holiday");

        GoTo(At(18, 1));
        Assert.Empty(_calls);
        GoTo(At(19));

        Assert.Equal(21, Calls(LongLight)[^1].Value);
    }

    [Fact]
    public void HolidayEnds_RadioStops_LightsLeftToTheHouseState()
    {
        Start(At(18));
        while (!Calls(Radio).Any(x => x.Value == 1))
        {
            Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        }
        _calls.Clear();

        Set("input_text.housestate", "Home");
        GoTo(At(23, 30));

        Assert.Equal((Radio, 0), (Assert.Single(_calls).Name, _calls[0].Value));
    }

    [Fact]
    public void HouseStateUnavailableForAMoment_GoesOn()
    {
        Start(At(18));
        GoTo(At(18, 30));

        Set("input_text.housestate", "unavailable");
        Set("input_text.housestate", "Holiday");
        GoTo(At(19, 30));

        Assert.Equal(21, Calls(LongLight)[^1].Value);
    }

    [Theory]
    [InlineData("Arming")]
    [InlineData("Triggering")]
    [InlineData("Triggered")]
    public void AlarmUsesTheLights_NothingChanges(string alarm)
    {
        Start(At(18));
        _alarm = alarm;

        GoTo(At(20));
        Assert.Empty(_calls);

        _alarm = "Armed";
        GoTo(At(20, 30));
        Assert.Equal(21, Calls(LongLight)[^1].Value);
    }

    [Fact]
    public void SimulationOff_EverythingOff()
    {
        Start(At(18));
        GoTo(At(20));
        _simulation = false;
        GoTo(At(20, 1));
        _calls.Clear();

        GoTo(At(23));

        Assert.Empty(_calls);
    }

    [Fact]
    public void RadioOff_LightsStay()
    {
        _radio = false;
        Start(At(18));

        GoTo(At(20));

        Assert.DoesNotContain(Calls(Radio), x => x.Value == 1);
        Assert.Equal(21, Calls(LongLight)[^1].Value);
    }

    [Fact]
    public void ErrorInOneUpdate_NextUpdateRuns()
    {
        Start(At(18));
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.SimulateSomeoneHome)).Throws<InvalidOperationException>();
        GoTo(At(18, 10));
        SettingsProviderMock.Setup(x => x.Get(Settings.HolidaySimulation.SimulateSomeoneHome)).Returns(true);

        GoTo(At(19));

        Assert.Equal(21, Calls(LongLight)[^1].Value);
    }

    [Fact]
    public void Dispose_Stops()
    {
        var app = Start(At(18));

        app.Dispose();
        GoTo(At(23));

        Assert.Empty(_calls);
    }
}
