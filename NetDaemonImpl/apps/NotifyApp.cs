using NetDaemonImpl.Modules;
using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;

namespace NetDaemonImpl.apps;

[NetDaemonApp]
public class NotifyApp : MyNetDaemonBaseApp
{
    private readonly INotify notify;
    private readonly IHouseNotificationImageCreator image;
    private static readonly List<NotifyActionEnum> HouseStateActions = [NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard];
    private IDisposable? beddenAlarmKidsSchedule;

    public NotifyApp(IHaContext haContext, IScheduler scheduler, ILogger<NotifyApp> logger,
        INotify notify, IHouseNotificationImageCreator houseNotificationImageCreator, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;

        // The picture in the house state notification. The order here is the order on the picture.
        image = houseNotificationImageCreator;
        image.Status(Resource.Awake, "Awake", () => Helper.GetHouseState(_entities) == HouseStateEnum.Awake);
        image.Status(Resource.Away, "Away", () => Helper.GetHouseState(_entities) == HouseStateEnum.Away);
        image.Status(Resource.Sleep, "Sleeping", () => Helper.GetHouseState(_entities) == HouseStateEnum.Sleeping);
        image.Status(Resource.Holiday, "Holiday", () => Helper.GetHouseState(_entities) == HouseStateEnum.Holiday);
        image.Status(Resource.Sun, "Day", () => Helper.GetDayNightState(_entities) == DayNightEnum.Day);
        image.Status(Resource.Moon, "Night", () => Helper.GetDayNightState(_entities) == DayNightEnum.Night);
        image.Status(Resource.Alarm, "Alarm on", () => Helper.GetAlarmState(_settingsProvider) != AlarmStateEnum.Disarmed, highlight: true);
        image.Status(Resource.Alarm, "Alarm off", () => Helper.GetAlarmState(_settingsProvider) == AlarmStateEnum.Disarmed);
        var thermostat = _entities.Climate.TadoSmartThermostatRu3248113920;
        image.Value(ImageSide.Left, Resource.TempIndoor, () => Degrees(thermostat.Attributes?.CurrentTemperature));
        image.Value(ImageSide.Left, Resource.TempSetpoint, () => Degrees(thermostat.Attributes?.Temperature),
            () => TadoApp.Temperatures.ContainsKey(Schedule) ? "Fixed" : Schedule, live: true);
        // Tado keeps reporting the next switch point during away and a fixed temperature, but it does not happen then
        image.Value(ImageSide.Left, Resource.TempNext, () => OnSchedule ? Degrees(_entities.Sensor.KeukenNextScheduleTemperature.State) : null,
            () => OnSchedule ? HouseFacts.ScheduleTime(_entities.Sensor.KeukenNextScheduleChange.State, _scheduler.Now) : "No schedule");
        image.Value(ImageSide.Right, Resource.TempVeranda, () => Degrees(_entities.Sensor.MultiBuitenVerandaTemperature.State));
        image.Value(ImageSide.Right, Resource.TempOutside, () => Degrees(_entities.Sensor.MultiBuitenTemperature.State));
        image.Footer(() => $"Lux {_entities.Sensor.SensorLux1.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash} · {_entities.Sensor.SensorLux2.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash}");
        image.Footer(() => HouseFacts.HomelabUpdates(_haContext) is var updates and > 0 ? $"{updates} {(updates == 1 ? "update" : "updates")}" : "");
        image.Footer(() => HouseFacts.OfflineZhaDevices(_haContext) is var offline and > 0 ? $"{offline} ZHA offline" : "");

        SendHouseState("HA startup", NotifyPriorityEnum.high);

        // The Refresh button under the notification: a new picture, silently.
        _disposables.Add(notify.ActionPressed.Where(x => x == NotifyActionEnum.RefreshHouseState).Subscribe(_ => SendHouseState("Refreshed")));

        SubscribeToSetting(Settings.Notifications.HouseState, on =>
        {
            if (on)
            {
                SendHouseState("Notification on");
            }
            else
            {
                notify.Clear(NotifyTagEnum.HouseStateChanged);
            }
        });

        SubscribeToSetting(Settings.Kids.BeddenAlarmTime, SetBeddenAlarmKidsSchedule, runNow: true);

        SubscribeToSetting(Settings.Heating.TadoSchedule, name =>
        {
            SendHouseState($"Tado schedule: {name}");
        });

        _entities.InputText.Housestate.StateChanges()
            .Subscribe(x =>
            {
                SendHouseState($"House state: {x.New?.State}");
            });
        _entities.InputSelect.DayNight.StateChanges()
            .Subscribe(x =>
            {
                SendHouseState($"Day/Night state: {x.New?.State}");
            });

        // Only the start and end of the alarm; the alarm notification covers the rest
        SubscribeToSetting(Settings.Alarm.State, value =>
        {
            if (value is nameof(AlarmStateEnum.Armed) or nameof(AlarmStateEnum.Disarmed))
            {
                SendHouseState($"Alarm: {value}");
            }
        });

        _entities.Climate.TadoSmartThermostatRu3248113920.StateAllChanges()
            .Where(x => x.New?.Attributes?.Temperature != x.Old?.Attributes?.Temperature)
            .Subscribe(x =>
            {
                SendHouseState($"Thermostat: {x.New?.Attributes?.Temperature?.ToString("F1")}°C");
            });

        const string notifyHousePrefix = "[NotifyHouse]";

        _entities.Calendar.Local.StateAllChanges().Subscribe(state =>
        {
            //The state changes to 'on' for the active event
            if (state.New?.State != "on")
            {
                return;
            }
            var title = state.New!.Attributes!.FriendlyName;
            if (title == null)
            {
                return;
            }

            if (title.StartsWith(notifyHousePrefix))
            {
                var message = title.Substring(notifyHousePrefix.Length + 1);
                //notify.NotifyHouse(message);
                notify.NotifyGsmKen("Calendar notify test", message, NotifyPriorityEnum.high);
            }
        });
    }

    /// <summary>A new picture and the house state notification. Low priority is silent; it replaces the previous one.</summary>
    private void SendHouseState(string message, NotifyPriorityEnum priority = NotifyPriorityEnum.low)
    {
        if (!_settingsProvider.Get(Settings.Notifications.HouseState))
        {
            return;
        }
        image.CreateImage();
        notify.NotifyHouseStateGsmKen("House State", message, image.GetImagePath(), priority, HouseStateActions);
    }

    private string Schedule => _settingsProvider.Get(Settings.Heating.TadoSchedule);

    private bool OnSchedule => TadoApp.TadoTypes.ContainsKey(Schedule);

    private static string? Degrees(double? value) => value is { } v ? $"{v:F1}°" : null;

    private void SetBeddenAlarmKidsSchedule(TimeOnly time)
    {
        _logger.LogInformation("SetBeddenAlarmKidsSchedule {Time}", time);
        beddenAlarmKidsSchedule?.Dispose();
        beddenAlarmKidsSchedule = _scheduler.RunDaily(time.ToTimeSpan(), () =>
        {
            // Nobody is home during Holiday
            if (Helper.GetHouseState(_entities) != HouseStateEnum.Holiday && _settingsProvider.Get(Settings.Kids.BeddenAlarm))
            {
                notify.NotifyHouse("Attentie, Damon en Caitlyn jullie mogen je bed aan zetten.");
            }
        });
    }
}
