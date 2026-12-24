using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;

namespace NetDaemonImpl.Modules
{
    public class LuxBasedBrightness : ILuxBasedBrightness
    {
        private readonly NumericSensorEntity luxSensor1;
        private readonly NumericSensorEntity luxSensor2;
        private readonly IEntities Entities;
        public LuxBasedBrightness([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext)
        {
            Entities = new Entities(haContext);
            luxSensor1 = Entities.Sensor.SensorLux1;
            luxSensor2 = Entities.Sensor.SensorLux2;
        }

        private readonly List<Tuple<double, double>> luxRanges =
        [
            new(0, 20),
            new(20, 50),
            new(50, 100),
            new(100, 200),
            new(200, 500),
            new(500, 1000)
        ];

        public double GetBrightness(double minBrightness, double maxBrightness)
        {
            if (luxSensor1.State == null && luxSensor2.State == null)
            {
                return minBrightness;
            }

            var currentLux = GetLux();
            var levelRange = maxBrightness - minBrightness;
            var luxRange = GetLuxRange(currentLux);
            double brightness;

            if (luxRange == 0)
            {
                brightness = minBrightness;
            }
            else if (luxRange == luxRanges.Count)
            {
                brightness = maxBrightness;
            }
            else
            {
                brightness = Math.Round(minBrightness + luxRange * (levelRange / luxRanges.Count), 1);
            }

            return brightness;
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

        private int GetLuxRange(double lux)
        {
            foreach (var luxRange in luxRanges.Select((item, index) => (item, index)))
            {
                if (lux >= luxRange.item.Item1 && lux < luxRange.item.Item2)
                {
                    return luxRange.index;
                }
            }
            return luxRanges.Count;
        }
    }
}
