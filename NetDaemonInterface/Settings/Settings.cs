using System;

namespace NetDaemonInterface;

/// <summary>
/// All settings that can be changed in Home Assistant without a deploy.
/// Each nested class is a section on the settings dashboard (lovelace-alarm/settings): a button with its own page,
/// with the icon of [SettingsIcon]. A section with one or two settings is shown on the start page itself.
/// After a change here, run `dotnet run --project Generate`: it creates or updates the helpers
/// (label netdaemon-setting) and the dashboard sections. The order of the sections in Home Assistant is kept.
/// Read a value with ISettingsProvider.Get, react to a change with SubscribeToSetting.
/// </summary>
public static class Settings
{
    public static class Kids
    {
        public static readonly ToggleSetting BeddenAlarm = new("Bedden alarm kids", Default: true);

        public static readonly TimeSetting BeddenAlarmTime = new("Bedden alarm kids time", new TimeOnly(20, 30), EntityIdOverride: "input_datetime.beddenalarmkids") { DashboardName = "Kids time" };
    }

    /// <summary>When the house switches between day and night, based on the sun elevation (degrees) and the average lux of the two lux sensors.</summary>
    [SettingsIcon("mdi:theme-light-dark")]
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
        /// Choosing a schedule ends a manual temperature at once: tado follows the chosen schedule.
        /// Away is tado's away mode for the whole home, 17° and 18° are a fixed temperature until something else is chosen.
        /// </summary>
        public static readonly SelectSetting TadoSchedule = new("Tado schedule", ["Vakantie", "Kids week", "Kantoor week", "Away", "17°", "18°"], Default: "Vakantie");
    }

    /// <summary>
    /// The simulated presence while the house state is Holiday (HolidayApp): a radio and lights that go on and off.
    /// Everything is off outside start time and bedtime. The lights and values in this public version are examples.
    /// </summary>
    [SettingsIcon("mdi:palm-tree")]
    public static class Holiday
    {
        public static readonly ToggleSetting Simulation = new("Holiday simulation", Default: true);

        public static readonly TimeSetting StartTime = new("Holiday start time", new TimeOnly(10, 0));

        public static readonly TimeSetting Bedtime = new("Holiday bedtime", new TimeOnly(22, 0));

        /// <summary>The start is up to this much later, bedtime up to this much earlier or later, different every day.</summary>
        public static readonly NumberSetting Variation = new("Holiday random variation", 0, 120, Default: 20, Unit: "min");

        public static readonly NumberSetting Brightness = new("Holiday brightness", 1, 255, Default: 100);

        public static readonly ToggleSetting Radio = new("Holiday radio", Default: true);

        public static readonly NumberSetting RadioVolume = new("Holiday radio volume", 1, 100, Default: 50, Unit: "%");

        /// <summary>From one start of the radio to the next, on average.</summary>
        public static readonly NumberSetting RadioInterval = new("Holiday radio interval", 10, 240, Default: 60, Unit: "min");

        public static readonly NumberSetting RadioDuration = new("Holiday radio duration", 1, 120, Default: 20, Unit: "min");
    }

    /// <summary>
    /// Lights on motion, only at night while the house is awake.
    /// A brightness below 1 gives a warm yellow night light at brightness x 255.
    /// </summary>
    [SettingsIcon("mdi:motion-sensor")]
    public static class Motion
    {
        /// <summary>Off: no lights on motion, and lights that motion turned on go off at once. HouseApp turns it on again at Sleeping.</summary>
        public static readonly ToggleSetting Lights = new("Motion lights", Default: true);

        /// <summary>The veranda light on motion. Stays as it is chosen, also after Sleeping.</summary>
        public static readonly ToggleSetting VerandaLight = new("Veranda motion light", Default: true);

        public static readonly NumberSetting BrightnessInkom = new("Motion brightness Inkom", 0, 255, Default: 0.2, Step: 0.1);

        public static readonly NumberSetting BrightnessWashal = new("Motion brightness Washal", 0, 255, Default: 0.2, Step: 0.1);

        public static readonly NumberSetting BrightnessKeuken = new("Motion brightness Keuken", 0, 255, Default: 20, Step: 0.1);

        /// <summary>Only used while Christmas is off.</summary>
        public static readonly NumberSetting BrightnessEetkamer = new("Motion brightness Eetkamer", 0, 255, Default: 0.2, Step: 0.1);

        public static readonly NumberSetting OffDelay = new("Motion off delay", 1, 60, Default: 5, Unit: "min");
    }

    /// <summary>
    /// On: the christmas plugs follow the house state and the Eetkamer light does not react to motion.
    /// Off: the plugs are left alone, so they are free for something else, and the Eetkamer light reacts to motion.
    /// </summary>
    public static class Christmas
    {
        public static readonly ToggleSetting Mode = new("Christmas", Default: true);
    }

    /// <summary>Charging the mobility scooter with the garage plug (ScootmobielApp).</summary>
    [SettingsIcon("mdi:snowmobile")]
    public static class Scootmobiel
    {
        public static readonly ToggleSetting Charging = new("Scootmobiel laden", Default: true);

        public static readonly TimeSetting StartTime = new("Scootmobiel start time", new TimeOnly(22, 0));

        public static readonly NumberSetting Duration = new("Scootmobiel duration", 15, 480, Default: 60, Step: 5, Unit: "min");

        /// <summary>1 is every day, 2 every other day.</summary>
        public static readonly NumberSetting Interval = new("Scootmobiel interval", 1, 7, Default: 2, Unit: "days");
    }

    public static class Camera
    {
        /// <summary>Marks Frigate reviews as reviewed while the house is awake.</summary>
        public static readonly ToggleSetting AutoReview = new("Camera auto review", Default: true);
    }

    /// <summary>
    /// Notifications on the phone. A real alarm has no toggle on purpose.
    /// </summary>
    [SettingsIcon("mdi:bell")]
    public static class Notifications
    {
        public static readonly ToggleSetting HouseState = new("House state notification", Default: true);

        public static readonly ToggleSetting Doorbell = new("Doorbell notification", Default: true);

        /// <summary>What the heating must do, asked when leaving. Holiday sets the heating to away without asking.</summary>
        public static readonly ToggleSetting HeatingLeaving = new("Heating question leaving", Default: true);

        /// <summary>The way back to a schedule. Off: nothing happens at coming home, the owner chooses the schedule by hand.</summary>
        public static readonly ToggleSetting HeatingComingHome = new("Heating question coming home", Default: true);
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
    [SettingsIcon("mdi:shield-home")]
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
