using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Linq;

namespace NetDaemonImpl.apps;

/// <summary>
/// The robot vacuum Clean-E, so that the Ecovacs app is not needed.
/// One run per night through the living area, a while after Sleeping. Every few nights with mopping, the other nights only vacuuming.
/// Without Sleeping, so when somebody is still up or during Away, there is no run that night.
/// During Holiday it runs at the time of a setting.
/// The Badkamer only runs with its button, because its door is closed at night.
/// Every start sends all robot settings, so the settings of an earlier run do not matter.
/// Ken gets a message when a run is finished, also when it was started by hand, and at a robot error.
/// </summary>
[NetDaemonApp]
public class VacuumApp : MyNetDaemonBaseApp
{
    /// <summary>What the robot does in one run. The rooms are cleaned in the given order, with the room ids of the robot map.</summary>
    /// <param name="Mop">Vacuum and mop, otherwise only vacuum.</param>
    /// <param name="MopNight">The night that counts as mopped; null when it does not count.</param>
    private record Plan(int[] Rooms, bool Mop, string FanSpeed, int Water, int Pattern, DateOnly? MopNight);

    private const int PatternDeep = 1;
    private const int PatternQuick = 2;
    private const int CleaningPasses = 2;

    /// <summary>Washal, Inkom, Keuken, Eetkamer, Woonkamer.</summary>
    private static readonly int[] LivingRooms = [2, 3, 5, 4, 6];
    private static readonly int[] Badkamer = [1];

    /// <summary>Sleeping before this time is not the start of the night.</summary>
    private static readonly TimeSpan EarliestNight = TimeSpan.FromHours(20);
    /// <summary>Sleeping from this time in the morning no longer starts the run.</summary>
    private static readonly TimeSpan EndOfNight = TimeSpan.FromHours(7);
    private static readonly TimeSpan SettingsDelay = TimeSpan.FromSeconds(5);
    /// <summary>The robot can wash its mop first.</summary>
    private static readonly TimeSpan StartCheck = TimeSpan.FromMinutes(10);
    /// <summary>A count this soon after the start is for an earlier, cancelled run.</summary>
    private static readonly TimeSpan ShortestRun = TimeSpan.FromSeconds(10);
    /// <summary>In the station the robot first washes its mop: only then the station reports a problem with the water.</summary>
    private static readonly TimeSpan ReportAfterDocking = TimeSpan.FromMinutes(2);
    /// <summary>The report also comes when the robot does not reach the station.</summary>
    private static readonly TimeSpan ReportAfterRun = TimeSpan.FromMinutes(10);
    /// <summary>During a run the robot is also docked, for about two minutes, to wash its mop.</summary>
    private static readonly TimeSpan DockedMeansEnded = TimeSpan.FromMinutes(10);
    /// <summary>Longer in the station than this is not charging in between: the run was cancelled.</summary>
    private static readonly TimeSpan LongestCharging = TimeSpan.FromHours(6);
    private static readonly TimeSpan SameErrorAgain = TimeSpan.FromHours(1);

    private static readonly Dictionary<int, string> ErrorTexts = new()
    {
        [101] = "De batterij is bijna leeg",
        [102] = "Staat niet op de vloer",
        [103] = "Er is iets mis met een wiel",
        [104] = "De valsensoren zijn vuil",
        [105] = "Zit vast",
        [108] = "Er zit iets in de zijborstel",
        [109] = "Er zit iets in de hoofdborstel",
        [110] = "De stofbak ontbreekt",
        [111] = "De bumper zit vast",
        [114] = "De stofbak is vol",
        [301] = "Het schoon water is op",
        [302] = "Het vuil water is vol",
        [303] = "De tank voor schoon water ontbreekt",
        [304] = "De tank voor vuil water ontbreekt",
        [305] = "Het vuil water is vol",
        [306] = "De filter van de wasbak ontbreekt",
        [310] = "Het deksel van het station staat open",
        [311] = "De stofzak moet vervangen worden",
        [312] = "De stofzak is vol",
        [316] = "Het wasbakje van de dweilrol is vol",
        [317] = "Schoon water bijvullen lukt niet",
        [318] = "Het vuil water is vol",
        [319] = "Het reinigingsmiddel is bijna op",
        [322] = "Het schoon water is op of de tank ontbreekt",
        [323] = "Het vuil water is vol of de tank ontbreekt",
        [401] = "Staat scheef",
        [402] = "Staat niet op de vloer",
        [408] = "Zit vast",
        [410] = "Is de weg kwijt",
    };
    private static readonly HashSet<int> WaterErrors = [301, 302, 303, 304, 305, 316, 317, 318, 322, 323];
    /// <summary>404: no connection. 314 and 315: the station always reports that the optional water connection is missing.</summary>
    private static readonly HashSet<int> IgnoredErrors = [404, 314, 315];

