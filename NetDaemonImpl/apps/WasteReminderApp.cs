using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Reactive.Disposables;
using System.Reactive.Linq;

namespace NetDaemonImpl.apps;

/// <summary>
/// The day before a collection: a notification in the morning that something has to go to the street, with a button Gedaan.
/// Not pressed: the same notification again in the evening. It stays on the phone until Gedaan or the end of the collection day.
/// The button turns on Settings.Waste.AlreadyAtTheStreet, so it is remembered over a restart; it can also be turned on by hand.
/// Nothing is sent during Holiday. This app also reads the calendar, every hour.
/// </summary>
[NetDaemonApp]
public class WasteReminderApp : MyNetDaemonBaseApp
{
    private static readonly string[] Days = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];

    private readonly INotify notify;
    private readonly IWasteCalendar calendar;
    private readonly SerialDisposable morning = new();
    private readonly SerialDisposable reminder = new();

    public WasteReminderApp(IHaContext haContext, IScheduler scheduler, ILogger<WasteReminderApp> logger, ISettingsProvider settingsProvider,
        INotify notify, IWasteCalendar calendar)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;
        this.calendar = calendar;
        _disposables.Add(morning);
        _disposables.Add(reminder);

        SubscribeToSetting(Settings.Waste.FirstReminder, time => morning.Disposable = _scheduler.RunDaily(time.ToTimeSpan(), Send), runNow: true);
        SubscribeToSetting(Settings.Waste.SecondReminder, time => reminder.Disposable = _scheduler.RunDaily(time.ToTimeSpan(), Send), runNow: true);
        SubscribeToSetting(Settings.Waste.AlreadyAtTheStreet, done =>
        {
            if (done)
            {
                notify.Clear(NotifyTagEnum.Waste);
            }
        });
        SubscribeToSetting(Settings.Waste.RemindTheDayBefore, on =>
        {
            if (!on)
            {
                notify.Clear(NotifyTagEnum.Waste);
            }
        });
        SubscribeToShared(notify.ActionPressed.Where(x => x == NotifyActionEnum.WasteDone), _ => Done());
        _disposables.Add(_scheduler.RunDaily(TimeSpan.Zero, NewDay));

        // Done from an earlier collection, when NetDaemon did not run at midnight
        SubscribeToShared(calendar.Refreshed, _ =>
        {
            if (!CollectedOn(Today) && !CollectedOn(Today.AddDays(1)))
            {
                ForgetDone();
            }
        });
        _disposables.Add(_scheduler.SchedulePeriodic(TimeSpan.FromHours(1), Refresh));
        Refresh();
        // The calendar can be loaded later than NetDaemon
        _disposables.Add(_entities.Calendar.Afval.StateChanges()
            .Where(x => x.Old?.State is null or "unavailable" or "unknown")
            .Subscribe(_ => Refresh()));
    }

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_scheduler.Now, TimeZoneInfo.Local).DateTime);

    /// <summary>RefreshAsync logs its own errors.</summary>
    private void Refresh() => _ = calendar.RefreshAsync();

    private bool CollectedOn(DateOnly day) => calendar.IsCollected(WasteKind.Waste, day) || calendar.IsCollected(WasteKind.Paper, day);

    private void Send()
    {
        var tomorrow = Today.AddDays(1);
        if (!CollectedOn(tomorrow)
            || !_settingsProvider.Get(Settings.Waste.RemindTheDayBefore)
            || _settingsProvider.Get(Settings.Waste.AlreadyAtTheStreet)
            || Helper.GetHouseState(_entities) == HouseStateEnum.Holiday)
        {
            return;
        }
        var title = (calendar.IsCollected(WasteKind.Waste, tomorrow), calendar.IsCollected(WasteKind.Paper, tomorrow)) switch
        {
            (true, true) => "Afval en papier",
            (true, false) => "Afval",
            _ => "Papier",
        };
        _logger.LogInformation("Waste: {Title} collected tomorrow", title);
        // With the name of the day, because the notification can still be there tomorrow
        notify.NotifyGsmKenPersistent(title, $"Morgen ({Days[(int)tomorrow.DayOfWeek]}) ophaling, vandaag aan straat zetten",
            NotifyTagEnum.Waste, [NotifyActionEnum.WasteDone]);
    }

    private void Done()
    {
        if (_settingsProvider.Get(Settings.Waste.AlreadyAtTheStreet))
        {
            notify.Clear(NotifyTagEnum.Waste);
        }
        else
        {
            // The change of the setting removes the notification
            _services.InputBoolean.TurnOn(ServiceTarget.FromEntity(Settings.Waste.AlreadyAtTheStreet.EntityId));
        }
    }

    private void NewDay()
    {
        ForgetDone();
        if (CollectedOn(Today.AddDays(-1)))
        {
            notify.Clear(NotifyTagEnum.Waste);
        }
    }

    private void ForgetDone()
    {
        if (_settingsProvider.Get(Settings.Waste.AlreadyAtTheStreet))
        {
            _services.InputBoolean.TurnOff(ServiceTarget.FromEntity(Settings.Waste.AlreadyAtTheStreet.EntityId));
        }
    }
}
