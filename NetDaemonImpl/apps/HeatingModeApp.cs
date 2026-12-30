using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Subjects;

namespace NetDaemonImpl.apps;

/// <summary>
/// Keeps the dropdown Heating mode (owner's names) and tado's own schedule type of the Keuken zone in step.
/// Choosing a name sets tado's schedule type; a change made in the tado app sets the dropdown.
/// The dropdown also has Away (tado's away mode for the whole home) and fixed temperatures (a manual temperature without end).
/// They stay until something else is chosen, also over a restart; choosing a schedule ends them.
/// At start tado is leading for the schedules: the dropdown follows tado, tado is never changed by a restart.
/// It also keeps tado's next schedule sensors (shown on the house state picture) filled. They only update when
/// the weekly plans are fetched, which costs tado API calls, so that happens only when the plan may have moved on:
/// one minute after the next switch point, after a setpoint or schedule type change, and at start when they are unknown.
/// Requests within a minute of each other give one fetch.
/// </summary>
[NetDaemonApp]
public class HeatingModeApp : MyNetDaemonBaseApp
{
    /// <summary>Owner's name per tado schedule type (one_day = Mon-Sun, three_day = Mon-Fri, Sat, Sun, seven_day = each day).</summary>
    public static readonly IReadOnlyDictionary<string, string> TadoTypes = new Dictionary<string, string>
    {
        ["Vakantie"] = "one_day",
        ["Kids week"] = "three_day",
        ["Kantoor week"] = "seven_day",
    };

    /// <summary>The option for tado's away mode.</summary>
    public const string Away = "Away";

    /// <summary>The Dutch name of an option for notifications and the picture. The other options are the owner's own names.</summary>
    public static string DisplayName(string option) => option == Away ? "Afwezig" : option;

    /// <summary>Options with a fixed temperature.</summary>
    public static readonly IReadOnlyDictionary<string, double> Temperatures = new Dictionary<string, double>
    {
        ["17°"] = 17,
        ["18°"] = 18,
    };

    private const string PresenceAway = "away";
    private const string PresenceHome = "home";
    private const string PresenceAuto = "auto";
    private const string ZoneOnSchedule = "schedule";
    private static readonly TimeSpan PresenceSettleTime = TimeSpan.FromMinutes(1);

    /// <summary>Longest wait for tado to report that the temperature ended, before Away starts anyway.</summary>
    public static readonly TimeSpan ResumeTimeout = TimeSpan.FromMinutes(5);

    /// <summary>The option that is active now, to know what must end when another one is chosen.</summary>
    private string _current;
    private readonly SelectEntity _presence;
    private readonly SelectEntity _tadoMode;
    private readonly SelectSetting _setting = Settings.Heating.Mode;
    private readonly Subject<Unit> _fetchPlans = new();
    private readonly SerialDisposable _afterSwitchPoint = new();

    /// <summary>Set while Away waits for the end of a temperature.</summary>
    private readonly SerialDisposable _awayAfterResume = new();

    public HeatingModeApp(IHaContext haContext, IScheduler scheduler, ILogger<HeatingModeApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        _tadoMode = _entities.Select.KeukenScheduleMode;
        _presence = _entities.Select.TadoHomePresenceMode;
        _current = _settingsProvider.Get(_setting);

        SubscribeToSetting(_setting, Choose);
        _disposables.Add(_tadoMode.StateChanges().Subscribe(x => ScheduleTypeChanged(x.Old?.State, x.New?.State)));
        _disposables.Add(_presence.StateChanges().Throttle(PresenceSettleTime, _scheduler).Subscribe(_ => FollowPresence()));
        if (TadoTypes.ContainsKey(_current))
        {
            FollowTado(_tadoMode.State);
        }

        _disposables.Add(_afterSwitchPoint);
        _disposables.Add(_awayAfterResume);
        _disposables.Add(_fetchPlans.Throttle(TimeSpan.FromMinutes(1), _scheduler).Subscribe(_ => FetchPlans()));
        _disposables.Add(_tadoMode.StateChanges().Subscribe(_ => _fetchPlans.OnNext(Unit.Default)));
        _disposables.Add(_entities.Climate.TadoSmartThermostatRu3248113920.StateAllChanges()
            .Where(x => x.New?.Attributes?.Temperature != x.Old?.Attributes?.Temperature)
            .Subscribe(_ => _fetchPlans.OnNext(Unit.Default)));
        var nextChange = _entities.Sensor.KeukenNextScheduleChange;
        _disposables.Add(nextChange.StateChanges().Subscribe(x => FetchAfterSwitchPoint(x.New?.State)));
        if (!FetchAfterSwitchPoint(nextChange.State))
        {
            _fetchPlans.OnNext(Unit.Default);
        }
    }

