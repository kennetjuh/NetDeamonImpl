using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas
{
    [NetDaemonApp]
    public class Rommelkamer : AreaBase
    {
        private readonly LightEntity light;

        public Rommelkamer(IHaContext haContext, IScheduler scheduler, ILogger<Rommelkamer> logger,
            ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
            : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
        {
            light = _entities.Light.Rommelkamer;

            SubscribeToButtons(ButtonAreas.Rommelkamer);
        }

        public override void ButtonPressed(ButtonEvent buttonEvent)
        {
            ButtonByDaylight(buttonEvent, light, Settings.BrightnessByDaylight.RommelkamerDark, Settings.BrightnessByDaylight.RommelkamerBright);
        }
    }
}
