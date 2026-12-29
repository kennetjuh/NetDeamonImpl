using NetDaemonInterface;

namespace NetDaemonImpl
{
    public static class Helper
    {
        public static DayNightEnum GetDayNightState(IEntities entities) =>
            Enum.TryParse<DayNightEnum>(entities.InputSelect.DayOrNight.State, out var state) ? state : DayNightEnum.Day;

        public static HouseStateEnum GetHouseState(IEntities entities) =>
            Enum.TryParse<HouseStateEnum>(entities.InputText.Housestate.State, out var state) ? state : HouseStateEnum.Home;

        /// <summary>The phase of the alarm, from the setting Alarm state. An unknown value counts as Disarmed.</summary>
        public static AlarmStateEnum GetAlarmState(ISettingsProvider settingsProvider) =>
            Enum.TryParse<AlarmStateEnum>(settingsProvider.Get(Settings.Alarm.State), out var state) ? state : AlarmStateEnum.Disarmed;
    }
}
