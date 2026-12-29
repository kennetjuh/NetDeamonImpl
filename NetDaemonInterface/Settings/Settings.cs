using System;
using System.Collections.Generic;
using System.Linq;

namespace NetDaemonInterface;

/// <summary>
/// All settings that can be changed in Home Assistant without a deploy.
/// Each nested class is a small group of related settings. After a change here, run `dotnet run --project Generate`:
/// it creates or updates the helpers (label netdaemon-setting). Then give a new setting its place on the dashboard Settings
/// in Home Assistant (dashboard-settings), that is not done by code.
/// Read a value with ISettingsProvider.Get, react to a change with SubscribeToSetting.
/// </summary>
public static class Settings
{
    /// <summary>Heating (tado).</summary>
    public static class Heating
    {
        /// <summary>
        /// The active tado schedule of the Keuken zone, by the owner's names. HeatingModeApp keeps it in step with tado both ways.
        /// Choosing a schedule ends a manual temperature at once: tado follows the chosen schedule.
        /// Away is tado's away mode for the whole home, 17° and 18° are a fixed temperature until something else is chosen.
        /// </summary>
        public static readonly SelectSetting Mode = new("Heating mode", ["Vakantie", "Kids week", "Kantoor week", "Away", "17°", "18°"], Default: "Vakantie");

        /// <summary>What the heating must do, asked when leaving. Holiday sets the heating to away without asking.</summary>
        public static readonly ToggleSetting AskWhenLeaving = new("Heating ask when leaving", Default: true);

        /// <summary>The way back to a schedule. Off: nothing happens at coming home, the owner chooses the schedule by hand.</summary>
        public static readonly ToggleSetting AskWhenComingHome = new("Heating ask when coming home", Default: true);
    }

    public static class KidsBedReminder
    {
        /// <summary>Spoken on the speakers.</summary>
        public static readonly ToggleSetting SpokenInTheHouse = new("Kids bed reminder spoken in the house", Default: true);

        /// <summary>On the phones of the kids, at the same time as the spoken message but independent of it.</summary>
        public static readonly ToggleSetting PhonesOfTheKids = new("Kids bed reminder phones of the kids", Default: true);

        /// <summary>The same for the owner.</summary>
        public static readonly ToggleSetting PhoneOfKen = new("Kids bed reminder phone of Ken", Default: false);

        public static readonly TimeSetting Time = new("Kids bed reminder time", new TimeOnly(20, 30));
    }

    /// <summary>
    /// Notifications on the phone. A real alarm has no toggle on purpose.
    /// </summary>
    public static class PhoneNotifications
    {
        public static readonly ToggleSetting HouseStatus = new("Phone notifications house status", Default: true);

        public static readonly ToggleSetting Doorbell = new("Phone notifications doorbell", Default: true);
    }

    public static class Dashboard
    {
        /// <summary>
        /// Off: the dashboard Kids shows the sidebar and header, to change something in the app on their phones.
        /// The dashboard Kids reads it itself. HouseStateApp turns it on again at Sleeping.
        /// </summary>
        public static readonly ToggleSetting HideMenuForKids = new("Dashboard hide menu for kids", Default: true);
    }

    /// <summary>When the house switches between day and night, based on the sun elevation (degrees) and the average lux of the two lux sensors.</summary>
    public static class DayAndNight
    {
        /// <summary>
        /// Day or Night now. NetDaemon sets it at each transition. Choose it by hand to override,
        /// for example when the lux sensors fail: NetDaemon then switches at once.
        /// </summary>
        public static readonly SelectSetting State = new("Day or night", ["Day", "Night"], Default: "Day");

        public static readonly NumberSetting NightSunBelow = new("Night sun below", -20, 10, Default: 0, Step: 0.5, Unit: "°");

        public static readonly NumberSetting NightLightBelow = new("Night light below", 0, 200, Default: 30, Unit: "lx");

        public static readonly NumberSetting DaySunAbove = new("Day sun above", -20, 10, Default: -5, Step: 0.5, Unit: "°");

