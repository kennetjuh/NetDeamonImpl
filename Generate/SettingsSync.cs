using System.Globalization;
using System.Text.Json.Nodes;
using NetDaemonInterface;

namespace Generate;

public sealed record RegistryEntity(string EntityId, string Platform, string? UniqueId, string? DeviceId, IReadOnlyList<string> Labels);

public sealed record HelperCommand(string Type, IReadOnlyDictionary<string, object?> Data, string Description);

public sealed record LabelUpdate(string EntityId, IReadOnlyList<string> Labels);

/// <summary>
/// Works out what Generate changes in Home Assistant for the settings in Settings.cs.
/// It only creates and updates helpers and labels; it never removes a helper.
/// </summary>
public static class SettingsSync
{
    public const string LabelName = "netdaemon-setting";

    public static IReadOnlyList<Setting> All(IReadOnlyList<SettingSection> sections) => sections.SelectMany(s => s.Settings).ToList();

    /// <summary>Create helpers that are missing, update the others (name, range). Problems are helpers Generate cannot manage.</summary>
    public static (IReadOnlyList<HelperCommand> Commands, IReadOnlyList<string> Problems) HelperCommands(
        IReadOnlyList<SettingSection> sections, IReadOnlyList<RegistryEntity> registry, IReadOnlySet<string> stateEntityIds)
    {
        var commands = new List<HelperCommand>();
        var problems = new List<string>();
        var byEntityId = registry.ToDictionary(e => e.EntityId);

        var duplicate = All(sections).GroupBy(s => s.EntityId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"More than one setting uses {duplicate.Key}. Give them different names.");
        }

