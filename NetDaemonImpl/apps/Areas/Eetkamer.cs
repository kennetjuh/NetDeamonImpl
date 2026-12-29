using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

/// <summary>The light only reacts to the button, not to motion.</summary>
[NetDaemonApp]
public class Eetkamer : AreaBase
{
    private readonly LightEntity light;

    public Eetkamer(IHaContext haContext, IScheduler scheduler, ILogger<Eetkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.Eetkamer;
        lightControl.AddMaxWhiteLight(light);

        SubscribeToButtons(ButtonAreas.Eetkamer);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.EetkamerDark, Settings.BrightnessByDaylight.EetkamerBright);
    }
}