        public static readonly NumberSetting DayLightAbove = new("Day light above", 0, 200, Default: 20, Unit: "lx");
    }

    /// <summary>Lights on motion, only at night while the house state is Home.</summary>
    public static class Motion
    {
        /// <summary>Off: no lights on motion, and lights that motion turned on go off at once. HouseStateApp turns it on again at Sleeping.</summary>
        public static readonly ToggleSetting LightsIndoors = new("Motion lights indoors", Default: true);

        /// <summary>The veranda light on motion. Stays as it is chosen, also after Sleeping.</summary>
        public static readonly ToggleSetting LightVeranda = new("Motion light Veranda", Default: true);

        public static readonly NumberSetting LightsOffAfter = new("Motion lights off after", 1, 60, Default: 5, Unit: "min");
    }

    public static class Special
    {
        /// <summary>Disco mode: while it is on, DiscoApp changes the colour of all colour lights.</summary>
        public static readonly ToggleSetting DiscoMode = new("Disco mode");
    }

    /// <summary>
    /// The house alarm (AlarmApp). Alarm state is set by NetDaemon; choose a state by hand to override:
    /// Arming starts the time until Armed, Armed arms at once, Disarmed stops everything.
    /// </summary>
    public static class Alarm
    {
        public static readonly SelectSetting State = new("Alarm state", ["Disarmed", "Arming", "Armed", "Triggering", "Triggered"], Default: "Disarmed");

        public static readonly NumberSetting ArmedAfter = new("Alarm armed after", 0, 300, Default: 60, Unit: "s");

        public static readonly NumberSetting TriggeringTime = new("Alarm triggering time", 0, 60, Default: 10, Unit: "s");
    }

    /// <summary>
    /// The beeps on the siren, per action: how many (0 is silent), how long one beep is, the pause between two beeps,
    /// and a button to hear them. The real alarm is not in here on purpose: that is always as loud as possible.
    /// </summary>
    public static class AlarmBeeps
    {
        public static readonly SelectSetting Volume = new("Alarm beep volume", ["Low", "Middle"], Default: "Low");

        /// <summary>While triggering the beeps start again after this time; the lights are red for the first half of it, also while triggered.</summary>
        public static readonly NumberSetting BeepAndFlashInterval = new("Alarm beep and flash interval", 200, 5000, Default: 1000, Step: 100, Unit: "ms");

        /// <summary>The alarm is being turned on.</summary>
        public static readonly NumberSetting ArmingCount = new("Alarm beeps arming", 0, 10, Default: 3);
        public static readonly NumberSetting ArmingLength = new("Alarm beep length arming", 50, 2000, Default: 300, Step: 10, Unit: "ms");
        public static readonly NumberSetting ArmingPause = new("Alarm beep pause arming", 50, 2000, Default: 300, Step: 10, Unit: "ms", EntityIdOverride: "input_number.alarm_beep_pause_at_arming");
        public static readonly ButtonSetting ArmingTest = new("Alarm beeps test arming");

        /// <summary>These beeps in every interval while triggering. What does not fit in the interval is left out.</summary>
        public static readonly NumberSetting TriggeringCount = new("Alarm beeps triggering", 0, 10, Default: 1);
        public static readonly NumberSetting TriggeringLength = new("Alarm beep length triggering", 50, 2000, Default: 300, Step: 10, Unit: "ms");
        public static readonly NumberSetting TriggeringPause = new("Alarm beep pause triggering", 50, 2000, Default: 100, Step: 10, Unit: "ms");
        public static readonly ButtonSetting TriggeringTest = new("Alarm beeps test triggering");

        /// <summary>The alarm is turned off.</summary>
        public static readonly NumberSetting DisarmingCount = new("Alarm beeps disarming", 0, 10, Default: 2);
        public static readonly NumberSetting DisarmingLength = new("Alarm beep length disarming", 50, 2000, Default: 300, Step: 10, Unit: "ms");
        public static readonly NumberSetting DisarmingPause = new("Alarm beep pause disarming", 50, 2000, Default: 100, Step: 10, Unit: "ms", EntityIdOverride: "input_number.alarm_beep_pause_at_disarming");
        public static readonly ButtonSetting DisarmingTest = new("Alarm beeps test disarming");
    }