    private readonly INotify notify;
    private readonly VacuumEntity vacuum;
    private readonly (string Name, NumericSensorEntity Left)[] parts;
    private readonly SerialDisposable afterSleeping = new();
    private readonly SerialDisposable holidayStart = new();
    private readonly SerialDisposable starting = new();
    private readonly SerialDisposable docked = new();
    private readonly SerialDisposable reporting = new();
    private readonly SerialDisposable error = new();
    private readonly Dictionary<int, DateTimeOffset> reportedErrors = [];
    private readonly HashSet<int> waterErrorsInRun = [];

    /// <summary>Started by this app, but the robot does not clean yet.</summary>
    private Plan? startedPlan;
    private Plan? currentPlan;
    private bool running;
    private DateTimeOffset? runningSince;
    private DateTimeOffset? dockedSince;
    private bool reportPending;
    private double? cleanings;

    public VacuumApp(IHaContext haContext, IScheduler scheduler, ILogger<VacuumApp> logger, ISettingsProvider settingsProvider, INotify notify)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;
        vacuum = _entities.Vacuum.CleanE;
        // Without the cleaning solution: Ken adds it by hand
        parts =
        [
            ("Hoofdborstel", _entities.Sensor.CleanEMainBrushLifespan),
            ("Zijborstel", _entities.Sensor.CleanESideBrushLifespan),
            ("Filter", _entities.Sensor.CleanEFilterLifespan),
            ("Dweilrol", _entities.Sensor.WoonkamerCleanERoundMopLifespan),
            ("Sensoren", _entities.Sensor.CleanEUnitCareLifespan),
            ("Stofzak", _entities.Sensor.WoonkamerCleanEDustBagLifespan),
            ("Vuilwaterbak", _entities.Sensor.CleanESewageBoxLifespan),
            ("Wasbak van de dweilrol", _entities.Sensor.WoonkamerCleanEWaterSinkLifespan),
        ];
        _disposables.Add(afterSleeping);
        _disposables.Add(holidayStart);
        _disposables.Add(starting);
        _disposables.Add(docked);
        _disposables.Add(reporting);
        _disposables.Add(error);

        // During a run, or while charging in between
        running = vacuum.State is "cleaning" or "returning" or "paused";
        cleanings = Number(_entities.Sensor.CleanETotalCleanings.State);

        SubscribeToSetting(Settings.Vacuum.StartAtHoliday, time =>
        {
            holidayStart.Disposable = _scheduler.RunDaily(time.ToTimeSpan(), HolidayRun);
            ShowNextRun();
        }, runNow: true);
        SubscribeToSetting(Settings.Vacuum.StartAfterSleeping, _ => PlanAfterSleeping());
        SubscribeToSetting(Settings.Vacuum.CleanEveryNight, _ => ShowNextRun());
        SubscribeToSetting(Settings.Vacuum.SkipNextRun, _ => ShowNextRun());
        SubscribeToSetting(Settings.Vacuum.MopEvery, _ => ShowNextRun());
        SubscribeToShared(settingsProvider.Presses(Settings.Vacuum.StartVacuuming), _ => TryStart(LivingArea(mop: false, LastNight)));
        SubscribeToShared(settingsProvider.Presses(Settings.Vacuum.StartMopping), _ => TryStart(LivingArea(mop: true, LastNight)));
        SubscribeToShared(settingsProvider.Presses(Settings.Vacuum.CleanBadkamer), _ =>
            TryStart(new Plan(Badkamer, Mop: true, "max_plus", Water: 35, PatternDeep, MopNight: null)));

