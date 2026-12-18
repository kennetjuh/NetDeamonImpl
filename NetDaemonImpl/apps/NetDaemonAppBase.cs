using NetDaemonInterface;
using System.Reactive.Disposables;

namespace NetDaemonImpl.apps;

/// <summary>
/// A base for the NetDeamon apps
/// It provides access to all essentials
/// NetDaemon disposes apps when they are unloaded, for example when the
/// connection to Home Assistant is lost and restored. Subscriptions on shared
/// (singleton) event streams must be added to _disposables, otherwise the old
/// app instance keeps receiving events with a disposed HaContext.
/// </summary>
public class MyNetDaemonBaseApp : IDisposable
{
    internal readonly CompositeDisposable _disposables = new();
    internal readonly IHaContext _haContext;
    internal readonly IScheduler _scheduler;
    internal readonly ILogger _logger;
    internal readonly ISettingsProvider _settingsProvider;
    internal readonly IEntities _entities;
    internal readonly IServices _services;

    public MyNetDaemonBaseApp(IHaContext haContext, IScheduler scheduler, ILogger logger, ISettingsProvider settingsProvider)
    {
        _haContext = haContext;
        _scheduler = scheduler;
        _logger = logger;
        _settingsProvider = settingsProvider;
        _entities = new Entities(haContext);
        _services = new Services(haContext);
    }

    public virtual void Dispose()
    {
        _disposables.Dispose();
        GC.SuppressFinalize(this);
    }
}
