using System;
using System.Collections.Generic;

namespace NetDaemonInterface;

public interface INotify
{
    void Clear(NotifyTagEnum tag);
    void NotifyGsm(string title, string message, NotifyPriorityEnum priority, NotifyTagEnum? tag = null, List<NotifyActionEnum>? actions = null);
    /// <summary>
    /// A question with its own button texts, shown in the given order. The app handles the buttons through <see cref="ActionPressed"/>.
    /// A new call with the same tag replaces it on the phone.
    /// </summary>
    void NotifyGsmKenChoices(string title, string message, NotifyTagEnum tag, IReadOnlyList<(NotifyActionEnum Action, string Text)> choices);
    void NotifyGsmAlarm();
    void NotifyGsmKen(string title, string message, NotifyPriorityEnum priority, NotifyTagEnum? tag = null, List<NotifyActionEnum>? actions = null);
    void NotifyHouseStateGsmKen(string title, string message, string imagePath, NotifyPriorityEnum priority, List<NotifyActionEnum>? actions = null);
    void NotifyGsmKenTTS(string message);
    void NotifyHouse(string message);
    /// <summary>The alarm notification (tag Alarm) with buttons Disarm, Dashboard and Frigate. A new call replaces it on the phone.</summary>
    void NotifyAlarm(string title, string message, string? image);
    /// <summary>Runs the action of a pressed notification button and reports the press on <see cref="ActionPressed"/>.</summary>
    void HandleNotificationEvent(NotifyActionEnum action);
    /// <summary>Every pressed notification button, for apps that handle a button themselves.</summary>
    IObservable<NotifyActionEnum> ActionPressed { get; }
    void NotifyGsmKenDeurbel(string imagename);
}
