using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using NetDaemonInterface.Observable;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reactive.Disposables;

namespace NetDaemonImpl.apps
{
    /// <summary>
    /// The house alarm, a state machine stored in the setting Alarm state (input_select.alarm_state):
    /// Disarmed -> Arming -> Armed -> Triggering -> Triggered.
    /// - Arming: three beeps, the alarm lights red once, Armed after the arm delay.
    /// - Triggering: a beep per interval and flashing red lights, then Triggered.
    /// - Triggered: siren loud, announcement in the house, phone notifications. The lights keep flashing until Disarmed.
    /// - Disarmed: the lights back as they were and two fast beeps.
    /// All times are settings (Settings.Alarm). After a restart the stored state is kept and its timer starts again.
    /// This public version is not complete: the parts of the house that drive it are left out.
    /// </summary>
    [NetDaemonApp]
    public class AlarmApp : MyNetDaemonBaseApp
    {
        /// <summary>The scene that keeps the alarm lights as they were before they flash.</summary>
        public const string LightsSceneId = "alarm_lights";

        /// <summary>
        /// Arming from a house button: the house state turns the lights off at the same moment,
        /// so the red flash waits a little, otherwise the off command can win.
        /// </summary>
        public static readonly TimeSpan ButtonFlashDelay = TimeSpan.FromSeconds(1);

        private static readonly IReadOnlyCollection<int> Red = [255, 0, 0];

        private enum LightsAfter { Nothing, Restore, TurnOff }

        private readonly INotify notify;
        private readonly IAlarmImageCreator imageCreator;
        private readonly InputSelectEntity stateEntity;
        private readonly LightEntity[] alarmLights;

        private readonly SerialDisposable phaseTimer = new();
        private readonly SerialDisposable sound = new();
        private readonly SerialDisposable flash = new();
        private readonly List<string> ownWrites = [];

        private AlarmStateEnum state;
        private LightsAfter lightsAfter = LightsAfter.Nothing;
        private string reason = "Alarm";
        private string? alarmImage;
        private bool alarmNotificationSent;

        public AlarmApp(IHaContext haContext, IScheduler scheduler, ILogger<AlarmApp> logger, ISettingsProvider settingsProvider,
            IHouseStateEvents houseStateEvents, INotify notify, IAlarmImageCreator imageCreator)
            : base(haContext, scheduler, logger, settingsProvider)
        {
            this.notify = notify;
            this.imageCreator = imageCreator;
            stateEntity = new InputSelectEntity(haContext, Settings.Alarm.State.EntityId);
            alarmLights = [_entities.Light.Inkom, _entities.Light.Eetkamer];
            _disposables.Add(phaseTimer);
            _disposables.Add(sound);
            _disposables.Add(flash);

            state = Helper.GetAlarmState(settingsProvider);
            Resume();

            SubscribeToSetting(Settings.Alarm.State, ChangedInHomeAssistant);
            SubscribeToShared(houseStateEvents.Event.Where(x => x.ArmAlarm), _ => Enter(AlarmStateEnum.Arming, fromButton: true));
            SubscribeToShared(notify.ActionPressed.Where(x => x == NotifyActionEnum.AlarmDisarm), _ => Enter(AlarmStateEnum.Disarmed));
        }

        /// <summary>After a restart: keep the stored state and start its timer again, without beeps for Arming.</summary>
        private void Resume()
        {
            _logger.LogInformation("Alarm starts in state {State}", state);
            switch (state)
            {
                case AlarmStateEnum.Arming:
                    phaseTimer.Disposable = _scheduler.Schedule(Seconds(Settings.Alarm.ArmedAfter), () => Enter(AlarmStateEnum.Armed));
                    break;
                case AlarmStateEnum.Triggering:
                    StartTriggering();
                    break;
                case AlarmStateEnum.Triggered:
                    StartFlashing();
                    break;
            }
        }

