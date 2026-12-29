using System;
using System.Reactive;
using System.Threading.Tasks;

namespace NetDaemonInterface;

public enum WasteKind
{
    /// <summary>The waste bag. The other kinds that are collected on the same day (PMD, textile, ...) are not looked at.</summary>
    Waste,
    Paper,
}

/// <summary>The collection dates of calendar.afval (a Remote calendar in Home Assistant), kept in memory.</summary>
public interface IWasteCalendar
{
    /// <summary>False until the calendar was read once.</summary>
    bool Loaded { get; }

    /// <summary>After each time the calendar was read.</summary>
    IObservable<Unit> Refreshed { get; }

    /// <summary>Reads the calendar. When that fails the dates from the previous time stay.</summary>
    Task RefreshAsync();

    bool IsCollected(WasteKind kind, DateOnly day);

    /// <summary>Days until the next collection, 0 is today, null when it is not known.</summary>
    int? DaysUntilNext(WasteKind kind);
}
