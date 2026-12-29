using System.Globalization;
using System.Linq;

namespace NetDaemonImpl
{
    /// <summary>Facts for the house state picture. The counts are the same as on the dashboard HomeControl > Home.</summary>
    public static class HouseFacts
    {
        private static readonly string[] HomelabUpdatePrefixes = ["update.homelab_updates_", "binary_sensor.homelab_updates_"];

        /// <summary>Sunday first, like DayOfWeek. Fixed, so it does not depend on the languages installed on the server.</summary>
        private static readonly string[] Days = ["zo", "ma", "di", "wo", "do", "vr", "za"];

        /// <summary>A timestamp state as local time: "HH:mm" today, with the Dutch day before it ("vr 08:00") on another day, null when unknown.</summary>
        public static string? ScheduleTime(string? state, DateTimeOffset now)
        {
            if (!DateTimeOffset.TryParse(state, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }
            var local = TimeZoneInfo.ConvertTime(time, TimeZoneInfo.Local);
            var today = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).Date;
            var clock = local.ToString("HH:mm", CultureInfo.InvariantCulture);
            return local.Date == today ? clock : $"{Days[(int)local.DayOfWeek]} {clock}";
        }

        /// <summary>Homelab Updates entities that are on (an update or a problem) or unavailable.</summary>
        public static int HomelabUpdates(IHaContext haContext) =>
            haContext.GetAllEntities()
                .Where(e => HomelabUpdatePrefixes.Any(p => e.EntityId.StartsWith(p)))
                .Count(e => e.State is "on" or "unavailable");

        /// <summary>ZHA devices of which every entity is unavailable.</summary>
        public static int OfflineZhaDevices(IHaContext haContext) =>
            haContext.GetAllEntities()
                .Select(e => (Entity: e, Registration: e.Registration))
                .Where(x => x.Registration?.Platform == "zha" && x.Registration.Device?.Id is not null)
                .GroupBy(x => x.Registration!.Device!.Id)
                .Count(device => device.All(x => x.Entity.State == "unavailable"));
    }
}
