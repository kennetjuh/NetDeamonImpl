using Microsoft.Extensions.DependencyInjection;
using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reactive;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Threading.Tasks;

namespace NetDaemonImpl.Modules;

/// <inheritdoc cref="IWasteCalendar"/>
public class WasteCalendar : IWasteCalendar
{
    /// <summary>Paper is collected once a month: look far enough ahead to always see the next one.</summary>
    private const int DaysAhead = 62;

    /// <summary>The names in the calendar, compared by their start.</summary>
    private static readonly IReadOnlyDictionary<WasteKind, string> Names = new Dictionary<WasteKind, string>
    {
        [WasteKind.Waste] = "Huisvuil",
        [WasteKind.Paper] = "Papier",
    };

    private readonly IHaContext haContext;
    private readonly CalendarEntity entity;
    private readonly IScheduler scheduler;
    private readonly ILogger<WasteCalendar> logger;
    private readonly Subject<Unit> refreshed = new();
    private volatile HashSet<(WasteKind Kind, DateOnly Day)>? collections;

    public WasteCalendar([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext, [FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler, ILogger<WasteCalendar> logger)
    {
        this.haContext = haContext;
        entity = new Entities(haContext).Calendar.Afval;
        this.scheduler = scheduler;
        this.logger = logger;
    }

    public bool Loaded => collections is not null;

    public IObservable<Unit> Refreshed => refreshed;

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(scheduler.Now, TimeZoneInfo.Local).DateTime);

    public async Task RefreshAsync()
    {
        try
        {
            var response = await haContext.CallServiceWithResponseAsync("calendar", "get_events", ServiceTarget.FromEntity(entity.EntityId),
                new CalendarGetEventsParameters
                {
                    // From yesterday: the notification is removed on the day after the collection
                    StartDateTime = Today.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local),
                    EndDateTime = Today.AddDays(DaysAhead).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local),
                }).ConfigureAwait(false);
            if (response is not { ValueKind: JsonValueKind.Object } json || !json.TryGetProperty(entity.EntityId, out var calendar))
            {
                logger.LogWarning("No answer from {Calendar}", entity.EntityId);
                return;
            }
            collections = calendar.GetProperty("events").EnumerateArray().SelectMany(Read).ToHashSet();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read {Calendar}", entity.EntityId);
            return;
        }
        refreshed.OnNext(Unit.Default);
    }

    /// <summary>The start is a date ("2026-12-29") or, for an event with a time, a date and time.</summary>
    private static IEnumerable<(WasteKind, DateOnly)> Read(JsonElement item)
    {
        var name = item.GetProperty("summary").GetString() ?? "";
        var day = DateOnly.ParseExact(item.GetProperty("start").GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return Names.Where(x => name.StartsWith(x.Value, StringComparison.OrdinalIgnoreCase)).Select(x => (x.Key, day));
    }

    public bool IsCollected(WasteKind kind, DateOnly day) => collections?.Contains((kind, day)) == true;

    public int? DaysUntilNext(WasteKind kind)
    {
        var today = Today;
        return collections?.Where(x => x.Kind == kind && x.Day >= today)
            .Select(x => (int?)(x.Day.DayNumber - today.DayNumber)).Min();
    }
}
