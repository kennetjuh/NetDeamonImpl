using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using Xunit;

namespace NetDaemonTest.Modules;

public class SettingsProviderTest
{
    private static readonly NumberSetting Brightness = new("Night brightness Hal", 1, 255, Default: 10);
    private static readonly ToggleSetting Alarm = new("Some alarm", Default: true);
    private static readonly TimeSetting Time = new("Some time", new TimeOnly(18, 30), EntityIdOverride: "input_datetime.sometime");
    private static readonly SelectSetting Schedule = new("Some schedule", ["A", "B", "C"], Default: "B");

    private readonly HaContextMock _ha = new(Moq.MockBehavior.Loose);
    private readonly SettingsProvider _provider;

    public SettingsProviderTest()
    {
        _provider = new SettingsProvider(_ha.Object);
    }

    [Fact]
    public void Get_ReadsHelperState()
    {
        _ha.TriggerStateChange("input_number.night_brightness_hal", new EntityState { State = "42.5" });
        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "off" });
        _ha.TriggerStateChange("input_datetime.sometime", new EntityState { State = "07:15:00" });

        Assert.Equal(42.5, _provider.Get(Brightness));
        Assert.False(_provider.Get(Alarm));
        Assert.Equal(new TimeOnly(7, 15), _provider.Get(Time));
    }

    [Fact]
    public void Get_MissingHelper_GivesDefault()
    {
        Assert.Equal(10, _provider.Get(Brightness));
        Assert.True(_provider.Get(Alarm));
        Assert.Equal(new TimeOnly(18, 30), _provider.Get(Time));
    }

    [Fact]
    public void Get_UnavailableHelper_GivesDefault()
    {
        _ha.TriggerStateChange("input_number.night_brightness_hal", new EntityState { State = "unavailable" });
        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "unavailable" });
        _ha.TriggerStateChange("input_datetime.sometime", new EntityState { State = "unknown" });

        Assert.Equal(10, _provider.Get(Brightness));
        Assert.True(_provider.Get(Alarm));
        Assert.Equal(new TimeOnly(18, 30), _provider.Get(Time));
    }

    [Fact]
    public void Changes_GivesNewValues_OnlyForThatHelper()
    {
        var brightness = new List<double>();
        var alarm = new List<bool>();
        var time = new List<TimeOnly>();
        _provider.Changes(Brightness).Subscribe(brightness.Add);
        _provider.Changes(Alarm).Subscribe(alarm.Add);
        _provider.Changes(Time).Subscribe(time.Add);

        _ha.TriggerStateChange("input_number.night_brightness_hal", new EntityState { State = "20" });
        _ha.TriggerStateChange("input_number.other", new EntityState { State = "30" });
        _ha.TriggerStateChange("input_number.night_brightness_hal", new EntityState { State = "25" });
        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "off" });
        _ha.TriggerStateChange("input_datetime.sometime", new EntityState { State = "19:00:00" });

        Assert.Equal([20, 25], brightness);
        Assert.Equal([false], alarm);
        Assert.Equal([new TimeOnly(19, 0)], time);
    }

    [Fact]
    public void Changes_ToggleOnAndRemovedHelper()
    {
        var alarm = new List<bool>();
        _provider.Changes(Alarm).Subscribe(alarm.Add);

        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "off" });
        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "on" });
        _ha.TriggerStateChange("input_boolean.some_alarm", new EntityState { State = "off" });
        _ha.Object.StateAllChangeSubject.OnNext(new StateChange(new Entity(_ha.Object, "input_boolean.some_alarm"), new EntityState { State = "off" }, null));

        Assert.Equal([false, true, false, true], alarm);
    }

    [Fact]
    public void Select_GetAndChanges()
    {
        Assert.Equal("B", _provider.Get(Schedule));

        var values = new List<string>();
        _provider.Changes(Schedule).Subscribe(values.Add);

        _ha.TriggerStateChange("input_select.some_schedule", new EntityState { State = "C" });
        Assert.Equal("C", _provider.Get(Schedule));
        _ha.TriggerStateChange("input_select.some_schedule", new EntityState { State = "C" });
        _ha.TriggerStateChange("input_select.other", new EntityState { State = "A" });
        _ha.TriggerStateChange("input_select.some_schedule", new EntityState { State = "Removed option" });
        Assert.Equal("B", _provider.Get(Schedule));
        _ha.TriggerStateChange("input_select.some_schedule", new EntityState { State = "A" });

        Assert.Equal(["C", "B", "A"], values);
    }

    [Fact]
    public void Get_ToggleOn_WinsFromDefaultOff()
    {
        var setting = new ToggleSetting("Off by default", Default: false);
        _ha.TriggerStateChange(setting.EntityId, new EntityState { State = "on" });

        Assert.True(_provider.Get(setting));
    }

    [Fact]
    public void Presses_OnlyRealPressesOfThatButton()
    {
        var button = new ButtonSetting("Some button");
        var presses = 0;
        _provider.Presses(button).Subscribe(_ => presses++);

        // Appears at the start of Home Assistant, never pressed before
        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "unknown" });
        Assert.Equal(0, presses);
        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "2026-12-25T10:00:00+00:00" });
        Assert.Equal(1, presses);
        _ha.TriggerStateChange("input_button.other", new EntityState { State = "unknown" });
        _ha.TriggerStateChange("input_button.other", new EntityState { State = "2026-12-25T10:00:00+00:00" });
        Assert.Equal(1, presses);

        // A restart of Home Assistant restores the last press
        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "unavailable" });
        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "2026-12-25T10:00:00+00:00" });
        Assert.Equal(1, presses);
        // Only an attribute changed
        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "2026-12-25T10:00:00+00:00" });
        Assert.Equal(1, presses);

        _ha.TriggerStateChange(button.EntityId, new EntityState { State = "2026-12-25T11:00:00+00:00" });
        Assert.Equal(2, presses);
    }
}
