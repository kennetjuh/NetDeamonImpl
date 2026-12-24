using Microsoft.Reactive.Testing;
using NetDaemonImpl.Extensions;
using Xunit;

namespace NetDaemonTest;

public class SchedulerExtensionsTest
{
    [Fact]
    public void RunDaily_TimeInFuture_SchedulesForToday()
    {
        // Arrange
        var scheduler = new TestScheduler();
        var executed = false;
        var futureTime = scheduler.Now.TimeOfDay.Add(TimeSpan.FromHours(1));

        // Act
        scheduler.RunDaily(futureTime, () => executed = true);
        scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        Assert.True(executed);
    }

    [Fact]
    public void RunDaily_TimeInPast_SchedulesForTomorrow()
    {
        // Arrange
        var scheduler = new TestScheduler();
        var executed = false;

        // Start the scheduler at noon local time, because RunDaily uses local time
        scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Local)).UtcTicks);
        var pastTime = TimeSpan.FromHours(6); // 6 AM is in the past

        // Act
        scheduler.RunDaily(pastTime, () => executed = true);

        // Advance 18 hours (to 6 AM next day)
        scheduler.AdvanceBy(TimeSpan.FromHours(17).Ticks);
        Assert.False(executed); // not at once, although the time has passed today
        scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        Assert.True(executed);
    }

    [Fact]
    public void RunDaily_TimeIsNow_RunsToday()
    {
        // Arrange
        var scheduler = new TestScheduler();
        var runs = 0;
        scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Local)).UtcTicks);

        // Act
        scheduler.RunDaily(TimeSpan.FromHours(12), () => runs++);
        scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        Assert.Equal(1, runs);
    }
}
