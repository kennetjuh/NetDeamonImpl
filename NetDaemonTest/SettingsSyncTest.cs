using Generate;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace NetDaemonTest;

public class SettingsSyncTest
{
    private static readonly NumberSetting Brightness = new("Night brightness Hal", 1, 255, Default: 10, Step: 1, Unit: "%");
    private static readonly ToggleSetting Alarm = new("Kids alarm", Default: true);
    private static readonly TimeSetting Time = new("Kids time", new TimeOnly(20, 30), EntityIdOverride: "input_datetime.beddenalarmkids");

    private static readonly IReadOnlyList<SettingSection> Sections =
    [
        new("Kids", [Alarm, Time]),
        new("Night brightness", [Brightness]),
    ];

    private static RegistryEntity Entity(string entityId, string platform, string? uniqueId = "id", params string[] labels) =>
        new(entityId, platform, uniqueId, null, labels);

    [Fact]
    public void HelperCommands_CreatesMissing_UpdatesExisting()
    {
        var registry = new[] { Entity("input_datetime.beddenalarmkids", "input_datetime", "beddenalarmkids") };

        var (commands, problems) = SettingsSync.HelperCommands(Sections, registry, new HashSet<string>());

        Assert.Empty(problems);
        Assert.Equal(["input_boolean/create", "input_datetime/update", "input_number/create"], commands.Select(c => c.Type));
        Assert.Equal("beddenalarmkids", commands[1].Data["input_datetime_id"]);
        Assert.Equal("Kids time", commands[1].Data["name"]);
    }

    [Fact]
    public void HelperCommands_YamlHelper_IsAProblem()
    {
        var (commands, problems) = SettingsSync.HelperCommands(Sections, [], new HashSet<string> { "input_boolean.kids_alarm" });

        Assert.DoesNotContain(commands, c => c.Type == "input_boolean/create");
        Assert.Contains("configuration.yaml", Assert.Single(problems));
    }

    [Fact]
    public void HelperCommands_EntityFromOtherIntegration_IsAProblem()
    {
        var registry = new[] { Entity("input_boolean.kids_alarm", "template"), Entity("input_number.night_brightness_hal", "input_number", uniqueId: null) };

        var (commands, problems) = SettingsSync.HelperCommands(Sections, registry, new HashSet<string>());

        Assert.Equal(2, problems.Count);
        Assert.Equal(["input_datetime/create"], commands.Select(c => c.Type));
    }