    /// <summary>Plan a fetch one minute after the next switch point. False when that time is unknown or past.</summary>
    private bool FetchAfterSwitchPoint(string? state)
    {
        _afterSwitchPoint.Disposable = null;
        if (!DateTimeOffset.TryParse(state, CultureInfo.InvariantCulture, DateTimeStyles.None, out var switchPoint)
            || switchPoint <= _scheduler.Now)
        {
            return false;
        }
        _afterSwitchPoint.Disposable = _scheduler.Schedule(switchPoint.AddMinutes(1), () => _fetchPlans.OnNext(Unit.Default));
        return true;
    }

    private void FetchPlans()
    {
        _logger.LogInformation("Tado: fetch weekly plans");
        _entities.Button.TadoHomeRefreshAllZonePlans.Press();
    }

    /// <summary>The owner's name of the schedule type tado has now, also while Away or a temperature is active. Null when unknown.</summary>
    public static string? ScheduleName(string? tadoType) => TadoTypes.FirstOrDefault(x => x.Value == tadoType).Key;

    /// <summary>An option chosen in the dropdown: end what was active, then start the new one. What tado already has is not sent again.</summary>
    private void Choose(string name)
    {
        var previous = _current;
        if (name == previous)
        {
            return;
        }
        _current = name;
        _awayAfterResume.Disposable = null;
        _logger.LogInformation("Tado: {Previous} -> {Name}", previous, name);

        var hasTemperature = Temperatures.TryGetValue(name, out var temperature);
        TadoTypes.TryGetValue(name, out var tadoType);
        var switchType = tadoType is not null && _tadoMode.State != tadoType;

        if (previous == Away && _presence.State == PresenceAway)
        {
            _presence.SelectOption(PresenceHome);
        }
        // A new temperature replaces the old one, and another schedule type ends it
        var resume = Temperatures.ContainsKey(previous) && !hasTemperature && !switchType;
        if (resume)
        {
            _entities.Button.KeukenResumeSchedule.Press();
        }

        if (switchType)
        {
            _tadoMode.SelectOption(tadoType!);
        }
        else if (hasTemperature)
        {
            _services.TadoHijack.SetMode(new TadoHijackSetModeParameters
            {
                EntityId = _entities.Climate.TadoHomeRu3248113920LocalClimate.EntityId,
                HvacMode = "heat",
                Overlay = "manual",
                Temperature = temperature,
                RefreshAfter = true,
            });
        }
        else if (name == Away && resume)
        {
            StartAwayAfterResume();
        }
        else if (name == Away)
        {
            StartAway();
        }
    }

    /// <summary>
    /// Sent together with the end of the temperature, tado keeps the temperature while Away. So wait until tado reports
    /// that the zone is back on its schedule. Only a change counts: the sensor is slow and can still show an old value.
    /// </summary>
    private void StartAwayAfterResume()
    {
        _awayAfterResume.Disposable = _entities.Sensor.KeukenZoneMode.StateChanges()
            .Where(x => x.New?.State == ZoneOnSchedule)
            .Select(_ => Unit.Default)
            .Merge(Observable.Timer(ResumeTimeout, _scheduler).Select(_ => Unit.Default))
            .Take(1)
            .Subscribe(_ =>
            {
                _awayAfterResume.Disposable = null;
                StartAway();
            });
    }

    private void StartAway()
    {
        if (_presence.State != PresenceAway)
        {
            _presence.SelectOption(PresenceAway);
        }
    }

    /// <summary>
    /// The schedule type changed in tado. While Away it only changes what comes after. A temperature ends in tado,
    /// so the dropdown follows, but not when the state only comes back after unavailable.
    /// </summary>
    private void ScheduleTypeChanged(string? from, string? to)
    {
        if (_current == Away || (Temperatures.ContainsKey(_current) && ScheduleName(from) is null))
        {
            return;
        }
        FollowTado(to);
    }

    /// <summary>
    /// Away turned on or off in the tado app, or a command that failed: the dropdown follows. Only once the state is stable,
    /// because it can be wrong for a moment while the integration starts.
    /// </summary>
    private void FollowPresence()
    {
        if (_awayAfterResume.Disposable is not null)
        {
            // Away was chosen and still has to start
            return;
        }
        if (_presence.State == PresenceAway && _current != Away)
        {
            SetDropdown(Away);
        }
        else if (_presence.State is PresenceHome or PresenceAuto && _current == Away)
        {
            FollowTado(_tadoMode.State);
        }
    }

    /// <summary>Tado's schedule type changed (or is read at start): show its name in the dropdown, unless it already does.</summary>
    private void FollowTado(string? tadoType)
    {
        var name = ScheduleName(tadoType);
        if (name is null || _settingsProvider.Get(_setting) == name)
        {
            return;
        }
        SetDropdown(name);
    }

    private void SetDropdown(string name) =>
        _services.InputSelect.SelectOption(ServiceTarget.FromEntity(_setting.EntityId), name);
}
