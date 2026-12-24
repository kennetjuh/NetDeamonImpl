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
            () => _settingsProvider.Get(Settings.Heating.TadoSchedule), live: true);
        image.Value(ImageSide.Left, Resource.TempNext, () => Degrees(_entities.Sensor.KeukenNextScheduleTemperature.State),
            () => HouseFacts.ScheduleTime(_entities.Sensor.KeukenNextScheduleChange.State, _scheduler.Now));
        image.Value(ImageSide.Right, Resource.TempVeranda, () => Degrees(_entities.Sensor.MultiBuitenVerandaTemperature.State));
        image.Value(ImageSide.Right, Resource.TempOutside, () => Degrees(_entities.Sensor.MultiBuitenTemperature.State));
        image.Footer(() => $"Lux {_entities.Sensor.SensorLux1.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash} · {_entities.Sensor.SensorLux2.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash}");
        image.Footer(() => HouseFacts.HomelabUpdates(_haContext) is var updates and > 0 ? $"{updates} {(updates == 1 ? "update" : "updates")}" : "");
        image.Footer(() => HouseFacts.OfflineZhaDevices(_haContext) is var offline and > 0 ? $"{offline} ZHA offline" : "");

        SendHouseState("HA startup", NotifyPriorityEnum.high);

        // The Refresh button under the notification: a new picture, silently.
        _disposables.Add(notify.ActionPressed.Where(x => x == NotifyActionEnum.RefreshHouseState).Subscribe(_ => SendHouseState("Refreshed")));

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

        // No house state notification for Ken: his location is not on the picture.
        _entities.Person.Ken.StateChanges().Subscribe(LocationChangedKen);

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

        //CreateNotificationForOpenClose
        //CreateNotificationForOpenClose(_entities.BinarySensor.OpencloseGarage, scheduler, TimeSpan.FromMinutes(1), NotifyTagEnum.OpenCloseGarage, new() { NotifyActionEnum.OpenCloseGarageOmroepen });
        //CreateNotificationForOpenClose(_entities.BinarySensor.OpencloseAchterdeur, scheduler, TimeSpan.FromMinutes(1), NotifyTagEnum.OpenCloseAchterdeur, new() { NotifyActionEnum.OpenCloseAchterdeurOmroepen });
        //CreateNotificationForOpenClose(_entities.BinarySensor.OpencloseTuindeur, scheduler, TimeSpan.FromMinutes(1), NotifyTagEnum.OpenCloseTuindeur, new() { NotifyActionEnum.OpenCloseTuindeurOmroepen });
        //CreateNotificationForOpenClose(_entities.BinarySensor.OpencloseAchterdeurgarage, scheduler, TimeSpan.FromMinutes(1), NotifyTagEnum.OpenCloseAchterdeurgarage, new() { NotifyActionEnum.OpenCloseAchterdeurgarageOmroepen });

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
        image.CreateImage();
        notify.NotifyHouseStateGsmKen("House State", message, image.GetImagePath(), priority, HouseStateActions);
    }

    private static string? Degrees(double? value) => value is { } v ? $"{v:F1}°" : null;

    private void SetBeddenAlarmKidsSchedule(TimeOnly time)
    {
        _logger.LogInformation("SetBeddenAlarmKidsSchedule {Time}", time);
        beddenAlarmKidsSchedule?.Dispose();
        beddenAlarmKidsSchedule = _scheduler.RunDaily(time.ToTimeSpan(), () =>
        {
            if (_settingsProvider.Get(Settings.Kids.BeddenAlarm))
            {
                notify.NotifyHouse("Attentie, Damon en Caitlyn jullie mogen je bed aan zetten.");
            }
        });
    }

    private void CreateNotificationForOpenClose(BinarySensorEntity entity, IScheduler scheduler, TimeSpan throttle, NotifyTagEnum tag, List<NotifyActionEnum>? actions = null)
    {
        string message = $"{entity.Attributes?.FriendlyName} is open for {throttle.TotalMinutes} minutes";
        entity.StateChanges()
            .Throttle(throttle, scheduler)
            .Where(x => x.New?.State == "on")
            .Subscribe(x => notify.NotifyGsmKen("", message, NotifyPriorityEnum.high, tag, actions));

        entity.StateChanges()
            .Where(x => x.New?.State == "off")
            .Subscribe(x => notify.Clear(tag));
    }

    private void LocationChangedKen(StateChange<PersonEntity, EntityState<PersonAttributes>> x)
    {
        if (x.Old == null)
        {
            return;
        }

        if (x.Old.State == _entities.Zone.WerkKen.Attributes?.FriendlyName && _scheduler.Now.Hour > 13)
        {
            //notify.NotifyGsmGreet("Ken lokatie", "Ken is vertrokken vanuit werk", NotifyPriorityEnum.high);
            //notify.NotifyHouse("Attentie, Ken is vertrokken vanuit werk");
            return;
        }
    }
}