        /// <summary>A change of Alarm state in Home Assistant. Echoes of our own writes are skipped.</summary>
        private void ChangedInHomeAssistant(string value)
        {
            if (ownWrites.Remove(value))
            {
                return;
            }
            if (Enum.TryParse<AlarmStateEnum>(value, out var chosen) && chosen != state)
            {
                _logger.LogInformation("Alarm state {State} chosen by hand", chosen);
                Enter(chosen);
            }
        }

        private void Enter(AlarmStateEnum next, bool fromButton = false)
        {
            if (next == state && next != AlarmStateEnum.Arming)
            {
                return;
            }
            _logger.LogInformation("Alarm {From} -> {To}", state, next);
            state = next;
            Store(next);

            switch (next)
            {
                case AlarmStateEnum.Disarmed:
                    Disarm();
                    break;
                case AlarmStateEnum.Arming:
                    StartArming(fromButton);
                    break;
                case AlarmStateEnum.Armed:
                    phaseTimer.Disposable = null;
                    break;
                case AlarmStateEnum.Triggering:
                    StartTriggering();
                    break;
                case AlarmStateEnum.Triggered:
                    StartTriggered();
                    break;
            }
        }

        private void Store(AlarmStateEnum value)
        {
            var text = value.ToString();
            if (stateEntity.State == text)
            {
                return;
            }
            ownWrites.Add(text);
            stateEntity.SelectOption(text);
        }

        private void StartArming(bool fromButton)
        {
            StopFlashing();
            sound.Disposable = Beeps(3, Ms(Settings.AlarmBeeps.PauseAtArming));
            var delay = fromButton ? ButtonFlashDelay : TimeSpan.Zero;
            // A house state turns the lights off anyway: turn them off after the flash, instead of
            // restoring a snapshot that may be taken while that change is still on its way.
            if (fromButton)
            {
                lightsAfter = LightsAfter.TurnOff;
            }
            else
            {
                SaveLights();
            }
            var steps = new CompositeDisposable(_scheduler.Schedule(delay + Ms(Settings.AlarmLights.RedTimeAtArming), () => StopFlashing()));
            if (delay == TimeSpan.Zero)
            {
                RedOn();
            }
            else
            {
                steps.Add(_scheduler.Schedule(delay, RedOn));
            }
            flash.Disposable = steps;
            phaseTimer.Disposable = _scheduler.Schedule(Seconds(Settings.Alarm.ArmedAfter), () => Enter(AlarmStateEnum.Armed));
        }

        /// <summary>Starts Triggering while Armed. The reason is shown in the alarm notification.</summary>
        public void Trigger(string why)
        {
            if (state != AlarmStateEnum.Armed)
            {
                return;
            }
            reason = why;
            Enter(AlarmStateEnum.Triggering);
        }

        private void StartTriggering()
        {
            sound.Disposable = Every(Ms(Settings.AlarmBeeps.BeepAndFlashInterval), () => Beeps(1, TimeSpan.Zero));
            StartFlashing();
            phaseTimer.Disposable = _scheduler.Schedule(Seconds(Settings.Alarm.TriggeringTime), () => Enter(AlarmStateEnum.Triggered));
        }

        private void StartTriggered()
        {
            phaseTimer.Disposable = null;
            sound.Disposable = null;
            if (lightsAfter != LightsAfter.Restore)
            {
                StartFlashing();
            }
            _entities.Select.SireneVolume.SelectOption("HIGH");
            _entities.Select.SireneState.SelectOption("light_voice");
            notify.NotifyHouseAlarm("Alarm geactiveerd!");
            notify.NotifyGsmAlarm();
            SendAlarmNotification();
        }

        private async void SendAlarmNotification()
        {
            var message = $"{reason} om {Clock()}";
            alarmNotificationSent = true;
            try
            {
                alarmImage = await imageCreator.CreateAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No picture for the alarm notification");
                alarmImage = null;
            }
            // Disarmed while the picture was made: Disarm already sent its own notification
            if (state == AlarmStateEnum.Triggered)
            {
                notify.NotifyAlarm("Alarm gaat af!", message, alarmImage);
            }
        }

