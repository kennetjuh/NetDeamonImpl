using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;

namespace NetDaemonImpl.apps
{
    [NetDaemonApp]
    public class HouseApp : MyNetDaemonBaseApp
    {
        /// <summary>Brightness of the Eiland light in Awake.</summary>
        public const double EilandAwakeBrightness = 50;

        private readonly ILightControl lightControl;
        private readonly SwitchEntity[] christmasPlugs;

        public HouseApp(IHaContext haContext, IScheduler scheduler, ILogger<HouseApp> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IDayNightEvents dayNightEvents, IHouseStateEvents houseStateEvents)
            : base(haContext, scheduler, logger, settingsProvider)
        {
            this.lightControl = lightControl;
            christmasPlugs = [_entities.Switch.Kerstboom, _entities.Switch.PlugKerst2, _entities.Switch.PlugKerst3];

            _haContext.RegisterServiceCallBack<ChangeHouseStateData>("ChangeHouseState", (x) =>
            {
                if (Enum.TryParse<HouseStateEnum>(x.state, out var state))
                {
                    var button = new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue);
                    if (state == HouseStateEnum.Holiday)
                    {
                        // Leaving for a longer time: also arm the alarm and set the heating to away.
                        // Published, so AlarmApp and AwayHeatingApp get it too; this app handles it like a button.
                        houseStateEvents.Publish(new HouseStateEvent(state, button, ArmAlarm: true));
                    }
                    else
                    {
                        HandleHouseState(new HouseStateEvent(state, button));
                    }
                }
            });


            SubscribeToShared(houseStateEvents.Event, HandleHouseState);
            //HandleHouseState(new HouseStateEvent(Helper.GetHouseState(_entities), new(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

            SubscribeToSetting(Settings.Christmas.Mode, ChristmasChanged);

            SubscribeToShared(deconzButtonEvents.Event.Where(IsBankSinglePress), _ => RestOff());

            SubscribeToShared(dayNightEvents.DayNightEvent, HandleDayNight);
            HandleDayNight(new DayNightEvent(Helper.GetDayNightState(_entities)));
        }

        private void HandleDayNight(DayNightEvent x)
        {
            switch (x.State)
            {
                case DayNightEnum.Day:
                    Day();
                    break;
                case DayNightEnum.Night:
                    Night();
                    break;
                default:
                    throw new NotImplementedException();
            }
        }


        record ChangeHouseStateData(string state);

        private void HandleHouseState(HouseStateEvent x)
        {
            switch (x.State)
            {
                case HouseStateEnum.Awake:
                    Awake(x.button);
                    break;
                case HouseStateEnum.Away:
                    Away(x.button);
                    break;
                case HouseStateEnum.Sleeping:
                    Sleeping(x.button);
                    break;
                case HouseStateEnum.Holiday:
                    Holiday(x.button);
                    break;
                default:
                    throw new NotImplementedException();
            }
        }

        /// <summary>On: like Awake, only while the house is awake. Off: one last time off, after that the plugs are left alone.</summary>
        private void ChristmasChanged(bool on)
        {
            if (on && Helper.GetHouseState(_entities) != HouseStateEnum.Awake)
            {
                return;
            }
            foreach (var plug in christmasPlugs)
            {
                if (on)
                {
                    plug.TurnOn();
                }
                else
                {
                    plug.TurnOff();
                }
            }
        }

        private void Night()
        {
            lightControl.SetLight(_entities.Light.WandlampVoordeur, 1);
        }

        private void Day()
        {
            lightControl.SetLight(_entities.Light.WandlampVoordeur, 0);
        }


