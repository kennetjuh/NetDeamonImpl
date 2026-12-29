using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class WasHal : AreaBase
{
    private readonly LightEntity light;

    public WasHal(IHaContext haContext, IScheduler scheduler, ILogger<Badkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.Washal;
        lightControl.AddMaxWhiteLight(light);

        SubscribeToButtons(ButtonAreas.Washal);
        SubscribeToHouseMotion([light]);        
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        DefaultMotionManualButton([light]);

        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.WashalDark, Settings.BrightnessByDaylight.WashalBright);
    }

    public override void MotionCleared(string entityId)
    {
        DefaultMotionCleared([light]);
    }

    public override void MotionDetected(string entityId)
    {
        DefaultMotionDetected([light], Settings.BrightnessFixed.MotionWashal);
    }
}
