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
        Assert.Equal("Night brightness Hal (1–255)", SettingsSync.RowName(Brightness));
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

    [Fact]
    public void RowNames_DashboardNameWins()
    {
        var setting = Brightness with { DashboardName = "Hall" };

        Assert.Equal("Hall (1–255)", SettingsSync.RowName(setting));
        Assert.Equal("Hall (1–255)", SettingsSync.ShortRowName(Sections[1], setting));
        Assert.Equal("Night brightness Hal", SettingsSync.HelperData(setting)["name"]);
    }

    [Fact]
    public void ShortRowName_LeavesOutTheSection()
    {
        var section = new SettingSection("Night brightness", [Brightness]);

        Assert.Equal("Hal (1–255)", SettingsSync.ShortRowName(section, Brightness));
        Assert.Equal("Start time", SettingsSync.ShortRowName(new("Holiday", []), new TimeSetting("Holiday start time", new TimeOnly(10, 0))));
        Assert.Equal("Day night", SettingsSync.ShortRowName(new("Day night", []), new ToggleSetting("Day night")));
        Assert.Equal("Veranda motion light", SettingsSync.ShortRowName(new("Motion", []), new ToggleSetting("Veranda motion light")));
    }

    private static readonly SettingSection Holiday = new("Holiday",
        [new ToggleSetting("Holiday radio"), new NumberSetting("Holiday volume", 1, 50, Default: 10, Unit: "%"), new TimeSetting("Holiday bedtime", new TimeOnly(22, 0))], "mdi:palm-tree");
    private static readonly SettingSection DayNight = new("Day night",
        [new ToggleSetting("Day night"), new ToggleSetting("Night a"), new ToggleSetting("Night b")]);
    private static readonly SettingSection Kids = new("Kids", [Alarm, Time]);
    private static readonly SettingSection Christmas = new("Christmas", [new ToggleSetting("Christmas")]);

    private static JsonObject Merge(JsonObject config, params SettingSection[] sections) =>
        SettingsSync.MergeSettingsViews(config, "my-dashboard", "settings", "Settings", sections);

    private static List<string?> Paths(JsonObject config) => config["views"]!.AsArray().Select(v => (string?)v!["path"]).ToList();

    private static JsonArray Buttons(JsonObject config, int view = 0) => config["views"]![view]!["cards"]![0]!["cards"]![0]!["cards"]!.AsArray();

    private static List<string?> Names(JsonArray cards) => cards.Select(c => (string?)c!["name"]).ToList();

    private static List<string?> Entities(JsonNode card) => card["entities"]!.AsArray().Select(e => (string?)e!["entity"]).ToList();

    [Fact]
    public void MergeSettingsViews_ButtonsForLargeSections_OneCardForSmallSections()
    {
        var config = Merge(new JsonObject { ["views"] = new JsonArray(new JsonObject { ["path"] = "other" }) }, Kids, Holiday, Christmas, DayNight);

        Assert.Equal(["other", "settings", "settings-holiday", "settings-day-night"], Paths(config));
        var start = config["views"]![1]!;
        Assert.Equal("masonry", (string?)start["type"]);
        Assert.Equal("Settings", (string?)start["title"]);
        Assert.Equal(2, start["cards"]!.AsArray().Count);
        var buttons = Buttons(config, view: 1);
        Assert.Equal(["Holiday", "Day night"], Names(buttons));
        Assert.Equal(["mdi:palm-tree", SettingSection.DefaultIcon], buttons.Select(b => (string?)b!["icon"]));
        Assert.Equal(
            ["/my-dashboard/settings-holiday", "/my-dashboard/settings-day-night"],
            buttons.Select(b => (string?)b!["tap_action"]!["navigation_path"]));
        var general = start["cards"]![1]!;
        Assert.Equal(SettingsSync.SmallSectionsTitle, (string?)general["title"]);
        Assert.Equal(["input_boolean.kids_alarm", "input_datetime.beddenalarmkids", "input_boolean.christmas"], Entities(general));
        Assert.Equal("Kids alarm", (string?)general["entities"]![0]!["name"]);
    }

    [Fact]
    public void MergeSettingsViews_PageHasBackAndShortNames()
    {
        var config = Merge(new JsonObject(), Holiday);

        var page = config["views"]![1]!;
        Assert.Equal("Holiday", (string?)page["title"]);
        Assert.Equal("mdi:palm-tree", (string?)page["icon"]);
        var back = page["cards"]![0]!;
        Assert.Equal("Back", (string?)back["heading"]);
        Assert.Equal("/my-dashboard/settings", (string?)back["tap_action"]!["navigation_path"]);
        var card = page["cards"]![1]!;
        Assert.Equal("entities", (string?)card["type"]);
        Assert.Equal("Holiday", (string?)card["title"]);
        Assert.Equal(SettingsSync.TitleStyle, (string?)card["card_mod"]!["style"]);
        Assert.False((bool?)card["show_header_toggle"]);
        Assert.Equal(["input_boolean.holiday_radio", "input_number.holiday_volume", "input_datetime.holiday_bedtime"], Entities(card));
        Assert.Equal(["Radio", "Volume (1–50)", "Bedtime"], Names(card["entities"]!.AsArray()));
    }

    [Fact]
    public void MergeSettingsViews_OnlySmallOrOnlyLargeSections_HasNoEmptyCard()
    {
        var small = Merge(new JsonObject(), Kids);
        var large = Merge(new JsonObject(), Holiday);

        Assert.Equal("entities", (string?)Assert.Single(small["views"]![0]!["cards"]!.AsArray())!["type"]);
        Assert.Equal("custom:stack-in-card", (string?)Assert.Single(large["views"]![0]!["cards"]!.AsArray())!["type"]);
    }

    [Fact]
    public void MergeSettingsViews_FromOneCardPerSection_KeepsOrder()
    {
        var config = JsonNode.Parse("""
            {"views":[{"title":"Settings","path":"settings","theme":"x","type":"masonry","badges":[],"cards":[
                {"type":"entities","title":"Christmas","show_header_toggle":false,"entities":[{"entity":"input_boolean.christmas"}]},
                {"type":"entities","title":"Day night","entities":[{"entity":"input_boolean.day_night"}]},
                {"type":"entities","title":"Holiday","entities":[{"entity":"input_boolean.holiday_radio"}]}
            ]},{"path":"other"}]}
            """)!.AsObject();

        Merge(config, Kids, Holiday, Christmas, DayNight);

        Assert.Equal(["settings", "settings-day-night", "settings-holiday", "other"], Paths(config));
        var start = config["views"]![0]!;
        Assert.Equal("x", (string?)start["theme"]);
        Assert.Null(start["badges"]);
        Assert.Equal(["Day night", "Holiday"], Names(Buttons(config)));
        Assert.Equal(["input_boolean.christmas", "input_boolean.kids_alarm", "input_datetime.beddenalarmkids"], Entities(start["cards"]![1]!));
    }

    [Fact]
    public void MergeSettingsViews_RunAgain_KeepsButtonOrder_RemovesOldPages()
    {
        var config = Merge(new JsonObject(), Holiday, DayNight);
        var buttons = Buttons(config);
        var holiday = buttons[0]!;
        buttons.RemoveAt(0);
        buttons.Add(holiday);

        Merge(config, Holiday, DayNight);

        Assert.Equal(["Day night", "Holiday"], Names(Buttons(config)));
        Assert.Equal(["settings", "settings-day-night", "settings-holiday"], Paths(config));

        Merge(config, Holiday);

        Assert.Equal(["settings", "settings-holiday"], Paths(config));
    }
}
