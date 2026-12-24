using System;

namespace NetDaemonInterface;

/// <summary>
/// All settings that can be changed in Home Assistant without a deploy.
/// Each nested class is a section on the settings dashboard (lovelace-alarm/settings).
/// After a change here, run `dotnet run --project Generate`: it creates or updates the helpers
/// (label netdaemon-setting) and the dashboard sections. The order of the sections in Home Assistant is kept.
/// Read a value with ISettingsProvider.Get, react to a change with SubscribeToSetting.
/// </summary>
public static class Settings
{
    public static class Kids
    {
        public static readonly ToggleSetting BeddenAlarm = new("Bedden alarm kids", Default: true);

        public static readonly TimeSetting BeddenAlarmTime = new("Bedden alarm kids time", new TimeOnly(20, 30), EntityIdOverride: "input_datetime.beddenalarmkids");
    }

    /// <summary>When the house switches between day and night, based on the sun elevation (degrees) and the average lux of the two lux sensors.</summary>
    public static class DayNight
    {
        /// <summary>
        /// Day or Night now. NetDaemon sets it at each transition. Choose it by hand to override,
        /// for example when the lux sensors fail: NetDaemon then switches at once.
        /// </summary>
        public static readonly SelectSetting State = new("Day night", ["Day", "Night"], Default: "Day");

        public static readonly NumberSetting NightElevation = new("Night elevation", -20, 10, Default: 0, Step: 0.5, Unit: "°");

        public static readonly NumberSetting NightLux = new("Night lux", 0, 200, Default: 30, Unit: "lx");

        public static readonly NumberSetting DayElevation = new("Day elevation", -20, 10, Default: -5, Step: 0.5, Unit: "°");

        public static readonly NumberSetting DayLux = new("Day lux", 0, 200, Default: 20, Unit: "lx");
    }

    /// <summary>Heating (tado).</summary>
    public static class Heating
    {
        /// <summary>
        /// The active tado schedule of the Keuken zone, by the owner's names. TadoApp keeps it in step with tado both ways.
        /// Choosing one ends a manual temperature at once: tado follows the chosen schedule.
        /// </summary>
        public static readonly SelectSetting TadoSchedule = new("Tado schedule", ["Vakantie", "Kids week", "Kantoor week"], Default: "Vakantie");
    }

    /// <summary>
    /// Lights on motion, only at night while the house is awake.
    /// A brightness below 1 gives a warm yellow night light at brightness x 255.
    /// </summary>
    public static class Motion
    {
        public static readonly NumberSetting BrightnessInkom = new("Motion brightness Inkom", 0, 255, Default: 0.2, Step: 0.1);

        public static readonly NumberSetting BrightnessWashal = new("Motion brightness Washal", 0, 255, Default: 0.2, Step: 0.1);

        public static readonly NumberSetting BrightnessKeuken = new("Motion brightness Keuken", 0, 255, Default: 20, Step: 0.1);

        public static readonly NumberSetting OffDelay = new("Motion off delay", 1, 60, Default: 5, Unit: "min");
    }

    /// <summary>Disco mode: while it is on, DiscoApp changes the colour of all colour lights.</summary>
    public static class Disco
    {
        public static readonly ToggleSetting Mode = new("DiscoMode", EntityIdOverride: "input_boolean.discomode");
    }

    /// <summary>
    /// The house alarm (AlarmApp). Alarm state is set by NetDaemon; choose a state by hand to override:
    /// Arming starts the arm delay, Armed arms at once, Disarmed stops everything.
    /// Times in milliseconds are for the beeps on the siren and the red flash of the Inkom and Eetkamer lights.
    /// </summary>
    public static class Alarm
    {
        public static readonly SelectSetting State = new("Alarm state", ["Disarmed", "Arming", "Armed", "Triggering", "Triggered"], Default: "Disarmed");

        public static readonly NumberSetting ArmDelay = new("Alarm arm delay", 0, 300, Default: 60, Unit: "s");

        public static readonly NumberSetting TriggeringTime = new("Alarm triggering time", 0, 60, Default: 10, Unit: "s");

        public static readonly NumberSetting BeepLength = new("Alarm beep length", 50, 1000, Default: 200, Step: 10, Unit: "ms");

        public static readonly NumberSetting ArmBeepPause = new("Alarm arm beep pause", 50, 2000, Default: 300, Step: 10, Unit: "ms");

        public static readonly NumberSetting DisarmBeepPause = new("Alarm disarm beep pause", 50, 2000, Default: 100, Step: 10, Unit: "ms");

        /// <summary>One beep per interval while triggering; the lights are red for the first half of each interval, also while triggered.</summary>
        public static readonly NumberSetting TriggeringInterval = new("Alarm triggering interval", 200, 5000, Default: 1000, Step: 100, Unit: "ms");

        public static readonly NumberSetting ArmLightTime = new("Alarm arm light time", 100, 5000, Default: 1000, Step: 100, Unit: "ms");

        public static readonly NumberSetting BrightnessDay = new("Alarm brightness day", 1, 100, Default: 80, Unit: "%");

        public static readonly NumberSetting BrightnessNight = new("Alarm brightness night", 1, 100, Default: 10, Unit: "%");
    }
}