    /// <summary>The red flash of the Inkom and Eetkamer lights.</summary>
    public static class AlarmLights
    {
        public static readonly NumberSetting RedFlashesAtArming = new("Alarm red flashes at arming", 0, 10, Default: 1);

        /// <summary>One flash at arming; with more flashes also the time between them.</summary>
        public static readonly NumberSetting RedTimeAtArming = new("Alarm red light time at arming", 100, 5000, Default: 1000, Step: 100, Unit: "ms");

        public static readonly NumberSetting RedBrightnessDay = new("Alarm red brightness day", 1, 100, Default: 80, Unit: "%");

        public static readonly NumberSetting RedBrightnessNight = new("Alarm red brightness night", 1, 100, Default: 10, Unit: "%");
    }

    public static class Camera
    {
        /// <summary>Marks Frigate reviews as reviewed while the house state is Home.</summary>
        public static readonly ToggleSetting MarkReviewedWhenHome = new("Camera mark reviewed when Home", Default: true);
    }

    /// <summary>
    /// The simulated presence while the house state is Holiday (PresenceSimulationApp): the radio during the day and evening,
    /// and lights while it is night. Everything is off outside start time and bedtime.
    /// The names and values in this public version are examples.
    /// </summary>
    public static class HolidaySimulation
    {
        public static readonly ToggleSetting SimulateSomeoneHome = new("Holiday simulate someone home", Default: true);

        public static readonly TimeSetting EarliestStart = new("Holiday earliest start", new TimeOnly(10, 0));

        public static readonly TimeSetting Bedtime = new("Holiday bedtime", new TimeOnly(22, 0));

        /// <summary>The start is up to this much later, bedtime up to this much earlier or later, different every day.</summary>
        public static readonly NumberSetting RandomTimeShift = new("Holiday random time shift", 0, 120, Default: 20, Unit: "min");
    }

    public static class HolidayLights
    {
        public static readonly NumberSetting Brightness = new("Holiday brightness", 1, 255, Default: 100);
    }

    public static class HolidayRadio
    {
        public static readonly ToggleSetting PlayRadio = new("Holiday play radio", Default: true);

        public static readonly NumberSetting Volume = new("Holiday radio volume", 1, 100, Default: 50, Unit: "%");

        /// <summary>From one start of the radio to the next, on average.</summary>
        public static readonly NumberSetting StartsAboutEvery = new("Holiday radio starts about every", 10, 240, Default: 60, Unit: "min");

        public static readonly NumberSetting PlaysFor = new("Holiday radio plays for", 1, 120, Default: 20, Unit: "min");
    }

    /// <summary>The radio on the speakers of Woonkamer and Keuken (RadioApp).</summary>
    public static class Radio
    {
        /// <summary>The station of the Radio button. While the radio plays, another choice starts at once.</summary>
        public static readonly SelectSetting Station = new("Radio station", [.. RadioStations.All.Select(x => x.Name)], Default: RadioStations.Default.Name);
    }

    /// <summary>The volume of the speakers of Woonkamer and Keuken. The radio has its own volume on the view Home.</summary>
    public static class Speakers
    {
        /// <summary>For spoken messages. The alarm does not use it: that is always as loud as possible.</summary>
        public static readonly NumberSetting VolumeSpokenMessages = new("Speakers volume spoken messages", 1, 100, Default: 100, Unit: "%");

        /// <summary>The speakers get this volume each time they have been idle for 10 seconds (SpeakerVolumeApp).</summary>
        public static readonly NumberSetting VolumeAfterPlaying = new("Speakers volume after playing", 1, 100, Default: 70, Unit: "%");
    }

    /// <summary>The positions of the curtain button in Woonkamer; 100 is completely open.</summary>
    public static class Curtains
    {
        /// <summary>Up. Pressed again in this position, the curtains open completely.</summary>
        public static readonly NumberSetting PositionButtonUp = new("Curtains position button up", 0, 100, Default: 90, Unit: "%");

