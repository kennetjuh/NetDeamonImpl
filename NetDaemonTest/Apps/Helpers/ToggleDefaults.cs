using Moq;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Reactive.Subjects;

namespace NetDaemonTest.Apps.Helpers;

/// <summary>
/// The behaviour toggles have their default value unless a test sets them with Set, so tests of other behaviour do not
/// have to set them up. They are conditional setups: these are not checked by VerifyAll.
/// </summary>
public class ToggleDefaults
{
    private static readonly ToggleSetting[] Toggles =
    [
        Settings.Motion.LightsIndoors, Settings.Motion.LightVeranda, Settings.Camera.MarkReviewedWhenHome,
        Settings.PhoneNotifications.HouseStatus, Settings.PhoneNotifications.Doorbell,
        Settings.Heating.AskWhenLeaving, Settings.Heating.AskWhenComingHome,
        Settings.Waste.RemindTheDayBefore, Settings.Waste.AlreadyAtTheStreet, Settings.Dashboard.HideMenuForKids,
        Settings.KidsBedReminder.PhonesOfTheKids, Settings.KidsBedReminder.PhoneOfKen,
        Settings.Vacuum.CleanEveryNight, Settings.Vacuum.SkipNextRun,
        Settings.Printer.ReportFinished,
    ];

    private readonly Dictionary<ToggleSetting, bool> _values = [];
    private readonly Dictionary<ToggleSetting, Subject<bool>> _changes = [];

    public void Apply(Mock<ISettingsProvider> mock)
    {
        foreach (var toggle in Toggles)
        {
            _values[toggle] = toggle.Default;
            _changes[toggle] = new Subject<bool>();
            mock.When(() => true).Setup(x => x.Get(toggle)).Returns(() => _values[toggle]);
            mock.When(() => true).Setup(x => x.Changes(toggle)).Returns(() => _changes[toggle]);
        }
    }

    /// <summary>Like a change in Home Assistant: the new value is stored first, then the change is reported.</summary>
    public void Set(ToggleSetting toggle, bool value)
    {
        _values[toggle] = value;
        _changes[toggle].OnNext(value);
    }
}