        SubscribeToShared(_entities.InputText.Housestate.StateChanges(), _ =>
        {
            PlanAfterSleeping();
            ShowNextRun();
        });
        SubscribeToShared(vacuum.StateChanges(), x => HandleState(x.New?.State));
        SubscribeToShared(_entities.Sensor.CleanETotalCleanings.StateChanges(), x => HandleTotalCleanings(x.New?.State));
        SubscribeToShared(_entities.Sensor.CleanEError.StateChanges(), x => HandleError(x.New?.State));
        SubscribeToShared(_entities.InputDatetime.VacuumLastNightRun.StateChanges(), _ => ShowNextRun());
        SubscribeToShared(_entities.InputDatetime.VacuumLastMopped.StateChanges(), _ => ShowNextRun());
        // Tomorrow night becomes tonight
        _disposables.Add(_scheduler.RunDaily(TimeSpan.Zero, ShowNextRun));
        // No run this night
        _disposables.Add(_scheduler.RunDaily(EndOfNight, ShowNextRun));
        PlanAfterSleeping();
    }

    private DateTime Now => TimeZoneInfo.ConvertTime(_scheduler.Now, TimeZoneInfo.Local).DateTime;

    /// <summary>The date on which the night began: until noon it is still the night of yesterday.</summary>
    private DateOnly Night => DateOnly.FromDateTime(Now.AddHours(-12));

    /// <summary>Mopping by hand counts for the night before this day, so the next night only vacuums.</summary>
    private DateOnly LastNight => DateOnly.FromDateTime(Now).AddDays(-1);

    private HouseStateEnum House => Helper.GetHouseState(_entities);

    private bool Sleeping => House == HouseStateEnum.Sleeping;

    private static DateOnly? Date(InputDatetimeEntity entity) =>
        DateOnly.TryParseExact(entity.State, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static void Save(InputDatetimeEntity entity, DateOnly date) =>
        entity.SetDatetime(date: date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    private static Plan LivingArea(bool mop, DateOnly night) => new(LivingRooms, mop, "max", Water: 30, PatternQuick, mop ? night : null);

    private bool MopDue(DateOnly night) =>
        Date(_entities.InputDatetime.VacuumLastMopped) is not { } last
        || night.DayNumber - last.DayNumber >= (int)_settingsProvider.Get(Settings.Vacuum.MopEvery);

    private bool AlreadyRun(DateOnly night) => Date(_entities.InputDatetime.VacuumLastNightRun) is { } last && last >= night;

    /// <summary>From this time the run of this night does not start any more.</summary>
    private DateTime EndOf(DateOnly night)
    {
        if (House != HouseStateEnum.Holiday)
        {
            return night.AddDays(1).ToDateTime(TimeOnly.MinValue) + EndOfNight;
        }
        var time = _settingsProvider.Get(Settings.Vacuum.StartAtHoliday);
        return (time.Hour < 12 ? night.AddDays(1) : night).ToDateTime(time);
    }

    /// <summary>Another house state cancels the start; the run then waits for the next time Sleeping is chosen.</summary>
    private void PlanAfterSleeping()
    {
        afterSleeping.Disposable = null;
        var night = Night;
        if (Sleeping && Now >= night.ToDateTime(TimeOnly.MinValue) + EarliestNight && Now < EndOf(night))
        {
            afterSleeping.Disposable = _scheduler.Schedule(TimeSpan.FromMinutes(_settingsProvider.Get(Settings.Vacuum.StartAfterSleeping)), NightRun);
        }
    }

    private void HolidayRun()
    {
        if (House == HouseStateEnum.Holiday)
        {
            NightRun();
        }
    }

    private void NightRun()
    {
        var night = Night;
        if (!_settingsProvider.Get(Settings.Vacuum.CleanEveryNight) || AlreadyRun(night))
        {
            return;
        }
        // Also when it does not start: the robot is not tried again in the same night
        Save(_entities.InputDatetime.VacuumLastNightRun, night);
        if (_settingsProvider.Get(Settings.Vacuum.SkipNextRun))
        {
            _logger.LogInformation("Vacuum: run of this night skipped");
            _services.InputBoolean.TurnOff(ServiceTarget.FromEntity(Settings.Vacuum.SkipNextRun.EntityId));
            return;
        }
        TryStart(LivingArea(MopDue(night), night));
    }

    private void TryStart(Plan plan)
    {
        var problem = running || startedPlan is not null ? "Was al bezig"
            : vacuum.State is "docked" or "idle" ? null
            : ErrorText(ErrorCode(_entities.Sensor.CleanEError.State)) is { } error ? error
            : vacuum.State == "error" ? "De robot meldt een fout"
            : vacuum.State is "unavailable" or "unknown" or null ? "Geen verbinding met de robot"
            : "De robot staat niet in het station";
        if (problem is not null)
        {
            NotStarted(problem);
            return;
        }

        _logger.LogInformation("Vacuum: start rooms {Rooms}, mop {Mop}", string.Join(",", plan.Rooms), plan.Mop);
        startedPlan = plan;
        vacuum.SendCommand("setWorkMode", new { mode = plan.Mop ? 0 : 1 });
        vacuum.SendCommand("setCleanCount", new { count = CleaningPasses });
        vacuum.SendCommand("setCustomAreaMode", new { sweepMode = plan.Pattern });
        vacuum.SetFanSpeed(plan.FanSpeed);
        if (plan.Mop)
        {
            _entities.Number.CleanEWaterFlowLevel.SetValue(plan.Water.ToString(CultureInfo.InvariantCulture));
        }
        starting.Disposable = _scheduler.Schedule(SettingsDelay, () =>
        {
            vacuum.SendCommand("clean_V2", new
            {
                act = "start",
                content = new { type = "freeClean", value = string.Join(";", plan.Rooms.Select(room => $"1,{room}")) },
            });
            starting.Disposable = _scheduler.Schedule(StartCheck, () =>
            {
                startedPlan = null;
                NotStarted("De robot reageert niet op de start");
            });
        });
    }

    private void NotStarted(string reason)
    {
        _logger.LogWarning("Vacuum: not started, {Reason}", reason);
        notify.NotifyGsmKen("Clean-E is niet gestart", reason, Priority, NotifyTagEnum.Vacuum);
    }

    /// <summary>No sound at night.</summary>
    private NotifyPriorityEnum Priority => Sleeping ? NotifyPriorityEnum.low : NotifyPriorityEnum.high;

    private void HandleState(string? state)
    {
        switch (state)
        {
            case "cleaning":
                docked.Disposable = null;
                Running();
                dockedSince = null;
                break;
            case "docked":
                dockedSince ??= _scheduler.Now;
                docked.Disposable = _scheduler.Schedule(DockedMeansEnded, () => running = false);
                if (reportPending)
                {
                    reporting.Disposable = _scheduler.Schedule(ReportAfterDocking, Report);
                }
                break;
            // Idle is not docked: after a lost connection it can stay idle while the robot still cleans
            case "returning" or "paused" or "error" or "idle":
                docked.Disposable = null;
                break;
        }
    }

    private void Running()
    {
        if (!running)
        {
            running = true;
            runningSince = _scheduler.Now;
        }
        // Otherwise it continues after washing its mop or charging
        if (startedPlan is not null || _scheduler.Now - dockedSince > LongestCharging)
        {
            starting.Disposable = null;
            currentPlan = startedPlan;
            startedPlan = null;
            waterErrorsInRun.Clear();
        }
    }

    /// <summary>
    /// The robot counts a run when it is really finished, not when it only washes its mop or charges in between.
    /// It may come a while after docking, or later when Home Assistant had no connection: the run is then still going.
    /// A cancelled run is counted much later: at the next start, or when the station starts washing or drying.
    /// </summary>
    private void HandleTotalCleanings(string? state)
    {
        if (Number(state) is not { } count)
        {
            return;
        }
        var higher = count > cleanings;
        cleanings = count;
        if (!higher)
        {
            return;
        }
        if (!running)
        {
            _logger.LogInformation("Vacuum: count of a cancelled run ignored");
            currentPlan = null;
        }
        else if (_scheduler.Now - runningSince < ShortestRun)
        {
            _logger.LogInformation("Vacuum: count of a cancelled run ignored at the start of the next one");
        }
        else
        {
            Finished();
        }
    }

    private void Finished()
    {
        running = false;
        // Only now: a cancelled run does not count as mopped.
        // Never back in time: by hand in the evening, after the night run already mopped
        if (currentPlan?.MopNight is { } night && !(Date(_entities.InputDatetime.VacuumLastMopped) >= night))
        {
            Save(_entities.InputDatetime.VacuumLastMopped, night);
        }
        reportPending = true;
        reporting.Disposable = _scheduler.Schedule(vacuum.State is "docked" ? ReportAfterDocking : ReportAfterRun, Report);
    }

    private void Report()
    {
        reportPending = false;
        List<string> result = [];
        if (_entities.Sensor.CleanECleaningDuration.State is { } minutes)
        {
            result.Add($"{minutes:0} min");
        }
        if (_entities.Sensor.CleanEAreaCleaned.State is { } area)
        {
            result.Add($"{area:0} m²");
        }
        // Unknown when the run was not started by this app
        if (currentPlan is not null)
        {
            result.Add(currentPlan.Mop ? "gestofzuigd en gedweild" : "gestofzuigd");
        }
        currentPlan = null;

        var limit = _settingsProvider.Get(Settings.Vacuum.WarnForPartsBelow);
        var worn = parts.Where(x => x.Left.State < limit).Select(x => $"{x.Name} {x.Left.State:0}%").ToList();
        var water = waterErrorsInRun.Select(x => ErrorTexts[x]).Distinct().ToList();
        waterErrorsInRun.Clear();
        string[] lines =
        [
            string.Join(", ", result),
            worn.Count == 0 ? "Onderhoud in orde" : $"Onderhoud nodig: {string.Join(", ", worn)}",
            water.Count == 0 ? "Geen meldingen over water" : string.Join(", ", water),
        ];
        notify.NotifyGsmKen("Clean-E is klaar", string.Join("\n", lines.Where(x => x.Length > 0)), NotifyPriorityEnum.low, NotifyTagEnum.Vacuum);
    }

    private static double? Number(string? state) =>
        double.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static int? ErrorCode(string? state) => (int?)Number(state);

    /// <summary>Null when it is not a problem of the robot or the station: no error, or a message about the connection.</summary>
    private string? ErrorText(int? code)
    {
        if (code is not (> 100 and < 500) || IgnoredErrors.Contains(code.Value))
        {
            return null;
        }
        return ErrorTexts.TryGetValue(code.Value, out var text)
            ? text
            : $"Fout {code}: {_entities.Sensor.CleanEError.Attributes?.Description ?? "onbekend"}";
    }

    private void HandleError(string? state)
    {
        var code = ErrorCode(state);
        if (code is 0 or 100)
        {
            error.Disposable = null;
            notify.Clear(NotifyTagEnum.VacuumError);
            return;
        }
        if (ErrorText(code) is { } text)
        {
            var delay = TimeSpan.FromSeconds(_settingsProvider.Get(Settings.Vacuum.ReportErrorsAfter));
            error.Disposable = _scheduler.Schedule(delay, () => ReportError(code!.Value, text));
        }
    }

    private void ReportError(int code, string text)
    {
        if (WaterErrors.Contains(code))
        {
            waterErrorsInRun.Add(code);
        }
        // The same error can come and go
        if (reportedErrors.TryGetValue(code, out var last) && _scheduler.Now - last < SameErrorAgain)
        {
            return;
        }
        reportedErrors[code] = _scheduler.Now;
        _logger.LogWarning("Vacuum: error {Code}", code);
        notify.NotifyGsmKen("Clean-E", text, Priority, NotifyTagEnum.VacuumError);
    }

    /// <summary>For the dashboard Clean-E.</summary>
    private void ShowNextRun()
    {
        var text = NextRun();
        if (_entities.InputText.VacuumNextRun.State != text)
        {
            _entities.InputText.VacuumNextRun.SetValue(text);
        }
    }

    private string NextRun()
    {
        if (!_settingsProvider.Get(Settings.Vacuum.CleanEveryNight))
        {
            return "Off";
        }
        if (House == HouseStateEnum.Away)
        {
            return "No run while Away";
        }
        var night = Night;
        if (AlreadyRun(night) || Now >= EndOf(night))
        {
            night = night.AddDays(1);
        }
        if (_settingsProvider.Get(Settings.Vacuum.SkipNextRun))
        {
            night = night.AddDays(1);
        }
        var today = DateOnly.FromDateTime(Now);
        var when = night <= today ? "Tonight"
            : night == today.AddDays(1) ? "Tomorrow night"
            : $"{night.DayOfWeek} night";
        return $"{when} · {(MopDue(night) ? "Vacuum and mop" : "Vacuum only")}";
    }
}