        public static readonly NumberSetting PositionButtonDown = new("Curtains position button down", 0, 100, Default: 25, Unit: "%");
    }

    /// <summary>The notification the day before waste or paper is collected (WasteReminderApp).</summary>
    public static class Waste
    {
        public static readonly ToggleSetting RemindTheDayBefore = new("Waste remind the day before", Default: true);

        public static readonly TimeSetting FirstReminder = new("Waste first reminder", new TimeOnly(8, 0));

        /// <summary>The same notification again, only when Gedaan was not pressed.</summary>
        public static readonly TimeSetting SecondReminder = new("Waste second reminder", new TimeOnly(18, 0));

        /// <summary>It is at the street. The button in the notification turns it on, NetDaemon turns it off at midnight.</summary>
        public static readonly ToggleSetting AlreadyAtTheStreet = new("Waste already at the street", Default: false);
    }

    /// <summary>Charging the mobility scooter with the garage plug (ScootmobielApp).</summary>
    public static class Scootmobiel
    {
        public static readonly ToggleSetting ChargeOnSchedule = new("Scootmobiel charge on schedule", Default: true);

        public static readonly TimeSetting StartTime = new("Scootmobiel start time", new TimeOnly(22, 0));

        public static readonly NumberSetting ChargingTime = new("Scootmobiel charging time", 15, 480, Default: 60, Step: 5, Unit: "min");

        /// <summary>1 is every day, 2 every other day.</summary>
        public static readonly NumberSetting ChargeEvery = new("Scootmobiel charge every", 1, 7, Default: 2, Unit: "days");
    }

    /// <summary>
    /// The robot vacuum Clean-E (VacuumApp): one run per night through the living area. The Badkamer is only cleaned with its button.
    /// </summary>
    public static class Vacuum
    {
        public static readonly ToggleSetting CleanEveryNight = new("Vacuum clean every night", Default: true);

        /// <summary>The next night run is skipped. VacuumApp turns it off again at that moment.</summary>
        public static readonly ToggleSetting SkipNextRun = new("Vacuum skip next run", Default: false);

        /// <summary>The run starts this long after the house state Sleeping. Without Sleeping there is no run that night, except during Holiday.</summary>
        public static readonly NumberSetting StartAfterSleeping = new("Vacuum start after Sleeping", 0, 120, Default: 15, Unit: "min");

        /// <summary>During Holiday nobody chooses Sleeping, so the run starts at this time. The time in this public version is an example.</summary>
        public static readonly TimeSetting StartAtHoliday = new("Vacuum start at Holiday", new TimeOnly(3, 0));

        /// <summary>1 is every run, 2 every other night.</summary>
        public static readonly NumberSetting MopEvery = new("Vacuum mop every", 1, 7, Default: 2, Unit: "days");

        /// <summary>The message after a run names every part with less than this left.</summary>
        public static readonly NumberSetting WarnForPartsBelow = new("Vacuum warn for parts below", 0, 50, Default: 10, Unit: "%");

        /// <summary>An error that is solved within this time gives no message.</summary>
        public static readonly NumberSetting ReportErrorsAfter = new("Vacuum report errors after", 0, 600, Default: 30, Unit: "s");

        /// <summary>The rooms of the night run, right away and without mopping. It does not replace the run of the next night.</summary>
        public static readonly ButtonSetting StartVacuuming = new("Vacuum start vacuuming");

        /// <summary>
        /// The rooms of the night run, right away and with mopping. It counts as the mopping of last night,
        /// so with every other night the next night only vacuums and the night after that mops again.
        /// </summary>
        public static readonly ButtonSetting StartMopping = new("Vacuum start mopping");

        /// <summary>The thorough run of only the Badkamer, always with mopping.</summary>
        public static readonly ButtonSetting CleanBadkamer = new("Vacuum clean Badkamer");
    }

