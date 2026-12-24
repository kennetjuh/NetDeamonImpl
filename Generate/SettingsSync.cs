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

    /// <summary>
    /// Writes the settings view of a dashboard as a masonry view: one entities card per settings group,
    /// with the group as its title. Cards are recognised by that title (or, in the older sections layout,
    /// by a section's heading or card title), so the order the owner chose in Home Assistant stays.
    /// New groups are added at the end, groups that are no longer in the code are removed.
    /// </summary>
    public static JsonObject MergeSettingsView(JsonObject config, string viewPath, string viewTitle, IReadOnlyList<SettingSection> sections)
    {
        var views = config["views"] as JsonArray ?? [];
        config["views"] = views;
        var view = views.OfType<JsonObject>().FirstOrDefault(v => (string?)v["path"] == viewPath);
        if (view is null)
        {
            view = new JsonObject { ["title"] = viewTitle, ["path"] = viewPath };
            views.Add(view);
        }

        var order = ExistingTitles(view).ToList();
        view["type"] = "masonry";
        view.Remove("sections");
        view.Remove("badges");

        var byTitle = sections.ToDictionary(s => s.Title);
        var result = new JsonArray();
        foreach (var title in order)
        {
            if (byTitle.Remove(title, out var settings))
            {
                result.Add(Card(settings));
            }
        }
        foreach (var settings in sections)
        {
            if (byTitle.ContainsKey(settings.Title))
            {
                result.Add(Card(settings));
            }
        }
        view["cards"] = result;
        return config;
    }

    private static IEnumerable<string> ExistingTitles(JsonObject view) =>
        (view["cards"] as JsonArray ?? []).OfType<JsonObject>().Select(c => (string?)c["title"])
            .Concat((view["sections"] as JsonArray ?? []).OfType<JsonObject>().Select(Heading))
            .OfType<string>();

    private static string? Heading(JsonObject section) =>
        (section["cards"] as JsonArray)?.OfType<JsonObject>()
            .Select(c => (string?)c["type"] == "heading" ? (string?)c["heading"] : (string?)c["title"])
            .FirstOrDefault(h => h is not null);

    /// <summary>card-mod style for the card title: smaller than the default, bold, with the header toggle inline.</summary>
    public const string TitleStyle =
        ".card-header { font-size: 20px; font-weight: bold; line-height: 28px; padding-top: 16px; padding-bottom: 16px; }";

    /// <summary>The name on the dashboard. A number setting shows its range, for example "Night lux (0–200 lx)".</summary>
    public static string RowName(Setting setting) => setting switch
    {
        NumberSetting n => $"{n.Name} ({Number(n.Min)}–{Number(n.Max)}{(n.Unit is null ? "" : " " + n.Unit)})",
        _ => setting.Name,
    };

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static JsonObject Card(SettingSection section) => new()
    {
        ["type"] = "entities",
        ["title"] = section.Title,
        ["card_mod"] = new JsonObject { ["style"] = TitleStyle },
        ["show_header_toggle"] = false,
        ["entities"] = new JsonArray(section.Settings
            .Select(s => (JsonNode)new JsonObject { ["entity"] = s.EntityId, ["name"] = RowName(s) })
            .ToArray()),
    };
}
