using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Subjects;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

/// <summary>Every test starts in the evening of Thursday 1 January 2026, unless it says otherwise.</summary>
public class VacuumAppTest : TestBase
{
    private const string Vacuum = "vacuum.clean_e";
    private const string Error = "sensor.clean_e_error";
    private const string Total = "sensor.clean_e_total_cleanings";
    private const string House = "input_text.housestate";
    private const string LastRun = "input_datetime.vacuum_last_night_run";
    private const string LastMopped = "input_datetime.vacuum_last_mopped";
    private const string NextRun = "input_text.vacuum_next_run";
    private const string LivingRooms = "1,2;1,3;1,5;1,4;1,6";

    private readonly List<(DateTime Time, string Command)> _commands = [];
    private readonly List<(string Title, string Message, NotifyPriorityEnum Priority, NotifyTagEnum? Tag)> _messages = [];
    private readonly Subject<TimeOnly> _startAtHolidayChanges = new();
    private readonly Subject<double> _mopEveryChanges = new();
    private readonly Subject<Unit> _startVacuuming = new();
    private readonly Subject<Unit> _startMopping = new();
    private readonly Subject<Unit> _cleanBadkamer = new();
    private TimeOnly _startAtHoliday = new(3, 0);
    private double _afterSleeping = 15;
    private double _mopEvery = 2;

    private static DateTime At(int day, int hour, int minute = 0, int second = 0) => new(2026, 1, day, hour, minute, second, DateTimeKind.Local);

    private void GoTo(DateTime time) => Scheduler.AdvanceTo(new DateTimeOffset(time).UtcTicks);

    private void Set(string entity, string state, object? attributes = null) => HaMock.Object.TriggerStateChange(entity, state, attributes);

    private string? State(string entity) => HaMock.Object.GetState(entity)?.State;

    private List<(DateTime Time, string Rooms)> Starts => _commands
        .Where(x => x.Command.StartsWith("clean_V2", StringComparison.Ordinal))
        .Select(x => (x.Time, x.Command["clean_V2 ".Length..])).ToList();

    private static string Start(string rooms) => """{"act":"start","content":{"type":"freeClean","value":"ROOMS"}}""".Replace("ROOMS", rooms, StringComparison.Ordinal);

    private bool Mopping => _commands.Last(x => x.Command.StartsWith("setWorkMode", StringComparison.Ordinal)).Command.Contains(":0", StringComparison.Ordinal);

