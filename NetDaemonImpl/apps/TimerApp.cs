using NetDaemonInterface;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Linq;

namespace NetDaemonImpl.apps;

[NetDaemonApp]
public class TimerApp : MyNetDaemonBaseApp
{
    //private readonly ILightControl lightControl;

    public TimerApp(IHaContext haContext, IScheduler scheduler, INotify notify, ILogger<TimerApp> logger, ISettingsProvider settingsProvider, ILightControl lightControl)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        /*
             * service: zha.set_zigbee_cluster_attribute
                data:
                  ieee: '00:15:8d...'
                  endpoint_id: 1
                  cluster_id: 1280
                  cluster_type: in
                  attribute: 2
                  value: 0
            */

        _entities.MediaPlayer.Speakers.StateChanges()
                .WhenStateIsFor(x => x?.State == "idle", TimeSpan.FromSeconds(10), scheduler)
            .Subscribe(x =>
             {
                 if (x.New?.State == "idle")
                 {
                     _entities.MediaPlayer.Speakers.VolumeSet(_settingsProvider.Get(Settings.Speakers.VolumeAfterPlaying) / 100);
                 }
             });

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

        _haContext.Events
            .Where(x => x.EventType == "timer.finished")
            .Subscribe(x =>
            {
                if (x.DataElement.HasValue)
                {
                    var data = System.Text.Json.JsonSerializer.Deserialize<TimerFinishedDataElement>(x.DataElement.Value);
                    if (data?.entity_id == _entities.Timer.Sleeptimerbedden.EntityId)
                    {
                        _entities.Switch.BedKen.TurnOff();
                    }
                    if (data?.entity_id == _entities.Timer.Sleeptimerbeddenkids.EntityId)
                    {
                        _entities.Switch.BedCaitlyn.TurnOff();
                        _entities.Switch.BedDamon.TurnOff();
                    }
                }
            });

        // The sleep timers are started and cancelled from the dashboard (HomeControl, view Boven, and Kids).
        // This app only turns the beds off when a timer finishes (see timer.finished above).

        //_entities.InputNumber.Sleeptimerkids.StateChanges()
        //    .Subscribe(x =>
        //    {
        //        var newState = x.New!.State!;
        //        if (newState == 0)
        //        {
        //            _entities.Light.Inkom.TurnOff();
        //            _entities.Timer.Sleeptimerkids.Cancel();
        //        }
        //        else
        //        {
        //            _entities.Light.Inkom.TurnOff();
        //            lightControl.SetLight(_entities.Light.LightInkom2, 20, "red");
        //            _entities.Timer.Sleeptimerkids.Start((x.New!.State! * 60).ToString());
        //        }
        //    });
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

    private record TimerFinishedDataElement
    {
        [JsonPropertyName("entity_id")]
        public string? entity_id { get; init; }
    }
}