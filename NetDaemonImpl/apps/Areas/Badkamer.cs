using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Badkamer : AreaBase
{
    private readonly LightEntity light;
    private readonly LightEntity nis;

    public Badkamer(IHaContext haContext, IScheduler scheduler, ILogger<Badkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.LightBadkamer;
        nis = _entities.Light.LightBadkamerNis;

        SubscribeToButtons(ButtonAreas.Badkamer);
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        if (buttonEvent.Event == ButtonEventType.Single && (nis.IsOn() || light.IsOn()))
        {
            lightControl.SetLight(nis, 0);
            lightControl.SetLight(light, 0);
        }
        else
        {
            lightControl.SetLight(nis, _settingsProvider.Get(Settings.BrightnessFixed.RoomButtonBadkamerNis));
            ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.BadkamerDark, Settings.BrightnessByDaylight.BadkamerBright);
        }
    }
}
