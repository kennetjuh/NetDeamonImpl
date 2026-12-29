using Generate;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NetDaemonTest;

public class SettingsSyncTest
{
    private static readonly NumberSetting Brightness = new("Night brightness Hal", 1, 255, Default: 10, Step: 1, Unit: "%");
    private static readonly ToggleSetting Alarm = new("Kids alarm", Default: true);
    private static readonly TimeSetting Time = new("Kids time", new TimeOnly(20, 30), EntityIdOverride: "input_datetime.beddenalarmkids");

    private static readonly IReadOnlyList<Setting> All = [Alarm, Time, Brightness];

    private static RegistryEntity Entity(string entityId, string platform, string? uniqueId = "id", params string[] labels) =>
        new(entityId, platform, uniqueId, null, labels);

    [Fact]
    public void HelperCommands_CreatesMissing_UpdatesExisting()
    {
        var registry = new[] { Entity("input_datetime.beddenalarmkids", "input_datetime", "beddenalarmkids") };

        var (commands, problems) = SettingsSync.HelperCommands(All, registry, new HashSet<string>());

        Assert.Empty(problems);
        Assert.Equal(["input_boolean/create", "input_datetime/update", "input_number/create"], commands.Select(c => c.Type));
        Assert.Equal("beddenalarmkids", commands[1].Data["input_datetime_id"]);
        Assert.Equal("Kids time", commands[1].Data["name"]);
    }

    [Fact]
    public void HelperCommands_YamlHelper_IsAProblem()
    {
        var (commands, problems) = SettingsSync.HelperCommands(All, [], new HashSet<string> { "input_boolean.kids_alarm" });

        Assert.DoesNotContain(commands, c => c.Type == "input_boolean/create");
        Assert.Contains("configuration.yaml", Assert.Single(problems));
    }

    [Fact]
    public void HelperCommands_EntityFromOtherIntegration_IsAProblem()
    {
        var registry = new[] { Entity("input_boolean.kids_alarm", "template"), Entity("input_number.night_brightness_hal", "input_number", uniqueId: null) };

        var (commands, problems) = SettingsSync.HelperCommands(All, registry, new HashSet<string>());

        Assert.Equal(2, problems.Count);
        Assert.Equal(["input_datetime/create"], commands.Select(c => c.Type));
    }

    [Fact]
    public void HelperCommands_TwoSettingsWithSameEntity_Throws()
    {
        IReadOnlyList<Setting> settings = [Alarm, new ToggleSetting("Kids alarm")];

        Assert.Throws<InvalidOperationException>(() => SettingsSync.HelperCommands(settings, [], new HashSet<string>()));
    }

    [Fact]
    public void HelperData_HasNoInitialValue()
    {
        var number = SettingsSync.HelperData(Brightness);
        var toggle = SettingsSync.HelperData(Alarm);
        var time = SettingsSync.HelperData(Time);

        Assert.Equal(1.0, number["min"]);
        Assert.Equal(255.0, number["max"]);
        Assert.Equal("box", number["mode"]);
        Assert.Equal("%", number["unit_of_measurement"]);
        Assert.Equal("Kids alarm", toggle["name"]);
        Assert.Equal(false, time["has_date"]);
        Assert.Equal(true, time["has_time"]);
        Assert.All(new[] { number, toggle, time }, data => Assert.False(data.ContainsKey("initial")));
    }

    private sealed record TextSetting() : Setting("Some text", null)
    {
        public override string Domain => "input_text";
    }

    [Fact]
    public void HelperData_NumberWithoutUnit_HasNoUnitField()
    {
        var data = SettingsSync.HelperData(new NumberSetting("No unit", 0, 10, Default: 1));

        Assert.False(data.ContainsKey("unit_of_measurement"));
    }

    [Fact]
    public void UnknownSettingType_Throws()
    {
        Assert.Throws<NotSupportedException>(() => SettingsSync.HelperData(new TextSetting()));
        Assert.Throws<NotSupportedException>(() => SettingsSync.SetDefaultServiceCall(new TextSetting()));
    }

    [Fact]
    public void SetDefaultServiceCall_PerType()
    {
        var number = SettingsSync.SetDefaultServiceCall(Brightness)!;
        var toggleOn = SettingsSync.SetDefaultServiceCall(Alarm)!;
        var toggleOff = SettingsSync.SetDefaultServiceCall(new ToggleSetting("Off by default"))!;
        var time = SettingsSync.SetDefaultServiceCall(Time)!;

        Assert.Equal("set_value", number["service"]);
        Assert.Equal(10.0, ((Dictionary<string, object?>)number["service_data"]!)["value"]);
        Assert.Equal("turn_on", toggleOn["service"]);
        Assert.Equal("turn_off", toggleOff["service"]);
        Assert.Equal("input_datetime", time["domain"]);
        Assert.Equal("20:30:00", ((Dictionary<string, object?>)time["service_data"]!)["time"]);
        Assert.Equal("input_datetime.beddenalarmkids", ((Dictionary<string, object?>)time["target"]!)["entity_id"]);
    }

    [Fact]
    public void SelectSetting_HelperDataAndDefault()
    {
        var select = new SelectSetting("Day night", ["Day", "Night"], Default: "Night");

        var data = SettingsSync.HelperData(select);
        var call = SettingsSync.SetDefaultServiceCall(select)!;

        Assert.Equal("input_select.day_night", select.EntityId);
        Assert.Equal("Day night", data["name"]);
        Assert.Equal(["Day", "Night"], (List<string>)data["options"]!);
        Assert.False(data.ContainsKey("initial"));
        Assert.Equal("input_select", call["domain"]);
        Assert.Equal("select_option", call["service"]);
        Assert.Equal("Night", ((Dictionary<string, object?>)call["service_data"]!)["option"]);
    }

    [Fact]
    public void LabelUpdates_KeepsOtherLabels()
    {
        var registry = new[]
        {
            Entity("input_boolean.kids_alarm", "input_boolean", "kids_alarm", "kids"),
            Entity("input_datetime.beddenalarmkids", "input_datetime", "beddenalarmkids", "netdaemon_setting"),
        };

        var update = Assert.Single(SettingsSync.LabelUpdates(All, registry, "netdaemon_setting"));

        Assert.Equal("input_boolean.kids_alarm", update.EntityId);
        Assert.Equal(["kids", "netdaemon_setting"], update.Labels);
    }

    [Fact]
    public void Orphans_AndMissing()
    {
        var registry = new[]
        {
            Entity("input_boolean.kids_alarm", "input_boolean", "kids_alarm", "netdaemon_setting"),
            Entity("input_number.old_setting", "input_number", "old_setting", "netdaemon_setting"),
            Entity("input_number.unrelated", "input_number", "unrelated"),
        };

        Assert.Equal(["input_number.old_setting"], SettingsSync.Orphans(All, registry, "netdaemon_setting"));
        Assert.Equal(["input_datetime.beddenalarmkids", "input_number.night_brightness_hal"], SettingsSync.Missing(All, registry));
    }

    [Fact]
    public void ButtonSetting_HasOnlyAName_AndNoDefault()
    {
        var button = new ButtonSetting("Dashboard generate");

        Assert.Equal("input_button.dashboard_generate", button.EntityId);
        Assert.Equal("Dashboard generate", Assert.Single(SettingsSync.HelperData(button)).Value);
        Assert.Null(SettingsSync.SetDefaultServiceCall(button));
    }
}
