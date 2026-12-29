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
    /// <summary>Cannot be cleared with "clear all"; it stays until Clear with the same tag, or until it is swiped away.</summary>
    void NotifyGsmKenPersistent(string title, string message, NotifyTagEnum tag, List<NotifyActionEnum> actions);
    void NotifyGsmAlarm();
    void NotifyGsmKen(string title, string message, NotifyPriorityEnum priority, NotifyTagEnum? tag = null, List<NotifyActionEnum>? actions = null);
    /// <summary>To the phone of Damon. Without buttons: a pressed button is handled the same for every phone.</summary>
    void NotifyGsmDamon(string title, string message, NotifyPriorityEnum priority);
    /// <summary>To the phone of Caitlyn. Without buttons: a pressed button is handled the same for every phone.</summary>
    void NotifyGsmCaitlyn(string title, string message, NotifyPriorityEnum priority);
    /// <summary>To the phones of Damon and Caitlyn.</summary>
    void NotifyGsmKids(string title, string message, NotifyPriorityEnum priority);
    void NotifyHouseStateGsmKen(string title, string message, string imagePath, NotifyPriorityEnum priority, List<NotifyActionEnum>? actions = null);
    void NotifyGsmKenTTS(string message);
    /// <summary>Speaks the message in the house, at the volume of Settings.Speakers.VolumeSpokenMessages.</summary>
    void NotifyHouse(string message);
    /// <summary>Speaks the message in the house at full volume, whatever the settings are.</summary>
    void NotifyHouseAlarm(string message);
    /// <summary>The alarm notification (tag Alarm) with buttons Disarm, Dashboard and Frigate. A new call replaces it on the phone.</summary>
    void NotifyAlarm(string title, string message, string? image);
    /// <summary>Runs the action of a pressed notification button and reports the press on <see cref="ActionPressed"/>.</summary>
    void HandleNotificationEvent(NotifyActionEnum action);
    /// <summary>Every pressed notification button, for apps that handle a button themselves.</summary>
    IObservable<NotifyActionEnum> ActionPressed { get; }
    void NotifyGsmKenDeurbel(string imagename);
}
