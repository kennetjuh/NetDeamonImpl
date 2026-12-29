using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using NetDaemonInterface.Observable;
using System.Linq;
using System.Reactive.Subjects;

namespace NetDaemonImpl.IObservable
{
    public class DayNightEvents : IDayNightEvents
    {
        private readonly ILogger<DayNightEvents> logger;
        private readonly Entities entities;
        private readonly SunEntity SunEntity;
        private readonly Subject<DayNightEvent> _subject = new();
        /// <summary>The state NetDaemon last wrote or saw, to tell a change by hand from its own change.</summary>
        private DayNightEnum? _known;
        private readonly ILuxBasedBrightness luxBasedBrightness;
        private readonly ISettingsProvider settingsProvider;

        public IObservable<DayNightEvent> DayNightEvent => _subject.AsObservable();

        public DayNightEvents([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext, ILogger<DayNightEvents> logger, ILuxBasedBrightness luxBasedBrightness, IHouseStateEvents houseStateEvents, ISettingsProvider settingsProvider)
        {
            this.logger = logger;
            this.luxBasedBrightness = luxBasedBrightness;
            this.settingsProvider = settingsProvider;
            entities = new Entities(haContext);
            SunEntity = entities.Sun.Sun;
            SunEntity.StateAllChanges()
                    .Where(x => x.Old?.Attributes?.Elevation != x.New?.Attributes?.Elevation)
                    .Subscribe(x => CheckDayNight());

            entities.Sensor.SensorLux1.StateChanges()
                .Subscribe(x => CheckDayNight());

            entities.Sensor.SensorLux2.StateChanges()
                .Subscribe(x => CheckDayNight());

            settingsProvider.Changes(Settings.DayAndNight.NightSunBelow)
                .Merge(settingsProvider.Changes(Settings.DayAndNight.NightLightBelow))
                .Merge(settingsProvider.Changes(Settings.DayAndNight.DaySunAbove))
                .Merge(settingsProvider.Changes(Settings.DayAndNight.DayLightAbove))
                .Subscribe(x => CheckDayNight());

            houseStateEvents.Event.Subscribe(x =>
            {
                CheckDayNight();
            });

            // A change by hand in Home Assistant (the Day night dropdown) overrides the automatic state at once.
            entities.InputSelect.DayOrNight.StateChanges()
                .Subscribe(x => ManualChange(x.New?.State));

            CheckDayNight();
        }

        private void CheckDayNight()
        {
            try
            {
                var elevation = SunEntity.Attributes?.Elevation;
                var isRising = SunEntity.Attributes?.Rising;
                var lux = luxBasedBrightness.GetLux();
                var current = Helper.GetDayNightState(entities);

                if (current == DayNightEnum.Day && isRising == false && elevation < settingsProvider.Get(Settings.DayAndNight.NightSunBelow) && lux < settingsProvider.Get(Settings.DayAndNight.NightLightBelow))
                {
                    Store(DayNightEnum.Night);
                    _subject.OnNext(new(DayNightEnum.Night));
                    logger.LogInformation($"DayNight changed to Night. Elevation: {elevation}, Lux: {lux}");

                }
                else if (current == DayNightEnum.Night && isRising == true && elevation > settingsProvider.Get(Settings.DayAndNight.DaySunAbove) && lux > settingsProvider.Get(Settings.DayAndNight.DayLightAbove))
                {
                    Store(DayNightEnum.Day);
                    _subject.OnNext(new(DayNightEnum.Day));
                    logger.LogInformation($"DayNight changed to Day. Elevation: {elevation}, Lux: {lux}");
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in CheckDayNight");
            }
        }

        private void Store(DayNightEnum state)
        {
            _known = state;
            entities.InputSelect.DayOrNight.CallService("select_option", new InputSelectSelectOptionParameters { Option = state.ToString() });
        }

        private void ManualChange(string? value)
        {
            if (!Enum.TryParse<DayNightEnum>(value, out var state) || state == _known)
            {
                return;
            }
            _known = state;
            _subject.OnNext(new(state));
            logger.LogInformation($"DayNight set to {state} by hand.");
        }

    }
}