    /// <summary>Messages of the 3D printer H3C on the phone of Ken (PrinterApp).</summary>
    public static class Printer
    {
        /// <summary>The message at the end of a good print. A pause, a failed print and errors are always reported.</summary>
        public static readonly ToggleSetting ReportFinished = new("Printer report finished", Default: true);

        /// <summary>A pause or an error that is over within this time gives no message.</summary>
        public static readonly NumberSetting ReportErrorsAfter = new("Printer report errors after", 0, 600, Default: 30, Unit: "s");

        /// <summary>Only during a print: a lost connection that is back within this time gives no message.</summary>
        public static readonly NumberSetting ReportOfflineAfter = new("Printer report offline after", 1, 60, Default: 5, Unit: "min");
    }

    /// <summary>
    /// The brightness of one press on the button of a room: Dark when it is dark outside, Bright in full daylight,
    /// and in between in equal steps (BrightnessDaylightSteps).
    /// </summary>
    public static class BrightnessByDaylight
    {
        public static readonly NumberSetting InkomDark = Range("Inkom", "dark", 20);
        public static readonly NumberSetting InkomBright = Range("Inkom", "bright", 255);

        public static readonly NumberSetting WashalDark = Range("Washal", "dark", 10);
        public static readonly NumberSetting WashalBright = Range("Washal", "bright", 255);

        public static readonly NumberSetting KeukenAndEilandDark = Range("Keuken and Eiland", "dark", 50);
        public static readonly NumberSetting KeukenAndEilandBright = Range("Keuken and Eiland", "bright", 255);

        public static readonly NumberSetting EetkamerDark = Range("Eetkamer", "dark", 20);
        public static readonly NumberSetting EetkamerBright = Range("Eetkamer", "bright", 200);

        public static readonly NumberSetting WoonkamerBankAndBureauDark = Range("Woonkamer Bank and Bureau", "dark", 1);
        public static readonly NumberSetting WoonkamerBankAndBureauBright = Range("Woonkamer Bank and Bureau", "bright", 255);

        public static readonly NumberSetting WoonkamerPrinthoekDark = Range("Woonkamer Printhoek", "dark", 150);
        public static readonly NumberSetting WoonkamerPrinthoekBright = Range("Woonkamer Printhoek", "bright", 255);

        public static readonly NumberSetting BadkamerDark = Range("Badkamer", "dark", 50);
        public static readonly NumberSetting BadkamerBright = Range("Badkamer", "bright", 255);

        public static readonly NumberSetting HalBovenDark = Range("Hal boven", "dark", 1);
        public static readonly NumberSetting HalBovenBright = Range("Hal boven", "bright", 255);

        public static readonly NumberSetting SlaapkamerKenDark = Range("Slaapkamer Ken", "dark", 10);
        public static readonly NumberSetting SlaapkamerKenBright = Range("Slaapkamer Ken", "bright", 255);

        public static readonly NumberSetting SlaapkamerDamonDark = Range("Slaapkamer Damon", "dark", 10);
        public static readonly NumberSetting SlaapkamerDamonBright = Range("Slaapkamer Damon", "bright", 255);

        public static readonly NumberSetting SlaapkamerCaitlynDark = Range("Slaapkamer Caitlyn", "dark", 50);
        public static readonly NumberSetting SlaapkamerCaitlynBright = Range("Slaapkamer Caitlyn", "bright", 255);

        public static readonly NumberSetting RommelkamerDark = Range("Rommelkamer", "dark", 10);
        public static readonly NumberSetting RommelkamerBright = Range("Rommelkamer", "bright", 255);

        private static NumberSetting Range(string light, string moment, double brightness) =>
            new($"Brightness {light} {moment}", 1, 255, Default: brightness);
    }

    /// <summary>The brightness of lights that do not depend on the daylight. With 0 the light stays off.</summary>
    public static class BrightnessFixed
    {
        /// <summary>The lights on motion. Below 1 gives a warm yellow night light at brightness x 255.</summary>
        public static readonly NumberSetting MotionInkom = new("Motion brightness Inkom", 0, 255, Default: 0.2, Step: 0.1);
        public static readonly NumberSetting MotionWashal = new("Motion brightness Washal", 0, 255, Default: 0.2, Step: 0.1);
        public static readonly NumberSetting MotionKeukenAndEiland = new("Motion brightness Keuken and Eiland", 0, 255, Default: 20, Step: 0.1);

