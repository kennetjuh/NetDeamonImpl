using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Generate;

[ExcludeFromCodeCoverage]
public sealed record HaSettings(string Host, int Port, bool Ssl, string Token)
{
    /// <summary>Reads the HomeAssistant section of appsettings.json, the same settings nd-codegen uses.</summary>
    public static HaSettings Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var ha = doc.RootElement.GetProperty("HomeAssistant");
        var port = ha.GetProperty("Port");
        return new HaSettings(
            ha.GetProperty("Host").GetString()!,
            port.ValueKind == JsonValueKind.Number ? port.GetInt32() : int.Parse(port.GetString()!),
            ha.TryGetProperty("Ssl", out var ssl) && ssl.GetBoolean(),
            ha.GetProperty("Token").GetString()!);
    }
}

/// <summary>Reads the Home Assistant registries.</summary>
[ExcludeFromCodeCoverage]
public static class HaRegistryClient
{
    public static async Task<HaRegistrySnapshot> ReadButtonsAsync(HaConnection ha)
    {
        var areas = await ha.CommandAsync("config/area_registry/list");
        var devices = await ha.CommandAsync("config/device_registry/list");
        var entities = await ReadEntitiesAsync(ha);

        // A button is a device with a ZHA event entity (since 2026.12 ZHA remotes and wall switches have one).
        var buttonDeviceIds = entities
            .Where(e => e.EntityId.StartsWith("event.", StringComparison.Ordinal) && e.Platform == "zha" && e.DeviceId is not null)
            .Select(e => e.DeviceId!)
            .ToHashSet();

        var areaList = areas.EnumerateArray()
            .Select(a => new HaArea(a.GetProperty("area_id").GetString()!, a.GetProperty("name").GetString()!))
            .ToList();

        var buttonDevices = devices.EnumerateArray()
            .Where(d => buttonDeviceIds.Contains(d.GetProperty("id").GetString()!)
                        && d.GetProperty("disabled_by").ValueKind == JsonValueKind.Null)
            .Select(d => new HaDevice(
                d.GetProperty("id").GetString()!,
                StringOrNull(d, "name_by_user") ?? StringOrNull(d, "name") ?? d.GetProperty("id").GetString()!,
                StringOrNull(d, "area_id")))
            .ToList();

        return new HaRegistrySnapshot(areaList, buttonDevices);
    }

    public static async Task<IReadOnlyList<RegistryEntity>> ReadEntitiesAsync(HaConnection ha)
    {
        var entities = await ha.CommandAsync("config/entity_registry/list");
        return entities.EnumerateArray()
            .Select(e => new RegistryEntity(
                e.GetProperty("entity_id").GetString()!,
                e.GetProperty("platform").GetString()!,
                StringOrNull(e, "unique_id"),
                StringOrNull(e, "device_id"),
                e.TryGetProperty("labels", out var labels) ? labels.EnumerateArray().Select(l => l.GetString()!).ToList() : []))
            .ToList();
    }

    public static async Task<IReadOnlyDictionary<string, string>> ReadStatesAsync(HaConnection ha)
    {
        var states = await ha.CommandAsync("get_states");
        return states.EnumerateArray().ToDictionary(s => s.GetProperty("entity_id").GetString()!, s => s.GetProperty("state").GetString()!);
    }

    private static string? StringOrNull(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