        public void Awake(ButtonEvent buttonEvent)
        {
            _logger.LogInformation("Awake");
            _entities.InputText.Housestate.SetValue(HouseStateEnum.Awake.ToString());

            var actions = AwayAction();

            if (buttonEvent.Button == ButtonAreas.House.Inkom && (_scheduler.Now.UtcDateTime - buttonEvent.previousEvent) > TimeSpan.FromSeconds(2))
            {
                actions.AddOrUpdate(_entities.Light.Inkom.EntityId, () => lightControl.SetLight(_entities.Light.Inkom, 10));
            }
            actions.AddOrUpdate(_entities.Light.LightKeukenEiland.EntityId, () => lightControl.SetLight(_entities.Light.LightKeukenEiland, EilandAwakeBrightness));
            actions.AddOrUpdate(_entities.Light.WoonkamerNis.EntityId, () => lightControl.SetLight(_entities.Light.WoonkamerNis, 10));

            actions.AddOrUpdate(_entities.Switch.PlugWoonkamerKast.EntityId, () => _entities.Switch.PlugWoonkamerKast.TurnOn());

            if (_settingsProvider.Get(Settings.Christmas.Mode))
            {
                foreach (var plug in christmasPlugs)
                {
                    actions.AddOrUpdate(plug.EntityId, () => plug.TurnOn());
                }
            }

            actions.ExecuteActions();
        }

        public void Away(ButtonEvent buttonEvent)
        {
            _logger.LogInformation("Away");
            _entities.InputText.Housestate.SetValue(HouseStateEnum.Away.ToString());

            AwayAction().ExecuteActions();
        }

        private ActionCollection AwayAction()
        {
            var actionCollection = new ActionCollection();
            actionCollection.AddOrUpdate(_entities.Light.WoonkamerBank.EntityId, () => lightControl.SetLight(_entities.Light.WoonkamerBank, 0));
            actionCollection.AddOrUpdate(_entities.Light.WoonkamerBureau.EntityId, () => lightControl.SetLight(_entities.Light.WoonkamerBureau, 0));
            actionCollection.AddOrUpdate(_entities.Light.WoonkamerNis.EntityId, () => lightControl.SetLight(_entities.Light.WoonkamerNis, 0));

            actionCollection.AddOrUpdate(_entities.Light.LightKeuken.EntityId, () => lightControl.SetLight(_entities.Light.LightKeuken, 0));
            actionCollection.AddOrUpdate(_entities.Light.LightKeukenEiland.EntityId, () => lightControl.SetLight(_entities.Light.LightKeukenEiland, 0));

            actionCollection.AddOrUpdate(_entities.Light.Eetkamer.EntityId, () => lightControl.SetLight(_entities.Light.Eetkamer, 0));

            actionCollection.AddOrUpdate(_entities.Light.Inkom.EntityId, () => lightControl.SetLight(_entities.Light.Inkom, 0));

            actionCollection.AddOrUpdate(_entities.Light.Washal.EntityId, () => lightControl.SetLight(_entities.Light.Washal, 0));


            actionCollection.AddOrUpdate(_entities.Light.LightBadkamer.EntityId, () => lightControl.SetLight(_entities.Light.LightBadkamer, 0));
            actionCollection.AddOrUpdate(_entities.Light.LightBadkamerNis.EntityId, () => lightControl.SetLight(_entities.Light.LightBadkamerNis, 0));

            actionCollection.AddOrUpdate(_entities.Switch.PlugKelder.EntityId, () => _entities.Switch.PlugKelder.TurnOff());
            actionCollection.AddOrUpdate(_entities.Switch.PlugWoonkamerKast.EntityId, () => _entities.Switch.PlugWoonkamerKast.TurnOff());

            actionCollection.AddOrUpdate(_entities.Light.HalBoven.EntityId, () => lightControl.SetLight(_entities.Light.HalBoven, 0));
            actionCollection.AddOrUpdate(_entities.Light.HalBovenZij.EntityId, () => lightControl.SetLight(_entities.Light.HalBovenZij, 0));
            actionCollection.AddOrUpdate(_entities.Light.SlaapkamerCaitlyn.EntityId, () => lightControl.SetLight(_entities.Light.SlaapkamerCaitlyn, 0));
            actionCollection.AddOrUpdate(_entities.Light.SlaapkamerDamon.EntityId, () => lightControl.SetLight(_entities.Light.SlaapkamerDamon, 0));
            actionCollection.AddOrUpdate(_entities.Light.SlaapkamerKen.EntityId, () => lightControl.SetLight(_entities.Light.SlaapkamerKen, 0));
            actionCollection.AddOrUpdate(_entities.Light.Rommelkamer.EntityId, () => lightControl.SetLight(_entities.Light.Rommelkamer, 0));

            actionCollection.AddOrUpdate(_entities.Light.LightVeranda.EntityId, () => lightControl.SetLight(_entities.Light.LightVeranda, 0));
            actionCollection.AddOrUpdate(_entities.Light.SfeerGarage.EntityId, () => lightControl.SetLight(_entities.Light.SfeerGarage, 0));
            actionCollection.AddOrUpdate(_entities.Light.LightGarageLinks.EntityId, () => lightControl.SetLight(_entities.Light.LightGarageLinks, 0));
            actionCollection.AddOrUpdate(_entities.Light.LightGarageRechts1.EntityId, () => lightControl.SetLight(_entities.Light.LightGarageRechts1, 0));
            actionCollection.AddOrUpdate(_entities.Light.LightGarageRechts2.EntityId, () => lightControl.SetLight(_entities.Light.LightGarageRechts2, 0));

            actionCollection.AddOrUpdate(_entities.Light.Printhoek.EntityId, () => _entities.Light.Printhoek.TurnOff());

            if (_settingsProvider.Get(Settings.Christmas.Mode))
            {
                foreach (var plug in christmasPlugs)
                {
                    actionCollection.AddOrUpdate(plug.EntityId, () => plug.TurnOff());
                }
            }

            return actionCollection;
        }

