using System;

namespace NetDaemonInterface.Observable
{
    /// <param name="ArmAlarm">The button press also asks to arm the alarm (AlarmApp starts Arming).</param>
    public record HouseStateEvent(HouseStateEnum State, ButtonEvent button, bool ArmAlarm = false);

    public interface IHouseStateEvents
    {
        IObservable<HouseStateEvent> Event { get; }

        /// <summary>Sends a house state change as if a button was pressed.</summary>
        void Publish(HouseStateEvent houseStateEvent);
    }
}