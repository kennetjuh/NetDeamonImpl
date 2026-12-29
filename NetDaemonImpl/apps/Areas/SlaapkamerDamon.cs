using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class SlaapkamerDamon : AreaBase
{
    private readonly LightEntity light;

    public SlaapkamerDamon(IHaContext haContext, IScheduler scheduler, ILogger<SlaapkamerDamon> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.SlaapkamerDamon;

        SubscribeToButtons(ButtonAreas.SlaapkamerDamon);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.SlaapkamerDamonDark, Settings.BrightnessByDaylight.SlaapkamerDamonBright);
    }
}
