using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Reactive.Disposables;

namespace NetDaemonImpl.apps;

/// <summary>
/// Makes the house look lived in while the house state is Holiday: between start time and bedtime a radio plays now and
/// then, and while it is night also lights go on and off.
/// Every minute it compares what must be on with what is on, so it goes on by itself after a restart.
/// While the alarm uses the lights (arming, triggering, triggered) nothing is changed.
/// The lights, times and other values in this public version are examples.
/// </summary>
[NetDaemonApp]
public class PresenceSimulationApp : MyNetDaemonBaseApp
{
    /// <summary>Time to leave: the lights of the house state and the flash of the alarm come first.</summary>
    internal static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);

    private static readonly RadioStation Station = new("Example", "https://example.com/radio.mp3");

    private readonly ILightControl lightControl;
    private readonly Random random;
    private readonly SerialDisposable timer = new();

    private readonly MediaPlayerEntity player;
    private readonly Part longLight;
    private readonly Part shortLight;
    private readonly Part radio;

    private DateTime day;
    private DateTime plannedEnd;
    private DateTime windowStart;
    private DateTime windowEnd;

    public PresenceSimulationApp(IHaContext haContext, IScheduler scheduler, ILogger<PresenceSimulationApp> logger, ISettingsProvider settingsProvider,
        ILightControl lightControl, Random random)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.lightControl = lightControl;
        this.random = random;

        var light1 = new LightEntity(haContext, "light.example_1");
        var light2 = new LightEntity(haContext, "light.example_2");
        player = new MediaPlayerEntity(haContext, "media_player.example");

        longLight = new Part("Long light",
            FirstWait: () => Minutes(0, _settingsProvider.Get(Settings.HolidaySimulation.RandomTimeShift)),
            Wait: () => TimeSpan.Zero,
            // On until bedtime
            Length: () => TimeSpan.FromDays(1),
            Switch: on => SwitchLight(light1, on));
        shortLight = new Part("Short light",
            FirstWait: () => Minutes(0, 60),
            Wait: () => Minutes(30, 90),
            Length: () => Minutes(10, 30),
            Switch: on => SwitchLight(light2, on));
        radio = new Part("Radio",
            FirstWait: () => Minutes(0, _settingsProvider.Get(Settings.HolidayRadio.StartsAboutEvery)),
            Wait: RadioPause,
            Length: () => TimeSpan.FromMinutes(_settingsProvider.Get(Settings.HolidayRadio.PlaysFor)),
            Switch: SwitchRadio);

        _disposables.Add(timer);
        _entities.InputText.Housestate.StateChanges().Subscribe(x => HouseStateChanged(x.New?.State));
        HouseStateChanged(_entities.InputText.Housestate.State);
    }

    private void HouseStateChanged(string? state)
    {
        if (state == nameof(HouseStateEnum.Holiday))
        {
            _logger.LogInformation("Holiday: simulation starts");
            Forget();
            timer.Disposable = _scheduler.Schedule(StartDelay, Run);
        }
        else if (state is not (null or "unavailable" or "unknown"))
        {
            // The new house state sets the lights itself
            timer.Disposable = null;
            if (radio.On == true)
            {
                SwitchRadio(false);
            }
            Forget();
        }
    }

    private void Forget()
    {
        foreach (var part in new[] { longLight, shortLight, radio })
        {
            part.On = null;
            part.Next = null;
        }
    }

    private void Run()
    {
        timer.Disposable = _scheduler.Schedule(Tick, Run);
        try
        {
            Update();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Holiday: error while updating the simulation");
        }
    }

    private void Update()
    {
        if (Helper.GetAlarmState(_settingsProvider) is AlarmStateEnum.Arming or AlarmStateEnum.Triggering or AlarmStateEnum.Triggered)
        {
            return;
        }
        var now = _scheduler.Now.LocalDateTime;
        PlanDay(now);
        var active = _settingsProvider.Get(Settings.HolidaySimulation.SimulateSomeoneHome) && now >= windowStart && now < windowEnd;
        var dark = active && Helper.GetDayNightState(_entities) == DayNightEnum.Night;

        Update(longLight, dark, now);
        Update(shortLight, dark, now);
        Update(radio, active && _settingsProvider.Get(Settings.HolidayRadio.PlayRadio), now);
    }

    /// <summary>New random times once a day. A bedtime after midnight belongs to the day before.</summary>
    private void PlanDay(DateTime now)
    {
        var start = _settingsProvider.Get(Settings.HolidaySimulation.EarliestStart);
        var bedtime = _settingsProvider.Get(Settings.HolidaySimulation.Bedtime);
        var startToday = now.Date + start.ToTimeSpan();
        var today = now >= startToday ? startToday : startToday.AddDays(-1);
        var end = today.Date + bedtime.ToTimeSpan();
        if (end <= today)
        {
            end = end.AddDays(1);
        }
        if (today == day && end == plannedEnd)
        {
            return;
        }
        day = today;
        plannedEnd = end;
        var variation = _settingsProvider.Get(Settings.HolidaySimulation.RandomTimeShift);
        windowStart = today + Minutes(0, variation);
        windowEnd = end + Minutes(-variation, variation);
        _logger.LogInformation("Holiday: simulation from {Start} to {End}", windowStart, windowEnd);
    }

    private void Update(Part part, bool allowed, DateTime now)
    {
        if (!allowed)
        {
            part.Next = null;
            Set(part, false);
            return;
        }
        if (part.Next is null)
        {
            // The first time it is allowed. After a restart the part may still be on: start from off
            Set(part, false);
            part.Next = now + part.FirstWait();
        }
        if (now < part.Next)
        {
            return;
        }
        var on = part.On != true;
        Set(part, on);
        part.Next = now + (on ? part.Length() : part.Wait());
    }

    private void Set(Part part, bool on)
    {
        if (part.On == on)
        {
            return;
        }
        _logger.LogInformation("Holiday: {Part} {State}", part.Name, on ? "on" : "off");
        part.On = on;
        part.Switch(on);
    }

    private void SwitchLight(LightEntity light, bool on) =>
        lightControl.SetLight(light, on ? _settingsProvider.Get(Settings.HolidayLights.Brightness) : 0);

    private void SwitchRadio(bool on)
    {
        if (!on)
        {
            player.MediaStop();
            return;
        }
        player.VolumeSet(_settingsProvider.Get(Settings.HolidayRadio.Volume) / 100);
        player.PlayRadio(Station);
    }

    /// <summary>The rest of the interval after the radio stopped, a quarter of the interval shorter or longer.</summary>
    private TimeSpan RadioPause()
    {
        var interval = _settingsProvider.Get(Settings.HolidayRadio.StartsAboutEvery);
        var pause = Minutes(interval * 0.75, interval * 1.25) - TimeSpan.FromMinutes(_settingsProvider.Get(Settings.HolidayRadio.PlaysFor));
        return pause > Tick ? pause : Tick;
    }

    private TimeSpan Minutes(double from, double to) => TimeSpan.FromMinutes(from + random.NextDouble() * (to - from));

    /// <summary>One thing that goes on and off. On is null when it is not known yet, Next is the time of the next change.</summary>
    private sealed record Part(string Name, Func<TimeSpan> FirstWait, Func<TimeSpan> Wait, Func<TimeSpan> Length, Action<bool> Switch)
    {
        public bool? On { get; set; }
        public DateTime? Next { get; set; }
    }
}
