using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Reactive.Testing;
using Moq;
using NetDaemon.Client;
using NetDaemonImpl.apps;
using NetDaemonImpl.Extensions;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using NetDaemonInterface.Observable;
using System.Reactive.Concurrency;
using System.Text.Json;

namespace NetDaemonTest.Apps.Helpers;

public class TestContext : IServiceProvider
{
    /// <summary>
    /// A TestScheduler starts at year 1. Start at a real date, so code that compares with
    /// DateTime.MinValue behaves as in production.
    /// </summary>
    public static TestScheduler CreateScheduler()
    {
        var scheduler = new TestScheduler();
        scheduler.AdvanceTo(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero).UtcTicks);
        return scheduler;
    }

    private readonly IServiceCollection _serviceCollection = new ServiceCollection();
    private readonly IServiceProvider _serviceProvider;

    public TestContext()
    {
        _serviceCollection.AddGeneratedCode();
        _serviceCollection.AddHomeAssistantGenerated();
        _serviceCollection.AddSingleton(_ => new HaContextMock(MockBehavior.Strict));
        _serviceCollection.AddTransient<IHaContext>(s => s.GetRequiredService<HaContextMock>().Object);
        _serviceCollection.AddSingleton(_ => CreateScheduler());
        _serviceCollection.AddTransient<IScheduler>(s => s.GetRequiredService<TestScheduler>());
        _serviceCollection.AddKeyedTransient<IScheduler>(SharedScheduler.Key, (s, _) => s.GetRequiredService<TestScheduler>());

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<HousePictureApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<HousePictureApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NotificationActionsApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NotificationActionsApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<TestApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<TestApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<SleepTimerApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<SleepTimerApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<HeatingModeApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<HeatingModeApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<HouseStateApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<HouseStateApp>>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<HeatingQuestionsApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<HeatingQuestionsApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<PresenceSimulationApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<PresenceSimulationApp>>>().Object);
        // Every random time is exactly in the middle of its range
        _serviceCollection.AddSingleton<Random>(new MiddleRandom());

        _serviceCollection.AddSingleton(_ => new Mock<IDelayProvider>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IDelayProvider>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ILightControl>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILightControl>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ILuxBasedBrightness>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILuxBasedBrightness>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<INotify>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<INotify>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<IHouseNotificationImageCreator>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IHouseNotificationImageCreator>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ISettingsProvider>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ISettingsProvider>>().Object);

        _serviceCollection.AddScoped(_ => new Mock<IButtonEvents>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IButtonEvents>>().Object);

        _serviceCollection.AddScoped(_ => new Mock<IDayNightEvents>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IDayNightEvents>>().Object);

        _serviceCollection.AddScoped(_ => new Mock<IHouseStateEvents>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IHouseStateEvents>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<IHomeAssistantRunner>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IHomeAssistantRunner>>().Object);

        _serviceCollection.AddSingleton(_ =>
        {
            var mock = new Mock<ITriggerManager>();
            mock.Setup(x => x.RegisterTrigger(It.IsAny<object>()))
                .Returns(System.Reactive.Linq.Observable.Empty<JsonElement>());
            return mock;
        });
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ITriggerManager>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<IFrigateClient>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IFrigateClient>>().Object);

        _serviceCollection.AddSingleton(_ =>
        {
            var mock = new Mock<IThinginoClient>(MockBehavior.Strict);
            mock.Setup(x => x.Connect(It.IsAny<string>()));
            return mock;
        });
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IThinginoClient>>().Object);

        _serviceCollection.AddSingleton(Options.Create(new ThinginoSettings()));

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<RadioApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<RadioApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<ScootmobielApp>>());
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<CardSettingsApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<ScootmobielApp>>>().Object);
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<CardSettingsApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<AlarmApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<AlarmApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<IAlarmImageCreator>(MockBehavior.Strict));
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<IAlarmImageCreator>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<WasteReminderApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<WasteReminderApp>>>().Object);
        _serviceCollection.AddSingleton<WasteCalendarFake>();
        _serviceCollection.AddTransient<IWasteCalendar>(s => s.GetRequiredService<WasteCalendarFake>());

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<VacuumApp>>());
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<PrinterApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<VacuumApp>>>().Object);
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<PrinterApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<FrigateReviewApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<FrigateReviewApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<KidsBedReminderApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<KidsBedReminderApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<SpeakerVolumeApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<SpeakerVolumeApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<MotionSensorResetApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<MotionSensorResetApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<DiscoApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<DiscoApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Woonkamer>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Woonkamer>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Veranda>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Veranda>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Washal>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Washal>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerDamon>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerDamon>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<DoorbellApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<DoorbellApp>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<CameraControlApp>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<CameraControlApp>>>().Object);

        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Badkamer>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Badkamer>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Eetkamer>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Eetkamer>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Garage>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Garage>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.HalBoven>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.HalBoven>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Inkom>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Inkom>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Kelder>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Kelder>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Keuken>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Keuken>>>().Object);
        //_serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.KippenHok>>());
        //_serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.KippenHok>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.Rommelkamer>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.Rommelkamer>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerCaitlyn>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerCaitlyn>>>().Object);
        _serviceCollection.AddSingleton(_ => new Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerKen>>());
        _serviceCollection.AddTransient(s => s.GetRequiredService<Mock<ILogger<NetDaemonImpl.apps.Areas.SlaapkamerKen>>>().Object);

        _serviceProvider = _serviceCollection.BuildServiceProvider();
    }

    public object? GetService(Type serviceType) => _serviceProvider.GetService(serviceType);

    public T GetApp<T>() => ActivatorUtilities.GetServiceOrCreateInstance<T>(_serviceProvider);

    public Entities Entities => this.GetRequiredService<Entities>();
    public HaContextMock HaMock => this.GetRequiredService<HaContextMock>();
}

public class MiddleRandom : Random
{
    public override double NextDouble() => 0.5;
}
