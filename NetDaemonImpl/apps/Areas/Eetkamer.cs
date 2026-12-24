using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Eetkamer : AreaBase
{
    private readonly LightEntity light;
    private const double minBrightness = 20;
    private const double maxBrightness = 200;

    public Eetkamer(IHaContext haContext, IScheduler scheduler, ILogger<Eetkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.Eetkamer;
        lightControl.AddMaxWhiteLight(light);

        SubscribeToHouseMotion([light]);
        SubscribeToSetting(Settings.Christmas.Mode, on =>
        {
            if (on)
            {
                MotionLightsOff([light]);
            }
        });
        SubscribeToButtons(ButtonAreas.Eetkamer);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        DefaultMotionManualButton([light]);

        lightControl.ButtonDefaultLuxBased(buttonEvent.Event, light, minBrightness, maxBrightness);

    }

    public override void MotionCleared(string entityId)
    {
        DefaultMotionCleared([light]);
    }

    public override void MotionDetected(string entityId)
    {
        // No motion light during Christmas
        if (!_settingsProvider.Get(Settings.Christmas.Mode))
        {
            DefaultMotionDetected([light], Settings.Motion.BrightnessEetkamer);
        }
    }
}
