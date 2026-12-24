using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;

namespace NetDaemonImpl
{
    /// <summary>
    /// One HaContext for the singleton modules (LightControl, Notify, the shared event streams, ...).
    /// NetDaemon's IHaContext belongs to the scope of an app and is disposed when the app is unloaded,
    /// so singletons cannot use it. This class owns one scope for the lifetime of NetDaemon and
    /// disposes it at shutdown. Singletons get its HaContext as keyed service SharedHaContext.Key.
    /// The scope holds NetDaemon services that only implement IAsyncDisposable, so the host's
    /// DisposeAsync must reach DisposeAsync here: a synchronous Dispose of the scope throws for them.
    /// </summary>
    public sealed class SharedHaContext : IDisposable, IAsyncDisposable
    {
        public const string Key = "shared";

        private readonly AsyncServiceScope scope;

        public SharedHaContext(IServiceScopeFactory scopeFactory)
        {
            scope = scopeFactory.CreateAsyncScope();
            HaContext = scope.ServiceProvider.GetRequiredService<IHaContext>();
        }

        public IHaContext HaContext { get; }

        public void Dispose() => scope.Dispose();

        public ValueTask DisposeAsync() => scope.DisposeAsync();

        /// <summary>
        /// Registers the shared HaContext as keyed service SharedHaContext.Key.
        /// </summary>
        public static IServiceCollection AddSharedHaContext(IServiceCollection services)
        {
            services.AddSingleton<SharedHaContext>();
            services.AddKeyedSingleton<IHaContext>(Key, (sp, _) => sp.GetRequiredService<SharedHaContext>().HaContext);
            return services;
        }
    }
}
