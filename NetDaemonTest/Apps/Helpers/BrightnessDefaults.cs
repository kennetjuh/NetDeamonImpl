using Moq;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;

namespace NetDaemonTest.Apps.Helpers;

/// <summary>
/// The brightness settings have their default value unless a test sets them with Set, like the toggles in
/// ToggleDefaults: they are conditional setups, which are not checked by VerifyAll.
/// </summary>
public class BrightnessDefaults
{
    /// <summary>The settings in all groups about brightness.</summary>
    public static IReadOnlyList<NumberSetting> All { get; } =
        new[] { typeof(Settings.BrightnessByDaylight), typeof(Settings.BrightnessFixed), typeof(Settings.BrightnessButtonPresses), typeof(Settings.BrightnessDaylightSteps) }
            .SelectMany(SettingCatalog.Of).Cast<NumberSetting>().ToList();

    private readonly Dictionary<NumberSetting, double> _values = [];

    public void Apply(Mock<ISettingsProvider> mock)
    {
        foreach (var setting in All)
        {
            _values[setting] = setting.Default;
            mock.When(() => true).Setup(x => x.Get(setting)).Returns(() => _values[setting]);
        }
    }

    public void Set(NumberSetting setting, double value) => _values[setting] = value;
}
