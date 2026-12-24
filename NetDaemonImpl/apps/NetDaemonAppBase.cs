using NetDaemonInterface;
using System.Reactive.Disposables;

namespace NetDaemonImpl.apps;

/// <summary>
/// A base for the NetDeamon apps
/// It provides access to all essentials
/// NetDaemon disposes apps when they are unloaded, for example when the
/// connection to Home Assistant is lost and restored. Subscribe to shared
/// (singleton) event streams with SubscribeToShared, otherwise the old app
/// instance keeps receiving events with a disposed HaContext.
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

    /// <summary>
    /// Subscribes to a shared (singleton) event stream, such as ButtonEvents.
    /// Errors in the handler are logged and stay inside this app: the other apps
    /// still get the event, and this app keeps receiving the next ones.
    /// The subscription ends when the app is unloaded.
    /// </summary>
    protected void SubscribeToShared<T>(IObservable<T> stream, Action<T> handler)
    {
        _disposables.Add(stream.Subscribe(x =>
        {
            try
            {
                handler(x);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{App}: error while handling {Event}", GetType().Name, x);
            }
        }));
    }

    /// <summary>
    /// Calls the handler with the new value each time the setting changes in Home Assistant, until the app is unloaded.
    /// With runNow the handler is also called once right away with the current value.
    /// </summary>
    protected void SubscribeToSetting(NumberSetting setting, Action<double> handler, bool runNow = false) =>
        SubscribeToSetting(_settingsProvider.Changes(setting), () => _settingsProvider.Get(setting), handler, runNow);

    /// <inheritdoc cref="SubscribeToSetting(NumberSetting, Action{double}, bool)"/>
    protected void SubscribeToSetting(ToggleSetting setting, Action<bool> handler, bool runNow = false) =>
        SubscribeToSetting(_settingsProvider.Changes(setting), () => _settingsProvider.Get(setting), handler, runNow);

    /// <inheritdoc cref="SubscribeToSetting(NumberSetting, Action{double}, bool)"/>
    protected void SubscribeToSetting(TimeSetting setting, Action<TimeOnly> handler, bool runNow = false) =>
        SubscribeToSetting(_settingsProvider.Changes(setting), () => _settingsProvider.Get(setting), handler, runNow);

    /// <inheritdoc cref="SubscribeToSetting(NumberSetting, Action{double}, bool)"/>
    protected void SubscribeToSetting(SelectSetting setting, Action<string> handler, bool runNow = false) =>
        SubscribeToSetting(_settingsProvider.Changes(setting), () => _settingsProvider.Get(setting), handler, runNow);

    private void SubscribeToSetting<T>(IObservable<T> changes, Func<T> current, Action<T> handler, bool runNow)
    {
        SubscribeToShared(changes, handler);
        if (runNow)
        {
            handler(current());
        }
    }

    public virtual void Dispose()
    {
        _disposables.Dispose();
        GC.SuppressFinalize(this);
    }
}