        foreach (var setting in All(sections))
        {
            if (byEntityId.TryGetValue(setting.EntityId, out var entity))
            {
                if (entity.Platform != setting.Domain || entity.UniqueId is null)
                {
                    problems.Add($"{setting.EntityId} is not a helper made in the UI ({entity.Platform}), so Generate cannot manage it.");
                    continue;
                }
                var data = new Dictionary<string, object?>(HelperData(setting)) { [$"{setting.Domain}_id"] = entity.UniqueId };
                commands.Add(new HelperCommand($"{setting.Domain}/update", data, $"Update {setting.EntityId}"));
            }
            else if (stateEntityIds.Contains(setting.EntityId))
            {
                problems.Add($"{setting.EntityId} is defined in YAML. Remove it from configuration.yaml so Generate can create it as a UI helper.");
            }
            else
            {
                commands.Add(new HelperCommand($"{setting.Domain}/create", HelperData(setting), $"Create {setting.EntityId}"));
            }
        }
        return (commands, problems);
    }

    /// <summary>
    /// The helper fields Home Assistant needs to create or update the helper. There is deliberately no "initial":
    /// with an initial value Home Assistant resets the helper to it at every restart.
    /// </summary>
    public static IReadOnlyDictionary<string, object?> HelperData(Setting setting) => setting switch
    {
        NumberSetting n => NumberData(n),
        ToggleSetting t => new Dictionary<string, object?>
        {
            ["name"] = t.Name,
        },
        TimeSetting t => new Dictionary<string, object?>
        {
            ["name"] = t.Name,
            ["has_date"] = false,
            ["has_time"] = true,
        },
        SelectSetting s => new Dictionary<string, object?>
        {
            ["name"] = s.Name,
            ["options"] = s.Options.ToList(),
        },
        _ => throw new NotSupportedException($"Setting type {setting.GetType().Name} is not supported."),
    };

    private static Dictionary<string, object?> NumberData(NumberSetting n)
    {
        var data = new Dictionary<string, object?>
        {
            ["name"] = n.Name,
            ["min"] = n.Min,
            ["max"] = n.Max,
            ["step"] = n.Step,
            ["mode"] = "box",
        };
        // Home Assistant refuses a null unit, so leave the field out when there is none.
        if (n.Unit is not null)
        {
            data["unit_of_measurement"] = n.Unit;
        }
        return data;
    }

    /// <summary>The service call that gives a newly created helper the default value of the setting.</summary>
    public static IReadOnlyDictionary<string, object?> SetDefaultServiceCall(Setting setting)
    {
        var (service, data) = setting switch
        {
            NumberSetting n => ("set_value", new Dictionary<string, object?> { ["value"] = n.Default }),
            ToggleSetting t => (t.Default ? "turn_on" : "turn_off", new Dictionary<string, object?>()),
            TimeSetting t => ("set_datetime", new Dictionary<string, object?> { ["time"] = t.Default.ToString("HH:mm:ss", CultureInfo.InvariantCulture) }),
            SelectSetting s => ("select_option", new Dictionary<string, object?> { ["option"] = s.Default }),
            _ => throw new NotSupportedException($"Setting type {setting.GetType().Name} is not supported."),
        };
        return new Dictionary<string, object?>
        {
            ["domain"] = setting.Domain,
            ["service"] = service,
            ["service_data"] = data,
            ["target"] = new Dictionary<string, object?> { ["entity_id"] = setting.EntityId },
        };
    }

    /// <summary>Settings whose helper does not have the label yet.</summary>
    public static IReadOnlyList<LabelUpdate> LabelUpdates(IReadOnlyList<SettingSection> sections, IReadOnlyList<RegistryEntity> registry, string labelId)
    {
        var byEntityId = registry.ToDictionary(e => e.EntityId);
        return All(sections)
            .Where(s => byEntityId.TryGetValue(s.EntityId, out var e) && !e.Labels.Contains(labelId))
            .Select(s => new LabelUpdate(s.EntityId, [.. byEntityId[s.EntityId].Labels, labelId]))
            .ToList();
    }

    /// <summary>Helpers with the label that are no longer in Settings.cs. Generate only reports them.</summary>
    public static IReadOnlyList<string> Orphans(IReadOnlyList<SettingSection> sections, IReadOnlyList<RegistryEntity> registry, string labelId)
    {
        var inCode = All(sections).Select(s => s.EntityId).ToHashSet();
        return registry.Where(e => e.Labels.Contains(labelId) && !inCode.Contains(e.EntityId)).Select(e => e.EntityId).OrderBy(e => e, StringComparer.Ordinal).ToList();
    }

    /// <summary>Settings that still have no helper after the sync.</summary>
    public static IReadOnlyList<string> Missing(IReadOnlyList<SettingSection> sections, IReadOnlyList<RegistryEntity> registry)
    {
        var known = registry.Select(e => e.EntityId).ToHashSet();
        return All(sections).Where(s => !known.Contains(s.EntityId)).Select(s => s.EntityId).ToList();
    }

    /// <summary>A section with at most this many settings is shown on the start page instead of on its own page.</summary>
    public const int MaxSettingsOnStartPage = 2;

    /// <summary>The title of the card on the start page with the settings of all small sections.</summary>
    public const string SmallSectionsTitle = "General";

    /// <summary>
    /// Writes the settings views of a dashboard: a start page with a button per section and one card with the
    /// settings of the small sections, followed by one page per button. The order of the sections on the start page
    /// is kept, so the owner can change it in Home Assistant; new sections go at the end. Pages of sections that are
    /// no longer in the code are removed. Other views of the dashboard are not touched.
    /// </summary>
    public static JsonObject MergeSettingsViews(JsonObject config, string dashboard, string viewPath, string viewTitle, IReadOnlyList<SettingSection> sections)
    {
        var views = config["views"] as JsonArray ?? [];
        config["views"] = views;
        var start = views.OfType<JsonObject>().FirstOrDefault(v => (string?)v["path"] == viewPath);
        if (start is null)
        {
            start = new JsonObject { ["title"] = viewTitle, ["path"] = viewPath };
            views.Add(start);
        }

        var startUrl = $"/{dashboard}/{viewPath}";
        var ordered = KeepOrder(start, sections, startUrl);
        var large = ordered.Where(s => s.Settings.Count > MaxSettingsOnStartPage).ToList();
        var small = ordered.Where(s => s.Settings.Count <= MaxSettingsOnStartPage).ToList();

        start["type"] = "masonry";
        start["icon"] = "mdi:view-grid-outline";
        start.Remove("sections");
        start.Remove("badges");
        var cards = new JsonArray();
        if (large.Count > 0)
        {
            cards.Add(ButtonGrid(large, startUrl));
        }
        if (small.Count > 0)
        {
            // Full names: the title of this card does not say which section a setting belongs to.
            cards.Add(Card(SmallSectionsTitle, small.SelectMany(s => s.Settings).Select(s => (s, RowName(s)))));
        }
        start["cards"] = cards;

        foreach (var page in views.OfType<JsonObject>().Where(v => ((string?)v["path"])?.StartsWith($"{viewPath}-", StringComparison.Ordinal) == true).ToList())
        {
            views.Remove(page);
        }
        var index = views.IndexOf(start);
        foreach (var section in large)
        {
            views.Insert(++index, Page(section, viewPath, startUrl));
        }
        return config;
    }

    /// <summary>The sections in the order in which their button or their settings are on the start page now, new sections last.</summary>
    private static List<SettingSection> KeepOrder(JsonObject start, IReadOnlyList<SettingSection> sections, string startUrl)
    {
        var current = Strings(start).ToList();
        return sections
            .OrderBy(section =>
            {
                var marks = section.Settings.Select(s => s.EntityId).Append(PagePath(section, startUrl)).ToHashSet();
                var position = current.FindIndex(marks.Contains);
                return position < 0 ? int.MaxValue : position;
            })
            .ToList();
    }

    /// <summary>All text values in a piece of dashboard configuration, in order.</summary>
    private static IEnumerable<string> Strings(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => Strings(p.Value)),
        JsonArray a => a.SelectMany(Strings),
        JsonValue v when v.TryGetValue<string>(out var text) => [text],
        _ => [],
    };

    /// <summary>The path or URL of a section's page: "Day night" with start "settings" becomes "settings-day-night".</summary>
    private static string PagePath(SettingSection section, string start) => $"{start}-{Setting.Slugify(section.Title).Replace('_', '-')}";

    /// <summary>card-mod style for the card title: smaller than the default, bold, with the header toggle inline.</summary>
    public const string TitleStyle =
        ".card-header { font-size: 20px; font-weight: bold; line-height: 28px; padding-top: 16px; padding-bottom: 16px; }";

    /// <summary>The name on the dashboard. A number setting shows its range, for example "Night lux (0–200)"; the unit is in the input box.</summary>
    public static string RowName(Setting setting) => WithRange(setting, setting.DashboardName ?? setting.Name);

    /// <summary>The name on the page of its section, without the section: "Holiday start time" is "Start time" on the page Holiday.</summary>
    public static string ShortRowName(SettingSection section, Setting setting)
    {
        var name = setting.DashboardName ?? setting.Name;
        if (name.StartsWith(section.Title + " ", StringComparison.OrdinalIgnoreCase))
        {
            name = name[(section.Title.Length + 1)..];
            name = char.ToUpperInvariant(name[0]) + name[1..];
        }
        return WithRange(setting, name);
    }

    private static string WithRange(Setting setting, string name) =>
        setting is NumberSetting n ? $"{name} ({Number(n.Min)}–{Number(n.Max)})" : name;

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The buttons of the start page, in the style of the view Navigate of HomeControl.</summary>
    private static JsonObject ButtonGrid(IEnumerable<SettingSection> sections, string startUrl) => new()
    {
        ["type"] = "custom:stack-in-card",
        ["mode"] = "vertical",
        ["cards"] = new JsonArray(new JsonObject
        {
            ["type"] = "grid",
            ["square"] = false,
            ["columns"] = 3,
            ["cards"] = new JsonArray(sections.Select(s => (JsonNode)new JsonObject
            {
                ["type"] = "button",
                ["name"] = s.Title,
                ["icon"] = s.Icon,
                ["icon_height"] = "32px",
                ["show_state"] = false,
                ["tap_action"] = Navigate(PagePath(s, startUrl)),
            }).ToArray()),
        }),
    };

    private static JsonObject Page(SettingSection section, string viewPath, string startUrl) => new()
    {
        ["title"] = section.Title,
        ["path"] = PagePath(section, viewPath),
        ["icon"] = section.Icon,
        ["type"] = "masonry",
        ["cards"] = new JsonArray(
            new JsonObject
            {
                ["type"] = "heading",
                ["heading"] = "Back",
                ["heading_style"] = "title",
                ["icon"] = "mdi:arrow-left",
                ["tap_action"] = Navigate(startUrl),
                ["card_mod"] = new JsonObject { ["style"] = "ha-card { padding: 12px 8px !important; }" },
            },
            Card(section.Title, section.Settings.Select(s => (s, ShortRowName(section, s))))),
    };

    private static JsonObject Navigate(string path) => new() { ["action"] = "navigate", ["navigation_path"] = path };

    private static JsonObject Card(string title, IEnumerable<(Setting Setting, string Name)> rows) => new()
    {
        ["type"] = "entities",
        ["title"] = title,
        ["card_mod"] = new JsonObject { ["style"] = TitleStyle },
        ["show_header_toggle"] = false,
        ["entities"] = new JsonArray(rows
            .Select(r => (JsonNode)new JsonObject { ["entity"] = r.Setting.EntityId, ["name"] = r.Name })
            .ToArray()),
    };
}
