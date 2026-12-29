using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class SlaapkamerKen : AreaBase
{
    private readonly LightEntity light;

    public SlaapkamerKen(IHaContext haContext, IScheduler scheduler, ILogger<SlaapkamerKen> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.SlaapkamerKen;

        SubscribeToButtons(ButtonAreas.SlaapkamerKen);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.SlaapkamerKenDark, Settings.BrightnessByDaylight.SlaapkamerKenBright);
    }
}
