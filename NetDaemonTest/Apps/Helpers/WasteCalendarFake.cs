using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Subjects;
using System.Threading.Tasks;

namespace NetDaemonTest.Apps.Helpers;

/// <summary>A waste calendar with the dates of the test. Not loaded until the first Set.</summary>
public class WasteCalendarFake(Microsoft.Reactive.Testing.TestScheduler scheduler) : IWasteCalendar
{
    private readonly Subject<Unit> _refreshed = new();
    private (WasteKind Kind, DateOnly Day)[]? _days;

    public int RefreshCalls { get; private set; }

    public bool Loaded => _days is not null;

    public IObservable<Unit> Refreshed => _refreshed;

    public void Set(params (WasteKind, DateOnly)[] days)
    {
        _days = days;
        _refreshed.OnNext(Unit.Default);
    }

    public Task RefreshAsync()
    {
        RefreshCalls++;
        return Task.CompletedTask;
    }

    public bool IsCollected(WasteKind kind, DateOnly day) => _days?.Contains((kind, day)) == true;

    public int? DaysUntilNext(WasteKind kind)
    {
        var today = DateOnly.FromDateTime(scheduler.Now.LocalDateTime);
        return _days?.Where(x => x.Kind == kind && x.Day >= today).Select(x => (int?)(x.Day.DayNumber - today.DayNumber)).Min();
    }
}
