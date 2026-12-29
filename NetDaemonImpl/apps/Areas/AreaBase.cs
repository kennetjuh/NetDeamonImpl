using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Threading;

namespace NetDaemonImpl.apps.Areas
{
    public abstract class AreaBase : MyNetDaemonBaseApp
    {
        protected readonly IDelayProvider delayProvider;
        protected readonly ILightControl lightControl;
        protected readonly IButtonEvents buttonEvents;
        private readonly IHouseStateEvents houseStateEvents;

        internal AreaModeEnum mode = AreaModeEnum.Idle;
        private readonly SerialDisposable afterTask = new();
        private readonly SerialDisposable runTask = new();

        public AreaBase(IHaContext haContext, IScheduler scheduler, ILogger logger, ISettingsProvider settingsProvider, IDelayProvider delayProvider, ILightControl lightControl, IButtonEvents deconzButtonEvents, IHouseStateEvents houseStateEvents) :
            base(haContext, scheduler, logger, settingsProvider)
        {
            this.delayProvider = delayProvider;
            this.lightControl = lightControl;
            this.buttonEvents = deconzButtonEvents;
            this.houseStateEvents = houseStateEvents;
        }

        /// <summary>
        /// The after task is designed for an action that needs to be executed after a delay.
        /// Starting a new after task will stop the currently running task
        /// </summary>
        /// <param name="Delay">The delay</param>
        /// <param name="action">The action</param>
        protected internal void StartAfterTask(TimeSpan Delay, Action action)
        {
            afterTask.Disposable = _scheduler.Schedule(Delay, action);
        }

        /// <summary>
        /// The RunTask is used to execute longer running tasks without blocking the return
        /// Starting a new run task will stop the currently running task
        /// </summary>
        /// <param name="action">The action; it should stop when the token is cancelled</param>
        protected internal void StartRunTask(Action<CancellationToken> action)
        {
            var cancel = new CancellationDisposable();
            // Cancel first, then remove the scheduled action
            runTask.Disposable = new CompositeDisposable(cancel, _scheduler.Schedule(() =>
            {
                try
                {
                    action(cancel.Token);
                }
                catch (OperationCanceledException)
                {
                    // Stopped
                }
            }));
        }

        /// <summary>
        /// Stops the currently running AfterTask
        /// </summary>
        protected internal void StopAfterTask()
        {
            afterTask.Disposable = Disposable.Empty;
        }

        /// <summary>
        /// Stops the currently running RunTask
        /// </summary>
        protected internal void StopRunTask()
        {
            runTask.Disposable = Disposable.Empty;
        }

        public void ResetMotionState()
        {
            StopAfterTask();
            mode = AreaModeEnum.Idle;
        }

        /// <summary>Calls ButtonPressed for every button in the area. ButtonAreas is generated from Home Assistant.</summary>
        public void SubscribeToButtons(ButtonArea area)
        {
            SubscribeToShared(buttonEvents.Event.Where(x => area.Contains(x.Button)), ButtonPressed);
        }

        public void SubscribeToMotionSensor(BinarySensorEntity motionSensor)
        {
            motionSensor.StateChanges()
            .Subscribe(x =>
            {
                if (x.New?.State == "on")
                {
                    MotionDetected(motionSensor.EntityId);
                }
                else if (x.New?.State == "off")
                {
                    MotionCleared(motionSensor.EntityId);
                }
            });
        }

        public void SubscribeToOpenCloseSensor(BinarySensorEntity openCloseSensor)
        {
            openCloseSensor.StateChanges()
            .Subscribe(x =>
            {
                bool isOpen = x.New?.State == "on";
                OpenCloseChanged(openCloseSensor.EntityId, isOpen);
            });
        }

        public virtual void MotionCleared(string MotionSensor) { }

        /// <inheritdoc/>
        public virtual void MotionDetected(string MotionSensor) { }

        public virtual void OpenCloseChanged(string entityId, bool isOpen) { }

        protected void DefaultMotionManualButton(List<LightEntity> lightEntities)
        {
            StopAfterTask();
            // Button press will always trigger Manual mode
            mode = AreaModeEnum.Manual;
            StartAfterTask(delayProvider.ManualOffTimeout, () =>
            {
                if (lightEntities.All(x => x.IsOff()))
                {
                    mode = AreaModeEnum.Idle;
                }
            });
        }

        /// <summary>The default button behaviour. A single press turns the light on between dark and bright, by the daylight.</summary>
        protected void ButtonByDaylight(ButtonEvent buttonEvent, LightEntity light, NumberSetting dark, NumberSetting bright) =>
            lightControl.ButtonDefaultLuxBased(buttonEvent.Event, light, _settingsProvider.Get(dark), _settingsProvider.Get(bright));

        protected void DefaultMotionDetected(List<LightEntity> lightEntities, NumberSetting brightnessSetting)
        {
            if (mode != AreaModeEnum.Manual)
            {
                StopAfterTask();
            }

            //Only trigger on Motion when the Area is in idle
            if (Helper.GetHouseState(_entities) == HouseStateEnum.Home && Helper.GetDayNightState(_entities) == DayNightEnum.Night && mode == AreaModeEnum.Idle
                && _settingsProvider.Get(Settings.Motion.LightsIndoors))
            {
                mode = AreaModeEnum.Motion;
                var brightness = _settingsProvider.Get(brightnessSetting);
                foreach (var light in lightEntities)
                {
                    if (brightness < 1 && brightness > 0)
                    {
                        lightControl.SetLightRgb(light, brightness * 255, [255, 255, 60]);
                    }
                    else
                    {
                        lightControl.SetLight(light, brightness);
                    }
                }
            }
        }

        protected void DefaultMotionCleared(List<LightEntity> lightEntities)
        {
            //Only create the after for motion cleared when the Area mode is Motion
            if (mode == AreaModeEnum.Motion)
            {
                StartAfterTask(delayProvider.MotionClear, () => MotionLightsOff(lightEntities));
            }
        }

        /// <summary>Turns the lights off now when motion turned them on; lights turned on with a button stay on.</summary>
        protected void MotionLightsOff(List<LightEntity> lightEntities)
        {
            if (mode != AreaModeEnum.Motion)
            {
                return;
            }
            ResetMotionState();
            foreach (var light in lightEntities)
            {
                lightControl.SetLight(light, 0);
            }
        }

        public virtual void ButtonPressed(ButtonEvent buttonEvent) { }

        public override void Dispose()
        {
            afterTask.Dispose();
            runTask.Dispose();
            base.Dispose();
        }

        /// <summary>Motion in the house. The lights are the ones that go off when the motion lights are turned off.</summary>
        protected void SubscribeToHouseMotion(List<LightEntity> lightEntities)
        {
            SubscribeToSetting(Settings.Motion.LightsIndoors, on =>
            {
                if (!on)
                {
                    MotionLightsOff(lightEntities);
                }
            });
            SubscribeToMotionSensor(_entities.BinarySensor.MotionInkom);
            SubscribeToMotionSensor(_entities.BinarySensor.MotionKeuken);
            SubscribeToMotionSensor(_entities.BinarySensor.MotionEetkamer);
            SubscribeToShared(houseStateEvents.Event, _ => ResetMotionState());
            // This press turns the lights off outside the area: without a reset the area could stay in manual mode
            SubscribeToShared(buttonEvents.Event.Where(HouseStateApp.IsBankSinglePress), _ => ResetMotionState());
        }
    }
}
