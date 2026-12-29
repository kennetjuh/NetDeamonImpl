using Microsoft.Extensions.DependencyInjection;
using Microsoft.Reactive.Testing;
using Moq;
using NetDaemonInterface;
using NetDaemonInterface.Observable;

namespace NetDaemonTest.Apps.Helpers;

public class TestBase
{
    public TestContext Context = new();
    private readonly ToggleDefaults _toggles = new();

    private readonly BrightnessDefaults _brightness = new();

    public TestBase()
    {
        _toggles.Apply(SettingsProviderMock);
        _brightness.Apply(SettingsProviderMock);
    }

    /// <summary>Changes a setting of the page Brightness, before or after the app starts.</summary>
    protected void SetBrightness(NumberSetting setting, double value) => _brightness.Set(setting, value);

    /// <summary>Changes a behaviour toggle, before or after the app starts. Call it after ResetAllMocks.</summary>
    protected void SetToggle(ToggleSetting toggle, bool value) => _toggles.Set(toggle, value);

    public Entities Entities => Context.GetRequiredService<Entities>();
    public HaContextMock HaMock => Context.GetRequiredService<HaContextMock>();
    public TestScheduler Scheduler => Context.GetRequiredService<TestScheduler>();
    public Mock<IDelayProvider> DelayProviderMock => Context.GetRequiredService<Mock<IDelayProvider>>();
    public Mock<ILightControl> LightControlMock => Context.GetRequiredService<Mock<ILightControl>>();
    public Mock<ILuxBasedBrightness> LuxBasedBrightnessMock => Context.GetRequiredService<Mock<ILuxBasedBrightness>>();
    public Mock<INotify> NotifyMock => Context.GetRequiredService<Mock<INotify>>();
    public Mock<IHouseNotificationImageCreator> HouseNotificationImageCreatorMock => Context.GetRequiredService<Mock<IHouseNotificationImageCreator>>();
    public WasteCalendarFake Waste => Context.GetRequiredService<WasteCalendarFake>();
    public Mock<ISettingsProvider> SettingsProviderMock => Context.GetRequiredService<Mock<ISettingsProvider>>();
    public Mock<IDayNightEvents> DayNightEventsMock => Context.GetRequiredService<Mock<IDayNightEvents>>();
    public Mock<IButtonEvents> DeconzButtonEventsMock => Context.GetRequiredService<Mock<IButtonEvents>>();
    public Mock<IHouseStateEvents> HouseStateEventsMock => Context.GetRequiredService<Mock<IHouseStateEvents>>();
    public Mock<ITriggerManager> TriggerManagerMock => Context.GetRequiredService<Mock<ITriggerManager>>();
    public Mock<IFrigateClient> FrigateClientMock => Context.GetRequiredService<Mock<IFrigateClient>>();
    public Mock<IThinginoClient> ThinginoClientMock => Context.GetRequiredService<Mock<IThinginoClient>>();
    public Mock<IAlarmImageCreator> AlarmImageCreatorMock => Context.GetRequiredService<Mock<IAlarmImageCreator>>();

    internal virtual void VerifyAllMocks()
    {
        HaMock.VerifyAll();
        DelayProviderMock.VerifyAll();
        LightControlMock.VerifyAll();
        LuxBasedBrightnessMock.VerifyAll();
        NotifyMock.VerifyAll();
        HouseNotificationImageCreatorMock.VerifyAll();
        SettingsProviderMock.VerifyAll();
        DayNightEventsMock.VerifyAll();
        DeconzButtonEventsMock.VerifyAll();
        HouseStateEventsMock.VerifyAll();
        FrigateClientMock.VerifyAll();
        ThinginoClientMock.VerifyAll();
    }

    internal virtual void ResetAllMocks()
    {
        HaMock.Reset();
        DelayProviderMock.Reset();
        LightControlMock.Reset();
        LuxBasedBrightnessMock.Reset();
        NotifyMock.Reset();
        HouseNotificationImageCreatorMock.Reset();
        SettingsProviderMock.Reset();
        _toggles.Apply(SettingsProviderMock);
        _brightness.Apply(SettingsProviderMock);
        DayNightEventsMock.Reset();
        DeconzButtonEventsMock.Reset();
        HouseStateEventsMock.Reset();
        FrigateClientMock.Reset();
        ThinginoClientMock.Reset();
    }
}