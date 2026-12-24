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
/// Keeps the dropdown Tado schedule (owner's names) and tado's own schedule type of the Keuken zone in step.
/// Choosing a name sets tado's schedule type; a change made in the tado app sets the dropdown.
/// At start tado is leading: the dropdown follows tado, tado is never changed by a restart.
/// It also keeps tado's next schedule sensors (shown on the house state picture) filled. They only update when
/// the weekly plans are fetched, which costs tado API calls, so that happens only when the plan may have moved on:
/// one minute after the next switch point, after a setpoint or schedule type change, and at start when they are unknown.
/// Requests within a minute of each other give one fetch.
/// </summary>
[NetDaemonApp]
public class TadoApp : MyNetDaemonBaseApp
{
    /// <summary>Owner's name per tado schedule type (one_day = Mon-Sun, three_day = Mon-Fri, Sat, Sun, seven_day = each day).</summary>
    public static readonly IReadOnlyDictionary<string, string> TadoTypes = new Dictionary<string, string>
    {
        ["Vakantie"] = "one_day",
        ["Kids week"] = "three_day",
        ["Kantoor week"] = "seven_day",
    };

    private readonly SelectEntity _tadoMode;
    private readonly SelectSetting _setting = Settings.Heating.TadoSchedule;
    private readonly Subject<Unit> _fetchPlans = new();
    private readonly SerialDisposable _afterSwitchPoint = new();

    public TadoApp(IHaContext haContext, IScheduler scheduler, ILogger<TadoApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        _tadoMode = _entities.Select.KeukenScheduleMode;

        SubscribeToSetting(_setting, ChooseSchedule);
        _disposables.Add(_tadoMode.StateChanges().Subscribe(x => FollowTado(x.New?.State)));
        FollowTado(_tadoMode.State);

        _disposables.Add(_afterSwitchPoint);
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

    /// <summary>A name chosen in the dropdown: set tado to the matching schedule type, unless it already is.</summary>
    private void ChooseSchedule(string name)
    {
        if (!TadoTypes.TryGetValue(name, out var tadoType) || _tadoMode.State == tadoType)
        {
            return;
        }
        _logger.LogInformation("Tado schedule {Name}: Keuken schedule type {Type}", name, tadoType);
        _tadoMode.SelectOption(tadoType);
    }

    /// <summary>Tado's schedule type changed (or is read at start): show its name in the dropdown, unless it already does.</summary>
    private void FollowTado(string? tadoType)
    {
        var name = TadoTypes.FirstOrDefault(x => x.Value == tadoType).Key;
        if (name is null || _settingsProvider.Get(_setting) == name)
        {
            return;
        }
        _services.InputSelect.SelectOption(ServiceTarget.FromEntity(_setting.EntityId), name);
    }
}
