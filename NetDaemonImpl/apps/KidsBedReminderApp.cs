using NetDaemonInterface;

namespace NetDaemonImpl.apps;

/// <summary>Tells at a fixed time that the electric blankets of the kids may go on: spoken, on their phones and on the phone of Ken (Settings.KidsBedReminder). Not during Holiday.</summary>
[NetDaemonApp]
public class KidsBedReminderApp : MyNetDaemonBaseApp
{
    private readonly INotify notify;
    private IDisposable? beddenAlarmKidsSchedule;

    public KidsBedReminderApp(IHaContext haContext, IScheduler scheduler, ILogger<KidsBedReminderApp> logger, ISettingsProvider settingsProvider, INotify notify)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;
        SubscribeToSetting(Settings.KidsBedReminder.Time, SetBeddenAlarmKidsSchedule, runNow: true);
    }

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
