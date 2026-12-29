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
    private readonly IWasteCalendar wasteCalendar;
    private static readonly List<NotifyActionEnum> HouseStateActions = [NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard];
    private IDisposable? beddenAlarmKidsSchedule;

    public NotifyApp(IHaContext haContext, IScheduler scheduler, ILogger<NotifyApp> logger,
        INotify notify, IHouseNotificationImageCreator houseNotificationImageCreator, ISettingsProvider settingsProvider, IWasteCalendar wasteCalendar)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;
        this.wasteCalendar = wasteCalendar;

        // The picture in the house state notification. The order here is the order on the picture.
        image = houseNotificationImageCreator;
        image.Clear();
        image.Status(Resource.Home, "Thuis", () => Helper.GetHouseState(_entities) == HouseStateEnum.Home);
        image.Status(Resource.Away, "Weg", () => Helper.GetHouseState(_entities) == HouseStateEnum.Away);
        image.Status(Resource.Sleep, "Slapen", () => Helper.GetHouseState(_entities) == HouseStateEnum.Sleeping);
        image.Status(Resource.Holiday, "Op reis", () => Helper.GetHouseState(_entities) == HouseStateEnum.Holiday);
        image.Status(Resource.Sun, "Dag", () => Helper.GetDayNightState(_entities) == DayNightEnum.Day);
        image.Status(Resource.Moon, "Nacht", () => Helper.GetDayNightState(_entities) == DayNightEnum.Night);
        image.Status(Resource.Alarm, "Alarm aan", () => Helper.GetAlarmState(_settingsProvider) != AlarmStateEnum.Disarmed, highlight: true);
        image.Status(Resource.Alarm, "Alarm uit", () => Helper.GetAlarmState(_settingsProvider) == AlarmStateEnum.Disarmed);
        var thermostat = _entities.Climate.TadoSmartThermostatRu3248113920;
        image.Value(ImageSide.Left, Resource.TempIndoor, () => Degrees(thermostat.Attributes?.CurrentTemperature));
        image.Value(ImageSide.Left, Resource.TempSetpoint, () => Degrees(thermostat.Attributes?.Temperature),
            () => TadoApp.Temperatures.ContainsKey(Schedule) ? "Vast" : TadoApp.DisplayName(Schedule), live: true);
        // Tado keeps reporting the next switch point during away and a fixed temperature, but it does not happen then
        image.Value(ImageSide.Left, Resource.TempNext, () => OnSchedule ? Degrees(_entities.Sensor.KeukenNextScheduleTemperature.State) : null,
            () => OnSchedule ? HouseFacts.ScheduleTime(_entities.Sensor.KeukenNextScheduleChange.State, _scheduler.Now) : "Geen schema");
        image.Value(ImageSide.Right, Resource.TempVeranda, () => Degrees(_entities.Sensor.MultiBuitenVerandaTemperature.State));
        image.Value(ImageSide.Right, Resource.TempOutside, () => Degrees(_entities.Sensor.MultiBuitenTemperature.State));
        WasteRow(Resource.Waste, WasteKind.Waste);
        WasteRow(Resource.Paper, WasteKind.Paper);
        image.Footer(() => $"Lux {_entities.Sensor.SensorLux1.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash} · {_entities.Sensor.SensorLux2.State?.ToString("F0") ?? HouseNotificationImageCreator.Dash}");
        image.Footer(() => HouseFacts.HomelabUpdates(_haContext) is var updates and > 0 ? $"{updates} {(updates == 1 ? "update" : "updates")}" : "");
        image.Footer(() => HouseFacts.OfflineZhaDevices(_haContext) is var offline and > 0 ? $"{offline} ZHA offline" : "");

        SendHouseState("Home Assistant gestart", NotifyPriorityEnum.high);

        if (!wasteCalendar.Loaded)
        {
            // The first picture did not have the waste days yet
            SubscribeToShared(wasteCalendar.Refreshed.Take(1), _ => SendHouseState("Home Assistant gestart"));
        }

        // The Refresh button under the notification: a new picture, silently.
        _disposables.Add(notify.ActionPressed.Where(x => x == NotifyActionEnum.RefreshHouseState).Subscribe(_ => SendHouseState("Vernieuwd")));

        SubscribeToSetting(Settings.PhoneNotifications.HouseStatus, on =>
        {
            if (on)
            {
                SendHouseState("Melding staat aan");
            }
            else
            {
                notify.Clear(NotifyTagEnum.HouseStateChanged);
            }
        });

        SubscribeToSetting(Settings.KidsBedReminder.Time, SetBeddenAlarmKidsSchedule, runNow: true);

        SubscribeToSetting(Settings.Heating.Mode, name =>
        {
            SendHouseState($"Verwarming: {TadoApp.DisplayName(name)}");
        });

        _entities.InputText.Housestate.StateChanges()
            .Subscribe(x =>
            {
                SendHouseState(HouseStateText(x.New?.State));
            });
        _entities.InputSelect.DayOrNight.StateChanges()
            .Subscribe(x =>
            {
                SendHouseState(x.New?.State == nameof(DayNightEnum.Night) ? "Het is nacht" : "Het is dag");
            });

        // Only the start and end of the alarm; the alarm notification covers the rest
        SubscribeToSetting(Settings.Alarm.State, value =>
        {
            if (value is nameof(AlarmStateEnum.Armed) or nameof(AlarmStateEnum.Disarmed))
            {
                SendHouseState(value == nameof(AlarmStateEnum.Armed) ? "Alarm aan" : "Alarm uit");
            }
        });

        _entities.Climate.TadoSmartThermostatRu3248113920.StateAllChanges()
            .Where(x => x.New?.Attributes?.Temperature != x.Old?.Attributes?.Temperature)
            .Subscribe(x =>
            {
                SendHouseState($"Thermostaat: {x.New?.Attributes?.Temperature?.ToString("F1")}°C");
            });
    }

    /// <summary>Days until the next collection; a truck on the day itself.</summary>
    private void WasteRow(byte[] icon, WasteKind kind) =>
        image.Value(ImageSide.Right, icon, () => wasteCalendar.DaysUntilNext(kind) is { } days ? $"{days}d" : null,
            valueIcon: () => wasteCalendar.DaysUntilNext(kind) == 0 ? Resource.Truck : null);

    /// <summary>A new picture and the house state notification. Low priority is silent; it replaces the previous one.</summary>
    private void SendHouseState(string message, NotifyPriorityEnum priority = NotifyPriorityEnum.low)
    {
        if (!_settingsProvider.Get(Settings.PhoneNotifications.HouseStatus))
        {
            return;
        }
        image.CreateImage();
        notify.NotifyHouseStateGsmKen("Huis", message, image.GetImagePath(), priority, HouseStateActions);
    }

    /// <summary>The same words as on the picture. An unknown state counts as Home, like in Helper.GetHouseState.</summary>
    private static string HouseStateText(string? state) => state switch
    {
        nameof(HouseStateEnum.Away) => "Weg",
        nameof(HouseStateEnum.Sleeping) => "Slapen",
        nameof(HouseStateEnum.Holiday) => "Op reis",
        _ => "Thuis",
    };

    private string Schedule => _settingsProvider.Get(Settings.Heating.Mode);

    private bool OnSchedule => TadoApp.TadoTypes.ContainsKey(Schedule);

    private static string? Degrees(double? value) => value is { } v ? $"{v:F1}°" : null;

    private void SetBeddenAlarmKidsSchedule(TimeOnly time)
    {
        _logger.LogInformation("SetBeddenAlarmKidsSchedule {Time}", time);
        beddenAlarmKidsSchedule?.Dispose();
        beddenAlarmKidsSchedule = _scheduler.RunDaily(time.ToTimeSpan(), () =>
        {
            // Nobody is home during Holiday
            if (Helper.GetHouseState(_entities) == HouseStateEnum.Holiday)
            {
                return;
            }
            if (_settingsProvider.Get(Settings.KidsBedReminder.PhonesOfTheKids))
            {
                notify.NotifyGsmKids("Bedtijd", "Jullie mogen je bed aanzetten.", NotifyPriorityEnum.high);
            }
            if (_settingsProvider.Get(Settings.KidsBedReminder.PhoneOfKen))
            {
                notify.NotifyGsmKen("Bedtijd", "Damon en Caitlyn mogen hun bed aanzetten.", NotifyPriorityEnum.high);
            }
            if (_settingsProvider.Get(Settings.KidsBedReminder.SpokenInTheHouse))
            {
                notify.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten.");
            }
        });
    }
}