        /// <summary>House state Home. Inkom only with the Inkom button; Eiland also after the Bank button.</summary>
        public static readonly NumberSetting HomeInkom = new("Brightness Home Inkom", 0, 255, Default: 10);
        public static readonly NumberSetting HomeEiland = new("Brightness Home Eiland", 0, 255, Default: 50);
        public static readonly NumberSetting HomeWoonkamerNis = new("Brightness Home Woonkamer Nis", 0, 255, Default: 10);

        /// <summary>The Bank button in Woonkamer. Bank and Bureau go off, and on at this brightness with a second press within 2 seconds.</summary>
        public static readonly NumberSetting BankButtonNis = new("Brightness Bank button Nis", 0, 255, Default: 100);
        public static readonly NumberSetting BankButtonBankAndBureau = new("Brightness Bank button Bank and Bureau", 0, 255, Default: 1);

        /// <summary>Lights that a room button always turns on at the same brightness.</summary>
        public static readonly NumberSetting RoomButtonBadkamerNis = new("Brightness room button Badkamer Nis", 0, 255, Default: 30);
        public static readonly NumberSetting RoomButtonGarageSfeer = new("Brightness room button Garage Sfeer", 0, 255, Default: 150);

        /// <summary>The wall light at the front door while it is night, and the bedroom light at Sleeping.</summary>
        public static readonly NumberSetting NightVoordeur = new("Brightness night Voordeur", 0, 255, Default: 1);
        public static readonly NumberSetting SleepingSlaapkamerKen = new("Brightness Sleeping Slaapkamer Ken", 0, 255, Default: 1);
    }

    /// <summary>A double or long press on a light button, the same for all lights.</summary>
    public static class BrightnessButtonPresses
    {
        /// <summary>The light is off: it goes on at this brightness.</summary>
        public static readonly NumberSetting DoubleWhenOff = new("Brightness double press when off", 1, 255, Default: 130);
        public static readonly NumberSetting LongWhenOff = new("Brightness long press when off", 1, 255, Default: 255);

        /// <summary>The light is on: this much brighter with a double press, this much darker with a long press.</summary>
        public static readonly NumberSetting DoubleStepUp = new("Brightness double press step up", 1, 255, Default: 51);
        public static readonly NumberSetting LongStepDown = new("Brightness long press step down", 1, 255, Default: 85);
    }

    /// <summary>
    /// The average lux from which the lights go one step from Dark to Bright: below the first it is Dark, from the last it is Bright.
    /// The order does not matter, LuxBasedBrightness sorts them.
    /// </summary>
    public static class BrightnessDaylightSteps
    {
        public static readonly NumberSetting Step1 = new("Brightness daylight step 1", 0, 5000, Default: 20, Unit: "lx");
        public static readonly NumberSetting Step2 = new("Brightness daylight step 2", 0, 5000, Default: 50, Unit: "lx");
        public static readonly NumberSetting Step3 = new("Brightness daylight step 3", 0, 5000, Default: 100, Unit: "lx");
        public static readonly NumberSetting Step4 = new("Brightness daylight step 4", 0, 5000, Default: 200, Unit: "lx");
        public static readonly NumberSetting Step5 = new("Brightness daylight step 5", 0, 5000, Default: 500, Unit: "lx");
        public static readonly NumberSetting Step6 = new("Brightness daylight step 6", 0, 5000, Default: 1000, Unit: "lx");

        public static IReadOnlyList<NumberSetting> All { get; } = [Step1, Step2, Step3, Step4, Step5, Step6];
    }

