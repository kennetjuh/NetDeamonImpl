using NetDaemonInterface;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Veranda : AreaBase
{
    private readonly LightEntity light;
    private bool onByMotion;

    public Veranda(IHaContext haContext, IScheduler scheduler, ILogger<Badkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        light = _entities.Light.LightVeranda;

        SubscribeToMotionSensor(_entities.BinarySensor.MotionVeranda);
        SubscribeToSetting(Settings.Motion.VerandaLight, MotionLightChanged);
    }

    public override void MotionCleared(string entityId)
    {
        // Without the motion light the wall switch decides
        if (!_settingsProvider.Get(Settings.Motion.VerandaLight))
        {
            return;
        }
        StartAfterTask(delayProvider.MotionClear, LightOff);
    }

    private void LightOff()
    {
        onByMotion = false;
        lightControl.SetLight(light, 0);
    }

    private void MotionLightChanged(bool enabled)
    {
        if (enabled)
        {
            return;
        }
        StopAfterTask();
        if (onByMotion)
        {
            LightOff();
        }
    }

    public override void MotionDetected(string entityId)
    {
        StopAfterTask();

        //Only trigger when night
        if (Helper.GetDayNightState(_entities) == DayNightEnum.Night && _settingsProvider.Get(Settings.Motion.VerandaLight))
        {
            onByMotion = true;
            lightControl.SetLight(light, 1);
        }
    }
}
