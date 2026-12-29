using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using System.Linq;

namespace NetDaemonImpl.Modules
{
    public class LuxBasedBrightness : ILuxBasedBrightness
    {
        private readonly NumericSensorEntity luxSensor1;
        private readonly NumericSensorEntity luxSensor2;
        private readonly IEntities Entities;
        private readonly ISettingsProvider settingsProvider;
        public LuxBasedBrightness([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext, ISettingsProvider settingsProvider)
        {
            this.settingsProvider = settingsProvider;
            Entities = new Entities(haContext);
            luxSensor1 = Entities.Sensor.SensorLux1;
            luxSensor2 = Entities.Sensor.SensorLux2;
        }

        /// <inheritdoc/>
        public double GetBrightness(double minBrightness, double maxBrightness)
        {
            if (luxSensor1.State == null && luxSensor2.State == null)
            {
                return minBrightness;
            }

            var steps = Settings.BrightnessDaylightSteps.All;
            var lux = GetLux();
            // Counting makes the order of the steps unimportant
            var step = steps.Count(s => lux >= settingsProvider.Get(s));
            return Math.Round(minBrightness + step * (maxBrightness - minBrightness) / steps.Count, 1);
        }

        public double GetLux()
        {
            return (luxSensor1.State, luxSensor2.State) switch
            {
                (null, null) => 500,
                (null, double lux2) => lux2,
                (double lux1, null) => lux1,
                (double lux1, double lux2) => Math.Round((lux1 + lux2) / 2, 1),
            };
        }
    }
}
