using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Halboven : AreaBase
{
    private readonly LightEntity light;
    private readonly LightEntity light1;

    public Halboven(IHaContext haContext, IScheduler scheduler, ILogger<Halboven> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.HalBoven;
        light1 = _entities.Light.HalBovenZij;        

        SubscribeToButtons(ButtonAreas.HalBoven);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.HalBovenDark, Settings.BrightnessByDaylight.HalBovenBright);
        ButtonByDaylight(buttonEvent, light1, Settings.BrightnessByDaylight.HalBovenDark, Settings.BrightnessByDaylight.HalBovenBright);
    }
}
