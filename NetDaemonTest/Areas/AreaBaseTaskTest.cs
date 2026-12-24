using Microsoft.Extensions.Logging;
using Moq;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Reactive.Concurrency;
using System.Threading;
using Xunit;

namespace NetDaemonTest.Areas;

/// <summary>
/// Tests the after task and run task of AreaBase, which run on the app's scheduler.
/// </summary>
public class AreaBaseTaskTest : TestBase
{
    private class TestArea(IHaContext haContext, IScheduler scheduler, ILogger logger, ISettingsProvider settingsProvider, IDelayProvider delayProvider,
        ILightControl lightControl, IButtonEvents buttonEvents, IHouseStateEvents houseStateEvents)
        : AreaBase(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, buttonEvents, houseStateEvents)
    {
        public void After(TimeSpan delay, Action action) => StartAfterTask(delay, action);
        public void StopAfter() => StopAfterTask();
        public void Run(Action<CancellationToken> action) => StartRunTask(action);
        public void StopRun() => StopRunTask();
    }

    private TestArea CreateArea() => new(HaMock.Object, Scheduler, Mock.Of<ILogger>(), SettingsProviderMock.Object, DelayProviderMock.Object,
        LightControlMock.Object, DeconzButtonEventsMock.Object, HouseStateEventsMock.Object);

    [Fact]
    public void StartAfterTask_RunsActionAfterDelay()
    {
        // Arrange
        var area = CreateArea();
        var runs = 0;

        // Act
        area.After(TimeSpan.FromSeconds(10), () => runs++);

        // Assert
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(10).Ticks - 1);
        Assert.Equal(0, runs);
        Scheduler.AdvanceBy(1);
        Assert.Equal(1, runs);
    }

    [Fact]
    public void StartAfterTask_Again_ReplacesPreviousTask()
    {
        // Arrange
        var area = CreateArea();
        var runs = new List<string>();
        area.After(TimeSpan.FromSeconds(10), () => runs.Add("first"));

        // Act
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);
        area.After(TimeSpan.FromSeconds(10), () => runs.Add("second"));
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);

        // Assert
        Assert.Equal(["second"], runs);
    }

    [Fact]
    public void StopAfterTask_ActionDoesNotRun()
    {
        // Arrange
        var area = CreateArea();
        var runs = 0;
        area.After(TimeSpan.FromSeconds(10), () => runs++);

        // Act
        area.StopAfter();
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);

        // Assert
        Assert.Equal(0, runs);
    }

    [Fact]
    public void Dispose_StopsAfterTaskAndRunTask()
    {
        // Arrange
        var area = CreateArea();
        var afterRuns = 0;
        var runRuns = 0;
        area.After(TimeSpan.FromSeconds(10), () => afterRuns++);
        area.Run(_ => runRuns++);

        // Act
        area.Dispose();
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);

        // Assert
        Assert.Equal(0, afterRuns);
        Assert.Equal(0, runRuns);
    }

    [Fact]
    public void StartRunTask_RunsOnSchedulerWithLiveToken()
    {
        // Arrange
        var area = CreateArea();
        CancellationToken? token = null;

        // Act
        area.Run(t => token = t);

        // Assert - not on the caller's thread, but on the scheduler
        Assert.Null(token);
        Scheduler.AdvanceBy(1);
        Assert.NotNull(token);
        Assert.False(token.Value.IsCancellationRequested);
    }

    [Fact]
    public void StopRunTask_CancelsToken()
    {
        // Arrange
        var area = CreateArea();
        CancellationToken token = default;
        area.Run(t => token = t);
        Scheduler.AdvanceBy(1);

        // Act
        area.StopRun();

        // Assert
        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public void StartRunTask_Again_CancelsPreviousToken()
    {
        // Arrange
        var area = CreateArea();
        var tokens = new List<CancellationToken>();
        area.Run(tokens.Add);
        Scheduler.AdvanceBy(1);

        // Act
        area.Run(tokens.Add);
        Scheduler.AdvanceBy(1);

        // Assert
        Assert.Equal(2, tokens.Count);
        Assert.True(tokens[0].IsCancellationRequested);
        Assert.False(tokens[1].IsCancellationRequested);
    }

    [Fact]
    public void StartRunTask_ActionStopsWithCancellation_NoError()
    {
        // Arrange
        var area = CreateArea();
        area.Run(t => throw new OperationCanceledException(t));

        // Act / Assert - a cancelled action ends quietly
        Scheduler.AdvanceBy(1);
    }
}
