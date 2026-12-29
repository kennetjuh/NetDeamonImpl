using System.Globalization;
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

    /// <summary>Create helpers that are missing, update the others (name, range). Problems are helpers Generate cannot manage.</summary>
    public static (IReadOnlyList<HelperCommand> Commands, IReadOnlyList<string> Problems) HelperCommands(
        IReadOnlyList<Setting> settings, IReadOnlyList<RegistryEntity> registry, IReadOnlySet<string> stateEntityIds)
    {
        var commands = new List<HelperCommand>();
        var problems = new List<string>();
        var byEntityId = registry.ToDictionary(e => e.EntityId);

        var duplicate = settings.GroupBy(s => s.EntityId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"More than one setting uses {duplicate.Key}. Give them different names.");
        }

        foreach (var setting in settings)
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
        ToggleSetting or ButtonSetting => new Dictionary<string, object?>
        {
            ["name"] = setting.Name,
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

    /// <summary>The service call that gives a newly created helper the default value of the setting. Null for a button: it has no value.</summary>
    public static IReadOnlyDictionary<string, object?>? SetDefaultServiceCall(Setting setting)
    {
        if (setting is ButtonSetting)
        {
            return null;
        }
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
    public static IReadOnlyList<LabelUpdate> LabelUpdates(IReadOnlyList<Setting> settings, IReadOnlyList<RegistryEntity> registry, string labelId)
    {
        var byEntityId = registry.ToDictionary(e => e.EntityId);
        return settings
            .Where(s => byEntityId.TryGetValue(s.EntityId, out var e) && !e.Labels.Contains(labelId))
            .Select(s => new LabelUpdate(s.EntityId, [.. byEntityId[s.EntityId].Labels, labelId]))
            .ToList();
    }

    /// <summary>Helpers with the label that are no longer in Settings.cs. Generate only reports them.</summary>
    public static IReadOnlyList<string> Orphans(IReadOnlyList<Setting> settings, IReadOnlyList<RegistryEntity> registry, string labelId)
    {
        var inCode = settings.Select(s => s.EntityId).ToHashSet();
        return registry.Where(e => e.Labels.Contains(labelId) && !inCode.Contains(e.EntityId)).Select(e => e.EntityId).OrderBy(e => e, StringComparer.Ordinal).ToList();
    }

    /// <summary>Settings that still have no helper after the sync.</summary>
    public static IReadOnlyList<string> Missing(IReadOnlyList<Setting> settings, IReadOnlyList<RegistryEntity> registry)
    {
        var known = registry.Select(e => e.EntityId).ToHashSet();
        return settings.Where(s => !known.Contains(s.EntityId)).Select(s => s.EntityId).ToList();
    }
}
