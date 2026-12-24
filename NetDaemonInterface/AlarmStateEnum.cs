namespace NetDaemonInterface;

/// <summary>
/// The phases of the house alarm, in order. Stored in the setting Alarm state (input_select.alarm_state).
/// Disarmed: off. Arming: the arm delay runs. Armed: on. Triggering: beeps and red lights. Triggered: the real alarm.
/// </summary>
public enum AlarmStateEnum
{
    Disarmed,
    Arming,
    Armed,
    Triggering,
    Triggered,
}
