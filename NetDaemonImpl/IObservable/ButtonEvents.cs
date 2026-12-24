using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using System.Text.Json.Serialization;

namespace NetDaemonImpl.IObservable
{
    public class ButtonEvents : IButtonEvents
    {
        private readonly Dictionary<ButtonDevice, DateTime> previousEvents = [];

        // All buttons from ButtonsGenerated.cs, by Home Assistant device id
        private static readonly Dictionary<string, ButtonDevice> buttonsByDeviceId =
            ButtonAreas.All.SelectMany(area => area.Buttons).ToDictionary(button => button.DeviceId, StringComparer.OrdinalIgnoreCase);
        private readonly IScheduler scheduler;

        private DateTime GetAndUpdatePreviousEvent(ButtonDevice button)
        {
            var prevTime = DateTime.MinValue;
            if (previousEvents.TryGetValue(button, out DateTime value))
            {
                prevTime = value;
            }
            previousEvents[button] = scheduler.Now.UtcDateTime;
            return prevTime;
        }

        private record ZhaEventDataElement
        {
            [JsonPropertyName("command")]
            public string? Command { get; init; }

            [JsonPropertyName("device_id")]
            public string? DeviceId { get; init; }
        }

        private readonly ILogger<ButtonEvents> logger;

        private readonly Subject<ButtonEvent> _subject = new();
        public IObservable<ButtonEvent> Event => _subject.AsObservable();

        public ButtonEvents([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext, ILogger<ButtonEvents> logger, [FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler)
        {
            this.logger = logger;
            this.scheduler = scheduler;
            haContext.Events
            .Where(x => x.EventType == "zha_event")
            .Subscribe(HandleZhaEvent);
        }

        private void HandleZhaEvent(Event x)
        {
            try
            {
                /* event_type: zha_event
                    data:
                      device_ieee: 00:15:8d:00:06:26:90:72
                      device_id: 5a6c7fad830336920fe922bf816f2256
                      unique_id: 00:15:8d:00:06:26:90:72:1:0x0012
                      endpoint_id: 1
                      cluster_id: 18
                      command: double
                      args:
                        value: 2
                      params: {}
                    origin: LOCAL
                    time_fired: "2026-01-11T12:37:32.092076+00:00"
                    context:
                      id: 01KEPGZJSWSWH1096Y34MRT324
                      parent_id: null
                      user_id: null
                 */
                if (x.DataElement.HasValue)
                {
                    var ZhaEventDataElement = System.Text.Json.JsonSerializer.Deserialize<ZhaEventDataElement>(x.DataElement.Value);

                    if (ZhaEventDataElement == null || ZhaEventDataElement.Command == null || ZhaEventDataElement.DeviceId == null)
                    {
                        logger.LogWarning($"Unable to parse Zha event: {x.DataElement.Value}");
                        return;
                    }

                    var buttonEvent = ZhaEventDataElement.Command.ToButtonEventType();

                    if (buttonEvent == ButtonEventType.Unknown)
                    {
                        // Not a button press, for example attribute_updated from a motion sensor or the release of a button.
                        // These come in all the time, so only log them on debug level.
                        logger.LogDebug("Ignored Zha event: {Command} from device: {DeviceId}, full data: {Data}", ZhaEventDataElement.Command, ZhaEventDataElement.DeviceId, x.DataElement.Value);
                        return;
                    }

                    if (!buttonsByDeviceId.TryGetValue(ZhaEventDataElement.DeviceId, out var button))
                    {
                        // A button press from a device that is not in ButtonsGenerated.cs: a new button, or one without an area
                        logger.LogWarning("Unknown Zha button: {DeviceId} ({Command}). Give it an area in Home Assistant and run Generate.", ZhaEventDataElement.DeviceId, ZhaEventDataElement.Command);
                        return;
                    }

                    logger.LogInformation("Zha event received: {Button} {Event}", button, buttonEvent);
                    _subject.OnNext(new ButtonEvent(button, buttonEvent, GetAndUpdatePreviousEvent(button)));
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error handling Zha event");
            }
        }

    }
}
