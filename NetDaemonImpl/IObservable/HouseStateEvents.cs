using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using System.Linq;
using System.Reactive.Subjects;

namespace NetDaemonImpl.IObservable
{
    /// <summary>
    /// House state from the House buttons (Inkom and Voordeur): single = Awake, double = Away.
    /// Long press on Inkom = Away and arm the alarm; long press on Voordeur = Sleeping and arm the alarm.
    /// </summary>
    public class HouseStateEvents : IHouseStateEvents
    {
        private readonly ILogger<HouseStateEvents> logger;
        private readonly Subject<HouseStateEvent> _subject = new();

        public IObservable<HouseStateEvent> Event => _subject.AsObservable();


        public HouseStateEvents([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext, ILogger<HouseStateEvents> logger, ILuxBasedBrightness luxBasedBrightness, IButtonEvents deconzButtonEvents)
        {
            this.logger = logger;
            var entities = new Entities(haContext);

            deconzButtonEvents.Event
                .Where(x => ButtonAreas.House.Contains(x.Button))
                .Subscribe(HandleDeconzButtonEvent);
        }

        private void HandleDeconzButtonEvent(ButtonEvent x)
        {
            try
            {
                switch (x.Event)
                {
                    case ButtonEventType.Single:
                        _subject.OnNext(new HouseStateEvent(HouseStateEnum.Awake, x));
                        break;
                    case ButtonEventType.Double:
                        _subject.OnNext(new HouseStateEvent(HouseStateEnum.Away, x));
                        break;
                    case ButtonEventType.LongPress:
                        HandleLongPress(x);
                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error handling Deconz button event for HouseStateEvents");
            }
        }

        public void Publish(HouseStateEvent houseStateEvent) => _subject.OnNext(houseStateEvent);

        private void HandleLongPress(ButtonEvent x)
        {
            var house = x.Button == ButtonAreas.House.Inkom ? HouseStateEnum.Away : HouseStateEnum.Sleeping;
            _subject.OnNext(new HouseStateEvent(house, x, ArmAlarm: true));
        }
    }
}
