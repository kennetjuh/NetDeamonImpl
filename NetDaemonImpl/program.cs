using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetDaemon.Extensions.Logging;
using NetDaemon.Extensions.Scheduler;
using NetDaemon.Extensions.Tts;
using NetDaemon.Runtime;
using NetDaemonImpl;
using NetDaemonImpl.IObservable;
using NetDaemonImpl.Modules;
using NetDaemonImpl.Modules.Notify;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using NetDaemonInterface.Observable;
using System.Reflection;

/*
 * Regenerate HomeAssistantGenerated.cs and ButtonsGenerated.cs, from the root of the solution:
 *   dotnet run --project Generate
 * The version of nd-codegen is in .config/dotnet-tools.json. Keep it equal to the NetDaemon packages.
 */

try
{
    Console.WriteLine("Starting v4.148");
    await Host.CreateDefaultBuilder(args)
        .UseNetDaemonAppSettings()
        .UseNetDaemonDefaultLogging()
        .UseNetDaemonRuntime()
        .UseNetDaemonTextToSpeech()
        .ConfigureServices((hostContext, services) =>
        {
            services
                .AddAppsFromAssembly(Assembly.GetExecutingAssembly())
                .AddNetDaemonStateManager()
                .AddNetDaemonScheduler();
            // Bind Frigate settings from configuration
            services.Configure<FrigateSettings>(hostContext.Configuration.GetSection("Frigate"));
            services.Configure<ThinginoSettings>(hostContext.Configuration.GetSection("Thingino"));
            SharedHaContext.AddSharedHaContext(services);
            services.AddKeyedSingleton<IScheduler>(SharedScheduler.Key, (sp, _) =>
                SharedScheduler.Create(DefaultScheduler.Instance, sp.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SharedScheduler))));
            services.AddKeyedSingleton<IScheduler>(SharedScheduler.CameraKey, (sp, _) =>
                SharedScheduler.Create(NewThreadScheduler.Default, sp.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SharedScheduler))));
            services.AddSingleton(Random.Shared);
            services.AddSingleton<IDelayProvider, DelayProvider>();
            services.AddSingleton<ILightControl, LightControl>();
            services.AddSingleton<ILuxBasedBrightness, LuxBasedBrightness>();
            services.AddSingleton<INotify, Notify>();
            services.AddSingleton<IHouseNotificationImageCreator, HouseNotificationImageCreator>();
            services.AddSingleton<ISettingsProvider, SettingsProvider>();
            services.AddSingleton<IWasteCalendar, WasteCalendar>();
            services.AddSingleton<IButtonEvents, ButtonEvents>();
            services.AddSingleton<IHouseStateEvents, HouseStateEvents>();
            services.AddSingleton<IDayNightEvents, DayNightEvents>();
            services.AddSingleton<IFrigateClient, FrigateClient>();
            services.AddSingleton<IAlarmImageCreator, AlarmImageCreator>();
            services.AddSingleton<ISshCommandRunner, SshCommandRunner>();
            services.AddSingleton<IThinginoClient, ThinginoClient>();
        })
        .Build()
        .RunAsync()
        .ConfigureAwait(false);
}
catch (Exception e)
{
    Console.WriteLine($"Failed to start host... {e}");
    throw;
}