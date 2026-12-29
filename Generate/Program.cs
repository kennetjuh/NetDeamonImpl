using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using NetDaemonInterface;

namespace Generate;

/// <summary>
/// Generates everything that links the code to Home Assistant, in one go:
/// 1. HomeAssistantGenerated.cs (entities and services) with nd-codegen.
/// 2. ButtonsGenerated.cs (areas with buttons) from the area and device registries.
/// 3. The helpers for the settings in Settings.cs (this step changes Home Assistant).
/// Run in the repository root: dotnet run --project Generate
/// </summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    private static async Task<int> Main()
    {
        try
        {
            var root = FindRepositoryRoot();

            Console.WriteLine("1/3 Entities and services (nd-codegen)");
            Run(root, "dotnet", "tool restore");
            Run(root, "dotnet", "nd-codegen");
            var entitiesFile = Path.Combine(root, "HomeAssistantGenerated.cs");
            File.WriteAllText(entitiesFile, File.ReadAllText(entitiesFile).Replace("\r\n", "\n"));

            await using var ha = await HaConnection.ConnectAsync(HaSettings.Load(Path.Combine(root, "appsettings.json")));

            Console.WriteLine("2/3 Buttons");
            var result = ButtonCodeWriter.Build(await HaRegistryClient.ReadButtonsAsync(ha));
            foreach (var warning in result.Warnings)
            {
                Console.WriteLine($"WARNING: {warning}");
            }
            File.WriteAllText(Path.Combine(root, "ButtonsGenerated.cs"), ButtonCodeWriter.WriteCode(result));
            File.WriteAllText(
                Path.Combine(root, "NetDaemonCodegen", "ButtonMetaData.json"),
                JsonSerializer.Serialize(result.Areas, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Console.WriteLine($"   {result.Areas.Count} areas, {result.Areas.Sum(a => a.Buttons.Count)} buttons");

            Console.WriteLine("3/3 Settings");
            await SyncSettingsAsync(ha);

            Console.WriteLine("Done. Build to see code that needs a change.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: {ex.Message}");
            return 1;
        }
    }

    private static async Task SyncSettingsAsync(HaConnection ha)
    {
        var settings = SettingCatalog.All;
        var registry = await HaRegistryClient.ReadEntitiesAsync(ha);
        var states = await HaRegistryClient.ReadStatesAsync(ha);
        var (commands, problems) = SettingsSync.HelperCommands(settings, registry, states.Keys.ToHashSet());
        foreach (var problem in problems)
        {
            Console.WriteLine($"WARNING: {problem}");
        }
        foreach (var command in commands)
        {
            Console.WriteLine($"   {command.Description}");
            await ha.CommandAsync(command.Type, command.Data);
        }

        var labelId = await EnsureLabelAsync(ha);
        registry = await HaRegistryClient.ReadEntitiesAsync(ha);
        var created = commands.Where(c => c.Type.EndsWith("/create", StringComparison.Ordinal)).Select(c => (string)c.Data["name"]!).ToHashSet();
        foreach (var setting in settings.Where(s => created.Contains(s.Name) && registry.Any(e => e.EntityId == s.EntityId)))
        {
            if (SettingsSync.SetDefaultServiceCall(setting) is { } serviceCall)
            {
                Console.WriteLine($"   Default value for {setting.EntityId}");
                await ha.CommandAsync("call_service", serviceCall);
            }
        }
        foreach (var update in SettingsSync.LabelUpdates(settings, registry, labelId))
        {
            Console.WriteLine($"   Label {update.EntityId}");
            await ha.CommandAsync("config/entity_registry/update", new Dictionary<string, object?> { ["entity_id"] = update.EntityId, ["labels"] = update.Labels });
        }
        foreach (var missing in SettingsSync.Missing(settings, registry))
        {
            Console.WriteLine($"WARNING: {missing} still does not exist. Check the name of the helper in Home Assistant.");
        }
        foreach (var orphan in SettingsSync.Orphans(settings, registry, labelId))
        {
            Console.WriteLine($"WARNING: {orphan} has label {SettingsSync.LabelName} but is not in Settings.cs. Remove the helper in Home Assistant if it is no longer needed.");
        }
        Console.WriteLine($"   {settings.Count} settings");
    }

    private static async Task<string> EnsureLabelAsync(HaConnection ha)
    {
        var labels = await ha.CommandAsync("config/label_registry/list");
        var label = labels.EnumerateArray().FirstOrDefault(l => l.GetProperty("name").GetString() == SettingsSync.LabelName);
        if (label.ValueKind == JsonValueKind.Object)
        {
            return label.GetProperty("label_id").GetString()!;
        }
        var created = await ha.CommandAsync("config/label_registry/create", new Dictionary<string, object?> { ["name"] = SettingsSync.LabelName });
        return created.GetProperty("label_id").GetString()!;
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NetDaemon.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Run this inside the NetDaemon repository.");
    }

    private static void Run(string workingDirectory, string fileName, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(fileName, arguments) { WorkingDirectory = workingDirectory })
            ?? throw new InvalidOperationException($"Could not start {fileName} {arguments}.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{fileName} {arguments} failed with exit code {process.ExitCode}.");
        }
    }
}
