using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using System.Globalization;
using System.Linq;

namespace NetDaemonImpl.Modules
{
    public class SettingsProvider([FromKeyedServices(SharedHaContext.Key)] IHaContext haContext) : ISettingsProvider
    {
        public double Get(NumberSetting setting) => ParseNumber(State(setting), setting);

        public bool Get(ToggleSetting setting) => ParseToggle(State(setting), setting);

        public TimeOnly Get(TimeSetting setting) => ParseTime(State(setting), setting);

        public string Get(SelectSetting setting) => ParseSelect(State(setting), setting);

        public IObservable<double> Changes(NumberSetting setting) => StateChanges(setting).Select(s => ParseNumber(s, setting)).DistinctUntilChanged();

        public IObservable<bool> Changes(ToggleSetting setting) => StateChanges(setting).Select(s => ParseToggle(s, setting)).DistinctUntilChanged();

        public IObservable<TimeOnly> Changes(TimeSetting setting) => StateChanges(setting).Select(s => ParseTime(s, setting)).DistinctUntilChanged();

        public IObservable<string> Changes(SelectSetting setting) => StateChanges(setting).Select(s => ParseSelect(s, setting)).DistinctUntilChanged();

        private string? State(Setting setting) => haContext.GetState(setting.EntityId)?.State;

        private IObservable<string?> StateChanges(Setting setting) =>
            haContext.StateChanges().Where(x => x.Entity.EntityId == setting.EntityId).Select(x => x.New?.State);

        private static double ParseNumber(string? state, NumberSetting setting) =>
            double.TryParse(state, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : setting.Default;

        private static bool ParseToggle(string? state, ToggleSetting setting) => state switch
        {
            "on" => true,
            "off" => false,
            _ => setting.Default,
        };

        /// <summary>The chosen option, or the default when the helper holds no valid option.</summary>
        private static string ParseSelect(string? state, SelectSetting setting) =>
            state is not null && setting.Options.Contains(state) ? state : setting.Default;

        private static TimeOnly ParseTime(string? state, TimeSetting setting) =>
            TimeOnly.TryParse(state, CultureInfo.InvariantCulture, out var value) ? value : setting.Default;
    }
}