        private void Disarm()
        {
            phaseTimer.Disposable = null;
            _entities.Select.SireneState.SelectOption("mute");
            StopFlashing();
            sound.Disposable = Beeps(2, Ms(Settings.AlarmBeeps.PauseAtDisarming));
            if (alarmNotificationSent)
            {
                alarmNotificationSent = false;
                notify.NotifyAlarm("Alarm uitgezet", $"{reason}, uitgezet om {Clock()}", alarmImage);
            }
        }

        /// <summary>Beeps on the siren at low volume: on for the beep length, then the pause.</summary>
        private IDisposable Beeps(int count, TimeSpan pause)
        {
            var beep = Ms(Settings.AlarmBeeps.Length);
            _entities.Select.SireneVolume.SelectOption("LOW");
            var steps = new CompositeDisposable();
            for (var i = 0; i < count; i++)
            {
                var start = (beep + pause) * i;
                if (i == 0)
                {
                    _entities.Select.SireneState.SelectOption("light_voice");
                }
                else
                {
                    steps.Add(_scheduler.Schedule(start, () => _entities.Select.SireneState.SelectOption("light_voice")));
                }
                steps.Add(_scheduler.Schedule(start + beep, () => _entities.Select.SireneState.SelectOption("mute")));
            }
            return steps;
        }

        /// <summary>Red for the first half of each beep and flash interval, until stopped. Saves the lights first.</summary>
        private void StartFlashing()
        {
            if (lightsAfter != LightsAfter.Restore)
            {
                SaveLights();
            }
            var interval = Ms(Settings.AlarmBeeps.BeepAndFlashInterval);
            flash.Disposable = Every(interval, () =>
            {
                RedOn();
                return _scheduler.Schedule(interval / 2, RedOff);
            });
        }

        private void StopFlashing()
        {
            flash.Disposable = null;
            var after = lightsAfter;
            lightsAfter = LightsAfter.Nothing;
            switch (after)
            {
                case LightsAfter.Restore:
                    _haContext.CallService("scene", "turn_on", ServiceTarget.FromEntity($"scene.{LightsSceneId}"));
                    break;
                case LightsAfter.TurnOff:
                    RedOff();
                    break;
            }
        }

        private void SaveLights()
        {
            _services.Scene.Create(LightsSceneId, snapshotEntities: alarmLights.Select(l => l.EntityId).ToList());
            lightsAfter = LightsAfter.Restore;
        }

        private long RedBrightness() => (long)(Helper.GetDayNightState(_entities) == DayNightEnum.Night
            ? _settingsProvider.Get(Settings.AlarmLights.RedBrightnessNight)
            : _settingsProvider.Get(Settings.AlarmLights.RedBrightnessDay));

        private void RedOn()
        {
            var brightness = RedBrightness();
            foreach (var light in alarmLights)
            {
                light.TurnOn(rgbColor: Red, brightnessPct: brightness);
            }
        }

        private void RedOff()
        {
            foreach (var light in alarmLights)
            {
                light.TurnOff();
            }
        }

        /// <summary>Runs the action now and then every interval; each run replaces (disposes) what the previous run returned.</summary>
        private IDisposable Every(TimeSpan interval, Func<IDisposable> action)
        {
            var current = new SerialDisposable { Disposable = action() };
            return new CompositeDisposable(current, _scheduler.SchedulePeriodic(interval, () => current.Disposable = action()));
        }

        private TimeSpan Ms(NumberSetting setting) => TimeSpan.FromMilliseconds(_settingsProvider.Get(setting));

        private TimeSpan Seconds(NumberSetting setting) => TimeSpan.FromSeconds(_settingsProvider.Get(setting));

        private string Clock() => TimeZoneInfo.ConvertTime(_scheduler.Now, TimeZoneInfo.Local).ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}
