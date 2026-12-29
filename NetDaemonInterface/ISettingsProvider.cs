using System;
using System.Reactive;

namespace NetDaemonInterface;

/// <summary>Reads the settings from <see cref="Settings"/>. A missing or unavailable helper gives the default of the setting.</summary>
public interface ISettingsProvider
{
    double Get(NumberSetting setting);
    bool Get(ToggleSetting setting);
    TimeOnly Get(TimeSetting setting);
    string Get(SelectSetting setting);

    /// <summary>The new value each time the helper changes in Home Assistant.</summary>
    IObservable<double> Changes(NumberSetting setting);
    IObservable<bool> Changes(ToggleSetting setting);
    IObservable<TimeOnly> Changes(TimeSetting setting);
    IObservable<string> Changes(SelectSetting setting);

    /// <summary>Each time the button is pressed in Home Assistant.</summary>
    IObservable<Unit> Presses(ButtonSetting setting);
}
