using NetDaemonInterface;
using System.Text.Json.Serialization;

namespace NetDaemonImpl.apps;

/// <summary>Turns the electric blankets off when a sleep timer finishes. The timers are started and cancelled from the dashboard.</summary>
[NetDaemonApp]
public class SleepTimerApp : MyNetDaemonBaseApp
{
    //private readonly ILightControl lightControl;

    public SleepTimerApp(IHaContext haContext, IScheduler scheduler, INotify notify, ILogger<SleepTimerApp> logger, ISettingsProvider settingsProvider, ILightControl lightControl)
        : base(haContext, scheduler, logger, settingsProvider)
    {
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

    private record TimerFinishedDataElement
    {
        [JsonPropertyName("entity_id")]
        public string? entity_id { get; init; }
    }
}