    /// <summary>
    /// The settings of our own dashboard cards (DashboardCards), on the dashboard Card settings. The cards read the helpers
    /// themselves and have the same defaults in their code; NetDaemon only sets them back with the Reset buttons (CardSettingsApp).
    /// </summary>
    public static class CardFilament
    {
        /// <summary>The used part of a spool.</summary>
        public static readonly NumberSetting UsedPartDarker = new("Card used part darker", 0, 80, Default: 25, Unit: "%");
        
        /// <summary>How clear the line between the used part and the filament is, 0 is no line.</summary>
        public static readonly NumberSetting UsedPartLine = new("Card used part line", 0, 100, Default: 70, Unit: "%");

        /// <summary>The mark on a spool when there is another equal one.</summary>
        public static readonly SelectSetting ExtraSpool = new("Card extra spool", ["Off", "Corner", "Bar"], Default: "Corner");

        /// <summary>How clear the line of that corner or bar is, 0 is no line.</summary>
        public static readonly NumberSetting ExtraSpoolLine = new("Card extra spool line", 0, 100, Default: 35, Unit: "%");

        /// <summary>Where the used part shows.</summary>
        public static readonly ToggleSetting UsedPartInSlots = new("Card used part in slots", Default: true);
        public static readonly ToggleSetting UsedPartInPrintTools = new("Card used part in PrintTools", Default: true);
        public static readonly ToggleSetting UsedPartInSpools = new("Card used part in spools", Default: true);
        public static readonly ToggleSetting UsedPartInQueue = new("Card used part in queue", Default: true);
        public static readonly ToggleSetting UsedPartInSwatches = new("Card used part in swatches", Default: true);
        public static readonly ToggleSetting UsedPartInPopup = new("Card used part in popup", Default: false);
        public static readonly ToggleSetting UsedPartInInventory = new("Card used part in inventory", Default: false);

        /// <summary>How clear the look of a type is.</summary>
        public static readonly NumberSetting Silk = new("Card silk strength", 0, 100, Default: 65, Unit: "%");
        public static readonly NumberSetting Matte = new("Card matte strength", 0, 100, Default: 28, Unit: "%");
        public static readonly NumberSetting Fibre = new("Card fibre strength", 0, 100, Default: 35, Unit: "%");
        public static readonly NumberSetting Wood = new("Card wood strength", 0, 100, Default: 35, Unit: "%");
        public static readonly NumberSetting Glow = new("Card glow strength", 0, 100, Default: 85, Unit: "%");
        public static readonly NumberSetting Clear = new("Card clear strength", 0, 100, Default: 50, Unit: "%");

        public static readonly NumberSetting SwatchSize = new("Card swatch size", 14, 32, Default: 22, Unit: "px");

        /// <summary>0 is square, 50 is round.</summary>
        public static readonly NumberSetting SwatchRounding = new("Card swatch rounding", 0, 50, Default: 27, Unit: "%");
    }

    public static class CardSpools
    {
        public static readonly SelectSetting Sort = new("Card spools sort", ["Name", "Least left", "Most left"], Default: "Name");
        public static readonly SelectSetting OpenWith = new("Card spools open with", ["All", "In printer", "PLA", "PETG"], Default: "All");

        /// <summary>The weight turns orange below this.</summary>
        public static readonly NumberSetting LowBelow = new("Card spools low below", 0, 1000, Default: 150, Step: 10, Unit: "g");
        public static readonly ToggleSetting CombineEqual = new("Card spools combine equal", Default: true);

        /// <summary>Also resets the group CardFilament: they are on one page.</summary>
        public static readonly ButtonSetting Reset = new("Card reset filament");
    }

    public static class CardPrinter
    {
        public static readonly NumberSetting WaitingPrints = new("Card waiting prints", 1, 10, Default: 3);
        public static readonly NumberSetting LastPrints = new("Card last prints", 0, 20, Default: 5);

        /// <summary>What shows with a print.</summary>
        public static readonly ToggleSetting PrintTime = new("Card print time", Default: true);
        public static readonly ToggleSetting PrintWeight = new("Card print weight", Default: true);
        public static readonly ToggleSetting PrintMaterial = new("Card print material", Default: true);
        public static readonly ToggleSetting PrintPicture = new("Card print picture", Default: true);
        public static readonly ToggleSetting PrintTimelapse = new("Card print timelapse", Default: true);