    private VacuumApp StartApp(DateTime? time = null, string house = "Home", string vacuum = "docked", string? lastMopped = null, string? lastRun = null)
    {
        ResetAllMocks();
        GoTo(time ?? At(1, 19));
        Set(House, house);
        Set(Vacuum, vacuum);
        Set(Total, "10");
        Set(Error, "0");
        Set(LastMopped, lastMopped ?? "unknown");
        Set(LastRun, lastRun ?? "unknown");
        foreach (var part in new[] { "clean_e_main_brush", "clean_e_side_brush", "clean_e_filter", "clean_e_unit_care", "clean_e_sewage_box",
            "woonkamer_clean_e_round_mop", "woonkamer_clean_e_dust_bag", "woonkamer_clean_e_water_sink" })
        {
            Set($"sensor.{part}_lifespan", "80");
        }

        SettingsProviderMock.Setup(x => x.Get(Settings.Vacuum.StartAtHoliday)).Returns(() => _startAtHoliday);
        SettingsProviderMock.Setup(x => x.Get(Settings.Vacuum.StartAfterSleeping)).Returns(() => _afterSleeping);
        SettingsProviderMock.Setup(x => x.Get(Settings.Vacuum.MopEvery)).Returns(() => _mopEvery);
        SettingsProviderMock.Setup(x => x.Get(Settings.Vacuum.WarnForPartsBelow)).Returns(10);
        SettingsProviderMock.Setup(x => x.Get(Settings.Vacuum.ReportErrorsAfter)).Returns(30);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Vacuum.StartAtHoliday)).Returns(_startAtHolidayChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Vacuum.StartAfterSleeping)).Returns(new Subject<double>());
        SettingsProviderMock.Setup(x => x.Changes(Settings.Vacuum.MopEvery)).Returns(_mopEveryChanges);
        SettingsProviderMock.Setup(x => x.Presses(Settings.Vacuum.StartVacuuming)).Returns(_startVacuuming);
        SettingsProviderMock.Setup(x => x.Presses(Settings.Vacuum.StartMopping)).Returns(_startMopping);
        SettingsProviderMock.Setup(x => x.Presses(Settings.Vacuum.CleanBadkamer)).Returns(_cleanBadkamer);

        HaMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>(HandleService);
        NotifyMock.Setup(x => x.NotifyGsmKen(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<NotifyTagEnum?>(), null))
            .Callback<string, string, NotifyPriorityEnum, NotifyTagEnum?, List<NotifyActionEnum>?>((title, message, priority, tag, _) =>
                _messages.Add((title, message, priority, tag)));
        NotifyMock.Setup(x => x.Clear(NotifyTagEnum.VacuumError));
        return Context.GetApp<VacuumApp>();
    }

    /// <summary>Sleeping at a quarter to two, so that the run starts at two.</summary>
    private void SleepBeforeTwo(int day)
    {
        GoTo(At(day, 1, 45));
        Set(House, "Home");
        Set(House, "Sleeping");
        GoTo(At(day, 2, 0, 6));
    }

    private void HandleService(string domain, string service, ServiceTarget? target, object? data)
    {
        var entity = target!.EntityIds!.Single();
        var json = JsonSerializer.SerializeToElement(data);
        switch (domain, service)
        {
            case ("vacuum", "send_command"):
                Assert.Equal(Vacuum, entity);
                _commands.Add((Scheduler.Now.LocalDateTime, $"{json.GetProperty("command").GetString()} {json.GetProperty("params").GetRawText()}"));
                break;
            case ("vacuum", "set_fan_speed"):
                _commands.Add((Scheduler.Now.LocalDateTime, $"fan {json.GetProperty("fan_speed").GetString()}"));
                break;
            case ("number", "set_value"):
                Assert.Equal("number.clean_e_water_flow_level", entity);
                _commands.Add((Scheduler.Now.LocalDateTime, $"water {json.GetProperty("value").GetString()}"));
                break;
            case ("input_datetime", "set_datetime"):
                Set(entity, json.GetProperty("date").GetString()!);
                break;
            case ("input_text", "set_value"):
                Set(entity, json.GetProperty("value").GetString()!);
                break;
            case ("input_boolean", "turn_off"):
                Assert.Equal(Settings.Vacuum.SkipNextRun.EntityId, entity);
                SetToggle(Settings.Vacuum.SkipNextRun, false);
                break;
            default:
                Assert.Fail($"Unexpected {domain}.{service}");
                break;
        }
    }

    /// <summary>The robot cleans and reports the end.</summary>
    private void CleanUntil(DateTime end)
    {
        Set(Vacuum, "cleaning");
        GoTo(end);
        Set(Total, (int.Parse(State(Total)!, System.Globalization.CultureInfo.InvariantCulture) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Set(Vacuum, "returning");
        Set(Vacuum, "docked");
        GoTo(end.AddMinutes(3));
    }

    [Fact]
    public void Sleeping_StartsAfterTheDelay_WithAllSettings()
    {
        StartApp();
        GoTo(At(1, 23));

        Set(House, "Sleeping");
        GoTo(At(1, 23, 14, 59));
        Assert.Empty(_commands);
        GoTo(At(1, 23, 20));

        Assert.Equal(
        [
            (At(1, 23, 15), """setWorkMode {"mode":0}"""),
            (At(1, 23, 15), """setCleanCount {"count":2}"""),
            (At(1, 23, 15), """setCustomAreaMode {"sweepMode":2}"""),
            (At(1, 23, 15), "fan max"),
            (At(1, 23, 15), "water 30"),
            (At(1, 23, 15, 5), $"clean_V2 {Start(LivingRooms)}"),
        ], _commands);
        Assert.Equal("2026-01-01", State(LastRun));
    }

    [Theory]
    [InlineData("Home", "Tonight · Vacuum and mop")]
    [InlineData("Away", "No run while Away")]
    public void NotSleeping_NoRunThatNight(string house, string nextRun)
    {
        StartApp(house: house);
        Assert.Equal(nextRun, State(NextRun));

        GoTo(At(3, 12));

        Assert.Empty(_commands);
        Assert.Empty(_messages);
        Assert.Equal("unknown", State(LastRun));
        Assert.Equal(nextRun, State(NextRun));
    }

    [Fact]
    public void NoSleepingBeforeTheMorning_NextRunIsTheNextNight()
    {
        StartApp(lastMopped: "2025-12-31", lastRun: "2025-12-31");

        GoTo(At(2, 6, 59));
        Assert.Equal("Tonight · Vacuum only", State(NextRun));
        GoTo(At(2, 7, 0, 1));

        Assert.Equal("Tonight · Vacuum and mop", State(NextRun));
    }

    [Fact]
    public void Holiday_StartsAtItsOwnTime()
    {
        StartApp(house: "Holiday");

        GoTo(At(2, 2, 59));
        Assert.Empty(_commands);
        GoTo(At(2, 3, 1));

        Assert.Equal([(At(2, 3, 0, 5), Start(LivingRooms))], Starts);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void SleepingLaterThanTheHolidayTime_StillStarts(int hour)
    {
        StartApp();
        GoTo(At(2, hour, 30));

        Set(House, "Sleeping");
        GoTo(At(2, 12));

        Assert.Equal([At(2, hour, 45, 5)], Starts.Select(x => x.Time));
    }

    [Fact]
    public void AfterSleepingRun_NotAgainInTheSameNight()
    {
        StartApp();
        Set(House, "Sleeping");
        GoTo(At(1, 20));
        Set(House, "Home");
        Set(House, "Sleeping");
        GoTo(At(1, 20, 16));
        CleanUntil(At(1, 22));

        GoTo(At(2, 12));

        Assert.Single(Starts);
    }

    [Fact]
    public void SleepingEnded_CancelsTheStart_UntilSleepingAgain()
    {
        StartApp();
        GoTo(At(1, 23));
        Set(House, "Sleeping");
        GoTo(At(1, 23, 10));

        Set(House, "Home");
        GoTo(At(2, 3));
        Assert.Empty(_commands);
        Set(House, "Sleeping");
        GoTo(At(2, 4));

        Assert.Equal([At(2, 3, 15, 5)], Starts.Select(x => x.Time));
    }

    [Theory]
    [InlineData(1, 14)]
    [InlineData(1, 19, 59)]
    [InlineData(2, 7)]
    public void Sleeping_OutsideTheNight_DoesNotStart(int day, int hour, int minute = 0)
    {
        StartApp(At(1, 13));
        GoTo(At(day, hour, minute));

        Set(House, "Sleeping");
        GoTo(At(day, hour, minute).AddHours(3));

        Assert.Empty(_commands);
    }

    [Fact]
    public void Restart_WhileSleeping_PlansAgain()
    {
        StartApp(At(1, 23), house: "Sleeping");

        GoTo(At(1, 23, 16));

        Assert.Single(Starts);
    }

    [Fact]
    public void Restart_AlreadyRunThisNight_DoesNotStart()
    {
        StartApp(At(1, 23), house: "Sleeping", lastRun: "2026-01-01");

        GoTo(At(2, 12));

        Assert.Empty(_commands);
    }

    [Fact]
    public void MopsEveryOtherNight()
    {
        StartApp();
        List<bool> mopped = [];
        for (var day = 2; day <= 5; day++)
        {
            SleepBeforeTwo(day);
            mopped.Add(Mopping);
            CleanUntil(At(day, 4));
        }

        Assert.Equal([true, false, true, false], mopped);
        // Water is only set for mopping
        Assert.Equal(2, _commands.Count(x => x.Command == "water 30"));
        Assert.Equal("2026-01-03", State(LastMopped));
    }

    [Fact]
    public void SkipNextRun_SkipsOneNight_MopsTheNextNight()
    {
        StartApp();
        SetToggle(Settings.Vacuum.SkipNextRun, true);

        SleepBeforeTwo(2);
        GoTo(At(2, 12));
        Assert.Empty(_commands);
        Assert.Empty(_messages);
        Assert.False(SettingsProviderMock.Object.Get(Settings.Vacuum.SkipNextRun));
        Assert.Equal("Tonight · Vacuum and mop", State(NextRun));

        SleepBeforeTwo(3);
        Assert.Equal([At(3, 2, 0, 5)], Starts.Select(x => x.Time));
        Assert.True(Mopping);
    }

    [Fact]
    public void TurnedOff_DoesNotStart()
    {
        StartApp();
        SetToggle(Settings.Vacuum.CleanEveryNight, false);

        SleepBeforeTwo(2);
        GoTo(At(3, 12));

        Assert.Empty(_commands);
        Assert.Equal("Off", State(NextRun));
    }

    [Fact]
    public void StartAtHolidayChanged_WorksAtOnce()
    {
        StartApp(house: "Holiday");

        _startAtHoliday = new TimeOnly(23, 30);
        _startAtHolidayChanges.OnNext(_startAtHoliday);
        GoTo(At(2, 12));

        Assert.Equal([At(1, 23, 30, 5)], Starts.Select(x => x.Time));
    }

    [Theory]
    [InlineData("error", "105", "Zit vast")]
    [InlineData("error", "0", "De robot meldt een fout")]
    [InlineData("unavailable", "0", "Geen verbinding met de robot")]
    [InlineData("paused", "0", "Was al bezig")]
    [InlineData("cleaning", "0", "Was al bezig")]
    public void CannotStart_MessageAndNoSecondTry(string vacuum, string error, string reason)
    {
        StartApp(vacuum: vacuum);
        HaMock.Object._entityStates[Error] = new EntityState { State = error };
        GoTo(At(1, 23));
        Set(House, "Sleeping");

        GoTo(At(2, 12));

        Assert.Empty(_commands);
        Assert.Equal([("Clean-E is niet gestart", reason, NotifyPriorityEnum.low, (NotifyTagEnum?)NotifyTagEnum.Vacuum)], _messages);
    }

    [Fact]
    public void OutsideTheStation_DoesNotStart()
    {
        StartApp();
        Set(Vacuum, "returning");

        _startMopping.OnNext(Unit.Default);

        Assert.Empty(_commands);
        Assert.Equal("De robot staat niet in het station", _messages.Single().Message);
    }

    [Fact]
    public void RobotDoesNotReact_MessageAfter10Minutes_AndNotCountedAsMopped()
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);

        GoTo(At(1, 19, 9));
        Assert.Empty(_messages);
        GoTo(At(1, 19, 11));

        Assert.Equal([("Clean-E is niet gestart", "De robot reageert niet op de start", NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.Vacuum)], _messages);
        Assert.Equal("unknown", State(LastMopped));

        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 12));
        Assert.Equal(2, Starts.Count);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(14)]
    [InlineData(19)]
    public void StartMopping_MovesTheSchedule_ButTheNightRunStays(int hour)
    {
        StartApp(At(5, hour), lastMopped: "2026-01-03", lastRun: "2026-01-04");
        Assert.EndsWith("Vacuum and mop", State(NextRun), StringComparison.Ordinal);

        _startMopping.OnNext(Unit.Default);
        GoTo(At(5, hour, 1));
        Assert.True(Mopping);
        CleanUntil(At(5, hour + 2));
        Assert.Equal("Tonight · Vacuum only", State(NextRun));

        SleepBeforeTwo(6);
        Assert.False(Mopping);
        CleanUntil(At(6, 4));
        SleepBeforeTwo(7);
        Assert.True(Mopping);
        Assert.Equal(3, Starts.Count);
    }

    [Fact]
    public void StartMopping_AfterTheNightRunAlreadyMopped_KeepsTheSchedule()
    {
        StartApp(At(1, 21), house: "Sleeping");
        GoTo(At(1, 21, 16));
        CleanUntil(At(1, 23));

        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 23, 5));
        CleanUntil(At(2, 0, 30));

        Assert.Equal("2026-01-01", State(LastMopped));
    }

    /// <summary>As seen on the robot after Dock during a run: it only pauses the run, the count of cleanings stays the same.</summary>
    [Fact]
    public void Cancelled_NoMessage_AndNotCountedAsMopped()
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(1, 19, 5));
        Set(Vacuum, "returning");
        Set(Vacuum, "docked");
        Set(Vacuum, "paused");
        Set(Vacuum, "docked");
        GoTo(At(2, 1, 44));

        Assert.Empty(_messages);
        Assert.Equal("unknown", State(LastMopped));

        // The night run still mops
        SleepBeforeTwo(2);
        Assert.Equal(2, Starts.Count);
        Assert.True(Mopping);

        // The robot counts the cancelled run at the next start
        Set(Total, "11");
        Set(Vacuum, "cleaning");
        GoTo(At(2, 3));
        Assert.Empty(_messages);
        Assert.Equal("unknown", State(LastMopped));
        CleanUntil(At(2, 4));
        Assert.Single(_messages);
        Assert.Equal("2026-01-01", State(LastMopped));
    }

    /// <summary>As seen on the robot: pressing Dry mop, 40 minutes after docking, counted the cancelled run.</summary>
    [Fact]
    public void Cancelled_CountedLaterInTheStation_IsNotFinished()
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(1, 19, 20));
        Set(Vacuum, "docked");
        GoTo(At(1, 20));

        Set(Total, "11");
        GoTo(At(1, 21));

        Assert.Empty(_messages);
        Assert.Equal("unknown", State(LastMopped));
    }

    /// <summary>The station is in the last room, so the robot can be docked before the count arrives.</summary>
    [Theory]
    [InlineData("cleaning", 1)]
    [InlineData("returning", 1)]
    [InlineData("docked", 1)]
    [InlineData("docked", 9)]
    public void Finished_CountComesEarlyOrLate_IsReported(string vacuum, int minutes)
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(1, 20));
        Set(Vacuum, vacuum);
        GoTo(At(1, 20, minutes));

        Set(Total, "11");
        GoTo(At(1, 20, minutes + 1));
        Set(Vacuum, "docked");
        GoTo(At(1, 20, minutes + 4));

        Assert.Equal("Clean-E is klaar", _messages.Single().Title);
        Assert.Equal("2025-12-31", State(LastMopped));
    }

    /// <summary>As seen on the robot: after a lost connection it stayed idle for 25 minutes, but it was still cleaning.</summary>
    [Theory]
    [InlineData("cleaning")]
    [InlineData("docked")]
    public void IdleAfterALostConnection_IsStillTheSameRun(string before)
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(1, 20));
        Set(Vacuum, before);
        GoTo(At(1, 20, 1));
        Set(Vacuum, "unavailable");
        GoTo(At(1, 20, 4));
        Set(Vacuum, "idle");
        GoTo(At(1, 20, 30));

        Set(Total, "11");
        GoTo(At(1, 20, 33));
        Assert.Empty(_messages);
        Set(Vacuum, "docked");
        GoTo(At(1, 20, 36));

        Assert.Equal("Clean-E is klaar", _messages.Single().Title);
        Assert.Contains("gestofzuigd en gedweild", _messages.Single().Message, StringComparison.Ordinal);
        Assert.Equal("2025-12-31", State(LastMopped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancelled_CountedWhenStartedOutsideNetDaemon_IsNotFinished(bool countFirst)
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        Set(Vacuum, "docked");
        GoTo(At(1, 20));

        if (countFirst)
        {
            Set(Total, "11");
        }
        Set(Vacuum, "cleaning");
        Set(Total, "11");
        GoTo(At(1, 21));

        Assert.Empty(_messages);
        Assert.Equal("unknown", State(LastMopped));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(7, false)]
    public void ContinuesAfterCharging_IsTheSameRun_ButNotMuchLater(int hours, bool sameRun)
    {
        StartApp(At(2, 9), lastRun: "2026-01-01");
        _startMopping.OnNext(Unit.Default);
        GoTo(At(2, 9, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(2, 10));
        Set(Vacuum, "docked");
        GoTo(At(2, 10 + hours));

        CleanUntil(At(2, 18));

        Assert.Equal(sameRun, _messages.Single().Message.Contains("gestofzuigd en gedweild", StringComparison.Ordinal));
        Assert.Equal(sameRun ? "2026-01-01" : "unknown", State(LastMopped));
    }

    [Fact]
    public void StartVacuuming_DoesNotMop_AndDoesNotMoveTheSchedule()
    {
        StartApp(At(1, 14));

        _startVacuuming.OnNext(Unit.Default);
        GoTo(At(1, 14, 1));
        Assert.Equal([(At(1, 14, 0, 5), Start(LivingRooms))], Starts);
        Assert.False(Mopping);
        CleanUntil(At(1, 16));

        Assert.Equal("Tonight · Vacuum and mop", State(NextRun));
    }

    [Fact]
    public void CleanBadkamer_OwnSettings_AndDoesNotCountAsMoppingTheLivingArea()
    {
        StartApp();

        _cleanBadkamer.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");

        Assert.Equal(
        [
            """setWorkMode {"mode":0}""",
            """setCleanCount {"count":2}""",
            """setCustomAreaMode {"sweepMode":1}""",
            "fan max_plus",
            "water 35",
            $"clean_V2 {Start("1,1")}",
        ], _commands.Select(x => x.Command));
        Assert.Equal("unknown", State(LastMopped));
    }

    [Fact]
    public void ButtonDuringARun_AlsoWhileWashingTheMop_IsRefused()
    {
        StartApp();
        _startMopping.OnNext(Unit.Default);
        // Twice in a row, before the robot moves
        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        GoTo(At(1, 19, 30));
        Set(Vacuum, "docked");
        GoTo(At(1, 19, 32));

        _cleanBadkamer.OnNext(Unit.Default);

        Assert.Single(Starts);
        Assert.Equal(["Was al bezig", "Was al bezig"], _messages.Select(x => x.Message));
    }

    [Fact]
    public void RunEndedWithoutReport_CanStartAgain()
    {
        StartApp();
        Set(Vacuum, "cleaning");
        Set(Vacuum, "docked");
        GoTo(At(1, 19, 11));

        _startMopping.OnNext(Unit.Default);
        GoTo(At(1, 19, 12));

        Assert.Single(Starts);
        Assert.Empty(_messages);
    }

    [Fact]
    public void Finished_OneMessage_NotWhileWashingOrCharging()
    {
        StartApp();
        SleepBeforeTwo(2);
        Set(Vacuum, "cleaning");
        GoTo(At(2, 2, 30));
        Set(Vacuum, "docked");
        GoTo(At(2, 2, 32));
        Set(Vacuum, "paused");
        GoTo(At(2, 4));
        Assert.Empty(_messages);
        Set("sensor.clean_e_cleaning_duration", "95.4");
        Set("sensor.clean_e_area_cleaned", "61");
        CleanUntil(At(2, 4, 30));

        Assert.Equal(
            [("Clean-E is klaar", "95 min, 61 m², gestofzuigd en gedweild\nOnderhoud in orde\nGeen meldingen over water", NotifyPriorityEnum.low, (NotifyTagEnum?)NotifyTagEnum.Vacuum)],
            _messages);
    }

    [Fact]
    public void Finished_WithWornPartsAndWaterProblem()
    {
        StartApp();
        _startVacuuming.OnNext(Unit.Default);
        GoTo(At(1, 19, 1));
        Set(Vacuum, "cleaning");
        Set(Error, "302");
        GoTo(At(1, 19, 2));
        Set(Error, "0");
        Set("sensor.clean_e_filter_lifespan", "9.6");
        Set("sensor.clean_e_side_brush_lifespan", "10");
        Set("sensor.woonkamer_clean_e_water_sink_lifespan", "0");
        CleanUntil(At(1, 20));

        Assert.Equal("gestofzuigd\nOnderhoud nodig: Filter 10%, Wasbak van de dweilrol 0%\nHet vuil water is vol", _messages.Last().Message);

        // The next run starts clean
        CleanUntil(At(1, 21));
        Assert.EndsWith("Geen meldingen over water", _messages.Last().Message, StringComparison.Ordinal);
    }

    /// <summary>As seen on the robot: the station starts washing after the return and then finds the tray full.</summary>
    [Fact]
    public void Finished_StationProblemWhileWashingAfterwards_IsInTheReport()
    {
        StartApp();
        Set(Vacuum, "cleaning");
        GoTo(At(1, 20));
        Set(Total, "11");
        Set(Vacuum, "returning");
        GoTo(At(1, 20, 3));
        Assert.Empty(_messages);
        Set(Vacuum, "docked");
        Set(Error, "316");
        Set(Vacuum, "error");
        Set(Vacuum, "paused");
        GoTo(At(1, 20, 6));

        Assert.Equal(["Clean-E", "Clean-E is klaar"], _messages.Select(x => x.Title));
        Assert.EndsWith("Het wasbakje van de dweilrol is vol", _messages[1].Message, StringComparison.Ordinal);

        _startMopping.OnNext(Unit.Default);
        Assert.Equal(("Clean-E is niet gestart", "Het wasbakje van de dweilrol is vol"), (_messages[2].Title, _messages[2].Message));
    }

    [Fact]
    public void Finished_StationNotReached_ReportAfter10Minutes()
    {
        StartApp();
        Set(Vacuum, "cleaning");
        GoTo(At(1, 20));
        Set(Total, "11");
        Set(Vacuum, "returning");

        GoTo(At(1, 20, 9));
        Assert.Empty(_messages);
        GoTo(At(1, 20, 11));

        Assert.Single(_messages);
    }

    [Fact]
    public void StartedOutsideNetDaemon_MessageWithoutTheMode()
    {
        StartApp();

        CleanUntil(At(1, 20));

        Assert.Equal("Onderhoud in orde\nGeen meldingen over water", _messages.Single().Message);
        Assert.Equal("unknown", State(LastMopped));
    }

    [Theory]
    [InlineData("10", 0)]
    [InlineData("11", 1)]
    public void ConnectionBack_MessageOnlyWhenARunFinishedMeanwhile(string total, int messages)
    {
        StartApp();
        Set(Vacuum, "cleaning");
        GoTo(At(1, 19, 30));
        Set(Vacuum, "unavailable");
        Set(Total, "unavailable");
        GoTo(At(1, 20));

        Set(Vacuum, "docked");
        Set(Total, total);
        GoTo(At(1, 21));

        Assert.Equal(messages, _messages.Count);
    }

    [Theory]
    [InlineData("105", "Zit vast")]
    [InlineData("305", "Het vuil water is vol")]
    [InlineData("409", "Fout 409: Unable to clean the camera")]
    public void RobotError_Message_ClearedWhenSolved(string code, string message)
    {
        StartApp();

        Set(Error, code, new { description = "Unable to clean the camera" });
        GoTo(At(1, 19, 0, 29));
        Assert.Empty(_messages);
        GoTo(At(1, 19, 0, 30));

        Assert.Equal([("Clean-E", message, NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.VacuumError)], _messages);
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.VacuumError), Times.Never);
        Set(Error, "0");
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.VacuumError), Times.Once);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("314")]
    [InlineData("315")]
    [InlineData("404")]
    [InlineData("500")]
    [InlineData("20003")]
    [InlineData("unavailable")]
    public void NotARobotProblem_NoMessage(string code)
    {
        StartApp();

        Set(Error, code);
        GoTo(At(1, 19, 5));

        Assert.Empty(_messages);
    }

    [Fact]
    public void ErrorSolvedInTime_NoMessage_AndNotInTheReport()
    {
        StartApp();
        Set(Vacuum, "cleaning");
        Set(Error, "302");
        GoTo(At(1, 19, 0, 29));
        Set(Error, "0");
        GoTo(At(1, 19, 5));
        Assert.Empty(_messages);

        CleanUntil(At(1, 20));

        Assert.EndsWith("Geen meldingen over water", _messages.Single().Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SameErrorAgain_OnlyAfterAnHour_WithoutSoundAtNight()
    {
        StartApp();
        Set(House, "Sleeping");
        Set(Error, "105");
        GoTo(At(1, 19, 1));
        Set(Error, "0");
        GoTo(At(1, 19, 58));
        Set(Error, "105");
        GoTo(At(1, 19, 59));
        Assert.Single(_messages);
        Set(Error, "0");
        GoTo(At(1, 20, 1));

        Set(Error, "105");
        GoTo(At(1, 20, 2));

        Assert.Equal([NotifyPriorityEnum.low, NotifyPriorityEnum.low], _messages.Select(x => x.Priority));
    }

    [Fact]
    public void NextRun_FollowsTheClockAndTheSettings()
    {
        StartApp(lastMopped: "2025-12-31", lastRun: "2025-12-31");
        Assert.Equal("Tonight · Vacuum only", State(NextRun));

        _mopEvery = 1;
        _mopEveryChanges.OnNext(1);
        Assert.Equal("Tonight · Vacuum and mop", State(NextRun));

        GoTo(At(1, 23));
        Set(House, "Sleeping");
        GoTo(At(1, 23, 16));
        Assert.Equal("Tomorrow night · Vacuum and mop", State(NextRun));

        GoTo(At(2, 0, 1));
        Assert.Equal("Tonight · Vacuum and mop", State(NextRun));
    }

    [Fact]
    public void Unloaded_NothingHappens()
    {
        var app = StartApp();

        app.Dispose();
        _startMopping.OnNext(Unit.Default);
        Set(Error, "105");
        GoTo(At(3, 12));

        Assert.Empty(_commands);
        Assert.Empty(_messages);
    }
}
