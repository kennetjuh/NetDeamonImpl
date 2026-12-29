using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Inkom : AreaBase
{
    private readonly LightEntity light;

    public Inkom(IHaContext haContext, IScheduler scheduler, ILogger<Inkom> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.Inkom;
        lightControl.AddMaxWhiteLight(light);

        SubscribeToHouseMotion([light]);
        SubscribeToButtons(ButtonAreas.Inkom);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        DefaultMotionManualButton([light]);

        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.InkomDark, Settings.BrightnessByDaylight.InkomBright);
    }

    public override void MotionCleared(string entityId)
    {
        DefaultMotionCleared([light]);
    }

    public override void MotionDetected(string entityId)
    {
        DefaultMotionDetected([light], Settings.BrightnessFixed.MotionInkom);
    }
}