        /// <summary>A single press on the Bank button: the Woonkamer app sets its own lights, the rest of the house goes off.</summary>
        internal static bool IsBankSinglePress(ButtonEvent x) => x.Button == ButtonAreas.Woonkamer.Bank && x.Event == ButtonEventType.Single;

        /// <summary>
        /// Everything off that Awake turns off, and the Eiland light on like in Awake. The house state does not change.
        /// The christmas plugs stay as they are, like in Awake.
        /// </summary>
        private void RestOff()
        {
            _logger.LogInformation("Bank button: rest of the lights off");
            var actions = AwayAction();

            actions.AddOrUpdate(_entities.Light.LightKeukenEiland.EntityId, () => lightControl.SetLight(_entities.Light.LightKeukenEiland, EilandAwakeBrightness));

            // Set by the Woonkamer app
            actions.Delete(_entities.Light.WoonkamerNis.EntityId);
            actions.Delete(_entities.Light.WoonkamerBank.EntityId);
            actions.Delete(_entities.Light.WoonkamerBureau.EntityId);
            actions.Delete(_entities.Light.Printhoek.EntityId);
            actions.Delete(_entities.Switch.PlugWoonkamerKast.EntityId);

            foreach (var plug in christmasPlugs)
            {
                actions.Delete(plug.EntityId);
            }

            actions.ExecuteActions();
        }

        public void Sleeping(ButtonEvent buttonEvent)
        {
            _logger.LogInformation("Sleeping");
            _entities.InputText.Housestate.SetValue(HouseStateEnum.Sleeping.ToString());

            var actions = AwayAction();

            actions.AddOrUpdate(_entities.Light.SlaapkamerKen.EntityId, () => lightControl.SetLight(_entities.Light.SlaapkamerKen, 1));

            actions.ExecuteActions();

            // Turned off for one evening, for example for a film
            if (!_settingsProvider.Get(Settings.Motion.Lights))
            {
                _services.InputBoolean.TurnOn(ServiceTarget.FromEntity(Settings.Motion.Lights.EntityId));
            }
        }

        public void Holiday(ButtonEvent buttonEvent)
        {
            _logger.LogInformation("Holiday");
            _entities.InputText.Housestate.SetValue(HouseStateEnum.Holiday.ToString());

            AwayAction().ExecuteActions();
        }
    }
}
