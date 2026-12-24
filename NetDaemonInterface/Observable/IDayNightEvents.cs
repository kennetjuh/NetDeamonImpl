using System;

namespace NetDaemonInterface.Observable
{
    public interface IDayNightEvents
    {
        IObservable<DayNightEvent> DayNightEvent { get; }
    }
    public record DayNightEvent(DayNightEnum State);
}