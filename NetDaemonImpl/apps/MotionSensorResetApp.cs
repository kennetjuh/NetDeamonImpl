using NetDaemonInterface;
using NetDaemon.HassModel.Entities;
using System.Linq;

namespace NetDaemonImpl.apps;

/// <summary>Makes the motion sensors ready for the next motion 2 seconds after they detect one, instead of after their own long wait.</summary>
[NetDaemonApp]
public class MotionSensorResetApp : MyNetDaemonBaseApp
{
    public MotionSensorResetApp(IHaContext haContext, IScheduler scheduler, ILogger<MotionSensorResetApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        BinarySensorEntity[] motionSensors =
        [
            _entities.BinarySensor.MotionInkom,
            _entities.BinarySensor.MotionKeuken,
            _entities.BinarySensor.MotionEetkamer,
            _entities.BinarySensor.MotionVeranda,
        ];

        foreach (var sensor in motionSensors)
        {
            sensor.StateChanges()
                .WhenStateIsFor(x => x?.State == "on", TimeSpan.FromSeconds(2), scheduler)
                .Subscribe(_ => ResetOccupancy(sensor));
        }
    }

    /// <summary>
    /// Resets the occupancy of a motion sensor, so it reports the next motion at once.
    /// The Zigbee address comes from the device in Home Assistant, so a replaced sensor only needs the same entity name.
    /// </summary>
    private void ResetOccupancy(BinarySensorEntity sensor)
    {
        var ieee = sensor.Registration?.Device?.Identifiers?.Where(x => x.Item1 == "zha").Select(x => x.Item2).FirstOrDefault();
        if (ieee is null)
        {
            _logger.LogWarning("{Sensor} has no ZHA device: occupancy not reset", sensor.EntityId);
            return;
        }
        _services.Zha.SetZigbeeClusterAttribute(new ZhaSetZigbeeClusterAttributeParameters()
        {
            Ieee = ieee,
            EndpointId = 1,
            ClusterId = 1280,
            ClusterType = "in",
            Attribute = 2,
            Value = "0"
        });
    }
}
