using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Reactive.Disposables;

namespace NetDaemonImpl.apps;

/// <summary>
/// Charges the mobility scooter with the garage plug: every few days, from the start time for the duration.
/// All times are settings (Settings.Scootmobiel) and a change works at once.
/// The plug is only switched when charging starts or ends, so using it by hand is possible. After a restart, and when
/// the plug comes back online, it follows the schedule again: on while it should charge, off otherwise.
/// </summary>
[NetDaemonApp]
public class ScootmobielApp : MyNetDaemonBaseApp
{
    /// <summary>A charging day; the interval counts from here in real days, so the length of a month does not matter.</summary>
    private static readonly DateOnly FirstDay = new(2026, 1, 1);

    private readonly SwitchEntity plug;
    private readonly SerialDisposable timer = new();
    private bool charging;

    public ScootmobielApp(IHaContext haContext, IScheduler scheduler, ILogger<ScootmobielApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        plug = _entities.Switch.PlugGarage;
        _disposables.Add(timer);

        SubscribeToSetting(Settings.Scootmobiel.ChargeOnSchedule, _ => Update());
        SubscribeToSetting(Settings.Scootmobiel.StartTime, _ => Update());
        SubscribeToSetting(Settings.Scootmobiel.ChargingTime, _ => Update());
        SubscribeToSetting(Settings.Scootmobiel.ChargeEvery, _ => Update());

        charging = Plan();
        FollowSchedule();
        plug.StateChanges()
            .Where(x => x.Old?.State is not ("on" or "off") && x.New?.State is "on" or "off")
            .Subscribe(_ => FollowSchedule());
    }

    private void Update()
    {
        var before = charging;
        charging = Plan();
        if (charging != before)
        {
            FollowSchedule();
        }
    }

    private void FollowSchedule()
    {
        if (plug.State == (charging ? "on" : "off"))
        {
            return;
        }
        _logger.LogInformation("Scootmobiel: plug {State}", charging ? "on" : "off");
        if (charging)
        {
            plug.TurnOn();
        }
        else
        {
            plug.TurnOff();
        }
    }

    /// <summary>Sets the timer for the next start or end. Returns whether it should charge now.</summary>
    private bool Plan()
    {
        timer.Disposable = null;
        if (!_settingsProvider.Get(Settings.Scootmobiel.ChargeOnSchedule))
        {
            return false;
        }
        var now = _scheduler.Now;
        var duration = TimeSpan.FromMinutes(_settingsProvider.Get(Settings.Scootmobiel.ChargingTime));
        // Yesterday: the end can be after midnight
        var day = DateOnly.FromDateTime(now.LocalDateTime).AddDays(-1);
        while (!IsChargingDay(day) || Start(day) + duration <= now)
        {
            day = day.AddDays(1);
        }
        var start = Start(day);
        var active = start <= now;
        timer.Disposable = _scheduler.Schedule((active ? start + duration : start) - now, Update);
        return active;
    }

    private bool IsChargingDay(DateOnly day) =>
        (day.DayNumber - FirstDay.DayNumber) % (int)_settingsProvider.Get(Settings.Scootmobiel.ChargeEvery) == 0;

    private DateTimeOffset Start(DateOnly day) => new(day.ToDateTime(_settingsProvider.Get(Settings.Scootmobiel.StartTime), DateTimeKind.Local));
}
