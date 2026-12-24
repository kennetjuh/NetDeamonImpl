using NetDaemonInterface;

namespace NetDaemonImpl
{
    public static class Helper
    {
        public static DayNightEnum GetDayNightState(IEntities entities)
        {
            if (Enum.TryParse(typeof(DayNightEnum), entities.InputSelect.DayNight.State, out var result))
            {
                if (result == null)
                {
                    return DayNightEnum.Day;
                }
                return (DayNightEnum)result;
            }
            return DayNightEnum.Day;
        }

        public static HouseStateEnum GetHouseState(IEntities entities)
        {
            if (Enum.TryParse(typeof(HouseStateEnum), entities.InputText.Housestate.State, out var result))
            {
                if (result == null)
                {
                    return HouseStateEnum.Awake;
                }
                return (HouseStateEnum)result;
            }
            return HouseStateEnum.Awake;
        }

        /// <summary>The phase of the alarm, from the setting Alarm state. An unknown value counts as Disarmed.</summary>
        public static AlarmStateEnum GetAlarmState(ISettingsProvider settingsProvider) =>
            Enum.TryParse<AlarmStateEnum>(settingsProvider.Get(Settings.Alarm.State), out var state) ? state : AlarmStateEnum.Disarmed;
    }
}