    [Fact]
    public void HelperCommands_TwoSettingsWithSameEntity_Throws()
    {
        IReadOnlyList<SettingSection> sections = [new("A", [Alarm, new ToggleSetting("Kids alarm")])];

        Assert.Throws<InvalidOperationException>(() => SettingsSync.HelperCommands(sections, [], new HashSet<string>()));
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
    public void RowName_NumberShowsRange()
    {
        Assert.Equal("Night brightness Hal (1–255 %)", SettingsSync.RowName(Brightness));
        Assert.Equal("Elevation (-20–10.5)", SettingsSync.RowName(new NumberSetting("Elevation", -20, 10.5, Default: 0)));
        Assert.Equal("Kids alarm", SettingsSync.RowName(Alarm));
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
        var number = SettingsSync.SetDefaultServiceCall(Brightness);
        var toggleOn = SettingsSync.SetDefaultServiceCall(Alarm);
        var toggleOff = SettingsSync.SetDefaultServiceCall(new ToggleSetting("Off by default"));
        var time = SettingsSync.SetDefaultServiceCall(Time);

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
        var call = SettingsSync.SetDefaultServiceCall(select);

        Assert.Equal("input_select.day_night", select.EntityId);
        Assert.Equal("Day night", data["name"]);
        Assert.Equal(["Day", "Night"], (List<string>)data["options"]!);
        Assert.False(data.ContainsKey("initial"));
        Assert.Equal("input_select", call["domain"]);
        Assert.Equal("select_option", call["service"]);
        Assert.Equal("Night", ((Dictionary<string, object?>)call["service_data"]!)["option"]);
        Assert.Equal("Day night", SettingsSync.RowName(select));
    }

    [Fact]
    public void LabelUpdates_KeepsOtherLabels()
    {
        var registry = new[]
        {
            Entity("input_boolean.kids_alarm", "input_boolean", "kids_alarm", "kids"),
            Entity("input_datetime.beddenalarmkids", "input_datetime", "beddenalarmkids", "netdaemon_setting"),
        };

        var update = Assert.Single(SettingsSync.LabelUpdates(Sections, registry, "netdaemon_setting"));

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

        Assert.Equal(["input_number.old_setting"], SettingsSync.Orphans(Sections, registry, "netdaemon_setting"));
        Assert.Equal(["input_datetime.beddenalarmkids", "input_number.night_brightness_hal"], SettingsSync.Missing(Sections, registry));
    }

    private static List<string?> CardTitles(JsonObject view) => view["cards"]!.AsArray().Select(c => (string?)c!["title"]).ToList();

    [Fact]
    public void MergeSettingsView_NewView_CardPerGroupInCodeOrder()
    {
        var config = new JsonObject { ["views"] = new JsonArray(new JsonObject { ["path"] = "other" }) };

        SettingsSync.MergeSettingsView(config, "settings", "Settings", Sections);

        var view = config["views"]![1]!.AsObject();
        Assert.Equal("masonry", (string?)view["type"]);
        Assert.Equal("Settings", (string?)view["title"]);
        Assert.Equal(["Kids", "Night brightness"], CardTitles(view));
        var card = view["cards"]![0]!;
        Assert.Equal("entities", (string?)card["type"]);
        Assert.Equal(SettingsSync.TitleStyle, (string?)card["card_mod"]!["style"]);
        Assert.False((bool?)card["show_header_toggle"]);
        Assert.Equal(["input_boolean.kids_alarm", "input_datetime.beddenalarmkids"], card["entities"]!.AsArray().Select(e => (string?)e!["entity"]));
        Assert.Equal("other", (string?)config["views"]![0]!["path"]);
    }

    [Fact]
    public void MergeSettingsView_KeepsCardOrder_AddsNew_RemovesOld()
    {
        var config = JsonNode.Parse("""
            {"views":[{"title":"Settings","path":"settings","theme":"x","type":"masonry","badges":[],"cards":[
                {"type":"entities","title":"Removed group","entities":[]},
                {"type":"entities","title":"Night brightness","entities":[]},
                {"type":"markdown","content":"no title"}
            ]}]}
            """)!.AsObject();

        SettingsSync.MergeSettingsView(config, "settings", "Settings", Sections);

        var view = config["views"]![0]!.AsObject();
        Assert.Equal("x", (string?)view["theme"]);
        Assert.Null(view["badges"]);
        Assert.Equal(["Night brightness", "Kids"], CardTitles(view));
        Assert.Equal("input_number.night_brightness_hal", (string?)view["cards"]![0]!["entities"]![0]!["entity"]);
    }

    [Fact]
    public void MergeSettingsView_FromSectionsLayout_KeepsOrderAndBecomesMasonry()
    {
        var config = JsonNode.Parse("""
            {"views":[{"path":"settings","type":"sections","sections":[
                {"type":"grid","cards":[{"type":"entities","title":"Night brightness","entities":[]}]},
                {"type":"grid","cards":[{"type":"heading","heading":"Kids"},{"type":"entities","entities":[]}]},
                {"type":"grid","cards":[{"type":"markdown","content":"no heading"}]},
                {"type":"grid"}
            ]}]}
            """)!.AsObject();

        SettingsSync.MergeSettingsView(config, "settings", "Settings", Sections);

        var view = config["views"]![0]!.AsObject();
        Assert.Equal("masonry", (string?)view["type"]);
        Assert.Null(view["sections"]);
        Assert.Equal(["Night brightness", "Kids"], CardTitles(view));
    }

    [Fact]
    public void MergeSettingsView_EmptyDashboard_RunTwice()
    {
        var empty = new JsonObject();
        SettingsSync.MergeSettingsView(empty, "settings", "Settings", Sections);
        SettingsSync.MergeSettingsView(empty, "settings", "Settings", Sections);

        Assert.Equal(["Kids", "Night brightness"], CardTitles(empty["views"]![0]!.AsObject()));
    }
}
