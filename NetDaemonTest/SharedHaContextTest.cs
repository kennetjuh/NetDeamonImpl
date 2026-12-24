using Microsoft.Extensions.DependencyInjection;
using Moq;
using NetDaemonImpl;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest;

public class SharedHaContextTest
{
    // Stands in for NetDaemon's app-scoped HaContext: one per scope, disposed with the scope
    private readonly List<Mock<IHaContext>> created = new();

    /// <summary>Like NetDaemon's AppScopedHaContextProvider and BackgroundTaskTracker: only implements IAsyncDisposable.</summary>
    private sealed class AsyncOnlyDisposable : IAsyncDisposable
    {
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private readonly List<AsyncOnlyDisposable> asyncOnly = new();

    private ServiceProvider BuildProvider(bool withAsyncOnlyDependency = false)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ =>
        {
            var dependency = new AsyncOnlyDisposable();
            asyncOnly.Add(dependency);
            return dependency;
        });
        services.AddScoped(sp =>
        {
            if (withAsyncOnlyDependency)
            {
                sp.GetRequiredService<AsyncOnlyDisposable>();
            }
            var mock = new Mock<IHaContext>();
            mock.As<IDisposable>();
            created.Add(mock);
            return mock.Object;
        });
        SharedHaContext.AddSharedHaContext(services);
        return services.BuildServiceProvider();
    }

    private Mock<IHaContext> MockOf(IHaContext haContext) => created.Single(m => m.Object == haContext);

    private bool IsDisposed(IHaContext haContext) =>
        MockOf(haContext).As<IDisposable>().Invocations.Any(i => i.Method.Name == nameof(IDisposable.Dispose));

    [Fact]
    public void Keyed_ReturnsSameHaContextEveryTime()
    {
        // Arrange
        using var provider = BuildProvider();

        // Act
        var first = provider.GetRequiredKeyedService<IHaContext>(SharedHaContext.Key);
        var second = provider.GetRequiredKeyedService<IHaContext>(SharedHaContext.Key);

        // Assert
        Assert.Same(first, second);
        Assert.Single(created);
    }

    [Fact]
    public void AppScopeDisposed_SharedHaContextStaysAlive()
    {
        // Arrange - an app with its own scope, like NetDaemon creates per app
        using var provider = BuildProvider();
        var shared = provider.GetRequiredKeyedService<IHaContext>(SharedHaContext.Key);
        var appScope = provider.CreateScope();
        var appContext = appScope.ServiceProvider.GetRequiredService<IHaContext>();

        // Act - the app is unloaded
        appScope.Dispose();

        // Assert
        Assert.NotSame(shared, appContext);
        Assert.True(IsDisposed(appContext));
        Assert.False(IsDisposed(shared));
    }

    [Fact]
    public void Shutdown_DisposesSharedScope()
    {
        // Arrange
        var provider = BuildProvider();
        var shared = provider.GetRequiredKeyedService<IHaContext>(SharedHaContext.Key);

        // Act
        provider.Dispose();

        // Assert
        Assert.True(IsDisposed(shared));
    }

    [Fact]
    public async Task ShutdownAsync_WithAsyncOnlyDependency_DisposesWithoutError()
    {
        // Arrange - NetDaemon's HaContext depends on services that only implement IAsyncDisposable
        var provider = BuildProvider(withAsyncOnlyDependency: true);
        var shared = provider.GetRequiredKeyedService<IHaContext>(SharedHaContext.Key);

        // Act - the host disposes the container asynchronously at shutdown
        await provider.DisposeAsync();

        // Assert
        Assert.True(IsDisposed(shared));
        Assert.True(Assert.Single(asyncOnly).Disposed);
    }
}
