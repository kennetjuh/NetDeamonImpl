using Microsoft.Extensions.Logging;
using Microsoft.Reactive.Testing;
using Moq;
using NetDaemonImpl.Extensions;
using System.Reactive.Concurrency;
using Xunit;

namespace NetDaemonTest;

public class SharedSchedulerTest
{
    [Fact]
    public void Create_ActionThrows_LogsErrorAndKeepsRunning()
    {
        // Arrange
        var inner = new TestScheduler();
        var logger = new Mock<ILogger>();
        var sut = SharedScheduler.Create(inner, logger.Object);
        var laterRuns = 0;

        // Act
        sut.Schedule(TimeSpan.FromSeconds(1), () => throw new InvalidOperationException("boom"));
        sut.Schedule(TimeSpan.FromSeconds(2), () => laterRuns++);
        inner.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);

        // Assert - the error is logged, the next action still runs
        logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.Is<Exception?>(e => e!.Message == "boom"), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        Assert.Equal(1, laterRuns);
    }

    [Fact]
    public void Create_UsesTimeOfInnerScheduler()
    {
        // Arrange
        var inner = new TestScheduler();
        inner.AdvanceBy(TimeSpan.FromHours(5).Ticks);

        // Act
        var sut = SharedScheduler.Create(inner, Mock.Of<ILogger>());

        // Assert
        Assert.Equal(inner.Now, sut.Now);
    }
}