        public static readonly NumberSetting RefreshQueue = new("Card refresh queue", 5, 120, Default: 10, Unit: "s");
        public static readonly NumberSetting RefreshOther = new("Card refresh other", 10, 300, Default: 30, Unit: "s");

        /// <summary>The filament popup opens on From the inventory instead of Set filament.</summary>
        public static readonly ToggleSetting InventoryFirst = new("Card inventory first", Default: true);

        /// <summary>What the drying popup fills in for Later and At time.</summary>
        public static readonly NumberSetting DryingLater = new("Card drying later", 0.5, 168, Default: 2, Step: 0.5, Unit: "h");
        public static readonly TimeSetting DryingAt = new("Card drying at", new TimeOnly(22, 0));

        /// <summary>The print hours per tool.</summary>
        public static readonly ToggleSetting ToolsBar = new("Card tools bar", Default: true);
        public static readonly ToggleSetting ToolsSwaps = new("Card tools swaps", Default: true);

        public static readonly ButtonSetting Reset = new("Card reset printer");
    }

    public static class CardHouse
    {
        public static readonly ToggleSetting StatusTasks = new("Card status tasks", Default: true);
        public static readonly ToggleSetting StatusUpdates = new("Card status updates", Default: true);
        public static readonly ToggleSetting StatusDevices = new("Card status devices", Default: true);
        public static readonly ToggleSetting StatusHideWhenFine = new("Card status hide when fine", Default: false);

        /// <summary>The four buttons of a bedtimer.</summary>
        public static readonly NumberSetting Bedtimer1 = new("Card bedtimer 1", 1, 180, Default: 10, Unit: "min");
        public static readonly NumberSetting Bedtimer2 = new("Card bedtimer 2", 1, 180, Default: 15, Unit: "min");
        public static readonly NumberSetting Bedtimer3 = new("Card bedtimer 3", 1, 180, Default: 20, Unit: "min");
        public static readonly NumberSetting Bedtimer4 = new("Card bedtimer 4", 1, 180, Default: 30, Unit: "min");

        /// <summary>The colour of the parts of Clean-E at or below this.</summary>
        public static readonly NumberSetting PartsOrange = new("Card parts orange", 0, 100, Default: 15, Unit: "%");
        public static readonly NumberSetting PartsRed = new("Card parts red", 0, 100, Default: 5, Unit: "%");

        /// <summary>The right end of the volume slider of the radio.</summary>
        public static readonly NumberSetting RadioMaxVolume = new("Card radio max volume", 10, 100, Default: 100, Step: 5, Unit: "%");
        public static readonly ToggleSetting SensorsAlwaysState = new("Card sensors always state", Default: false);

        public static readonly ToggleSetting MinecraftPlayers = new("Card Minecraft players", Default: true);
        public static readonly ToggleSetting MinecraftCpu = new("Card Minecraft CPU", Default: true);
        public static readonly ToggleSetting MinecraftMemory = new("Card Minecraft memory", Default: true);
        public static readonly ToggleSetting MinecraftPictures = new("Card Minecraft pictures", Default: true);

        /// <summary>Also resets the group CardGeneral: they are on one page.</summary>
        public static readonly ButtonSetting Reset = new("Card reset house");
    }

    /// <summary>The look of all our own cards.</summary>
    public static class CardGeneral
    {
        /// <summary>Buttons and sensors that are on.</summary>
        public static readonly SelectSetting OnColour = new("Card on colour", ["Yellow", "Orange", "Green", "Blue", "Purple"], Default: "Yellow");
        public static readonly NumberSetting OnStrength = new("Card on strength", 0, 100, Default: 22, Unit: "%");

        public static readonly SelectSetting Height = new("Card height", ["Compact", "Normal", "Large"], Default: "Normal");
        public static readonly NumberSetting LongPress = new("Card long press", 200, 2000, Default: 500, Step: 50, Unit: "ms");
    }
}
