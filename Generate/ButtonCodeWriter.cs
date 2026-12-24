using System.Text;

namespace Generate;

public sealed record HaArea(string Id, string Name);

public sealed record HaDevice(string Id, string Name, string? AreaId);

/// <summary>What the generator needs from the Home Assistant registries.</summary>
public sealed record HaRegistrySnapshot(IReadOnlyList<HaArea> Areas, IReadOnlyList<HaDevice> ButtonDevices);

public sealed record GeneratedButton(string Property, string DeviceId, string Name);

public sealed record GeneratedArea(string Property, string Id, string Name, IReadOnlyList<GeneratedButton> Buttons);

public sealed record ButtonGenerationResult(IReadOnlyList<GeneratedArea> Areas, IReadOnlyList<string> Warnings);

/// <summary>
/// Turns the button devices of Home Assistant into C# code: one class per area that has buttons,
/// with one property per button. Code that uses an area or button that is gone no longer compiles.
/// </summary>
public static class ButtonCodeWriter
{
    private const string ButtonPrefix = "Button ";

    public static ButtonGenerationResult Build(HaRegistrySnapshot registry)
    {
        var warnings = new List<string>();
        var areasById = registry.Areas.ToDictionary(a => a.Id);
        var result = new List<GeneratedArea>();

        foreach (var device in registry.ButtonDevices.Where(d => d.AreaId is null || !areasById.ContainsKey(d.AreaId)).OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            warnings.Add($"Button '{device.Name}' ({device.Id}) has no area and is skipped. Give it an area in Home Assistant.");
        }

        var groups = registry.ButtonDevices
            .Where(d => d.AreaId is not null && areasById.ContainsKey(d.AreaId))
            .GroupBy(d => d.AreaId!)
            .Select(g => areasById[g.Key])
            .OrderBy(a => a.Name, StringComparer.Ordinal);

        foreach (var area in groups)
        {
            var areaProperty = ToIdentifier(area.Name);
            var buttons = registry.ButtonDevices
                .Where(d => d.AreaId == area.Id)
                .OrderBy(d => d.Name, StringComparer.Ordinal)
                .Select(d => new GeneratedButton(ButtonProperty(d.Name, areaProperty), d.Id, d.Name))
                .ToList();

            var duplicate = buttons.GroupBy(b => b.Property).FirstOrDefault(g => g.Count() > 1);
            if (duplicate is not null)
            {
                throw new InvalidOperationException(
                    $"Area '{area.Name}' has more than one button named '{duplicate.Key}': " +
                    string.Join(", ", duplicate.Select(b => $"'{b.Name}'")) + ". Rename one of them in Home Assistant.");
            }

            result.Add(new GeneratedArea(areaProperty, area.Id, area.Name, buttons));
        }

        var duplicateArea = result.GroupBy(a => a.Property).FirstOrDefault(g => g.Count() > 1);
        if (duplicateArea is not null)
        {
            throw new InvalidOperationException(
                $"More than one area is named '{duplicateArea.Key}' in code: " +
                string.Join(", ", duplicateArea.Select(a => $"'{a.Name}'")) + ". Rename one of them in Home Assistant.");
        }

        return new ButtonGenerationResult(result, warnings);
    }

    /// <summary>
    /// "Button Keuken 1" in area Keuken becomes Keuken1, "Button House Inkom" in area House becomes Inkom.
    /// The area name is only left out when the rest starts with a letter.
    /// </summary>
    public static string ButtonProperty(string deviceName, string areaProperty)
    {
        var name = deviceName.StartsWith(ButtonPrefix, StringComparison.OrdinalIgnoreCase)
            ? deviceName[ButtonPrefix.Length..]
            : deviceName;
        var property = ToIdentifier(name);

        if (property.StartsWith(areaProperty, StringComparison.OrdinalIgnoreCase)
            && property.Length > areaProperty.Length
            && char.IsLetter(property[areaProperty.Length]))
        {
            property = property[areaProperty.Length..];
        }
        return property;
    }

    /// <summary>"Hal boven" becomes HalBoven, "3dPrinter" becomes _3dPrinter.</summary>
    public static string ToIdentifier(string name)
    {
        var sb = new StringBuilder();
        var startOfWord = true;
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c) && c < 128)
            {
                sb.Append(startOfWord ? char.ToUpperInvariant(c) : c);
                startOfWord = false;
            }
            else
            {
                startOfWord = true;
            }
        }
        if (sb.Length == 0)
        {
            throw new InvalidOperationException($"'{name}' does not give a valid C# name. Rename it in Home Assistant.");
        }
        if (char.IsDigit(sb[0]))
        {
            sb.Insert(0, '_');
        }
        return sb.ToString();
    }

    public static string WriteCode(ButtonGenerationResult result)
    {
        var sb = new StringBuilder();
        sb.Append("""
            //------------------------------------------------------------------------------
            // <auto-generated>
            //     Generated from the Home Assistant area and device registries.
            //     Do not edit: run `dotnet run --project Generate` in the repository root.
            // </auto-generated>
            //------------------------------------------------------------------------------
            #nullable enable
            using System.Collections.Generic;

            namespace NetDaemonInterface.Buttons;

            /// <summary>All Home Assistant areas that have buttons.</summary>
            public static class ButtonAreas
            {

            """);

        foreach (var area in result.Areas)
        {
            sb.Append($"    public static {area.Property}Buttons {area.Property} {{ get; }} = new();\n");
        }
        sb.Append('\n');
        sb.Append($"    public static IReadOnlyList<ButtonArea> All {{ get; }} = [{string.Join(", ", result.Areas.Select(a => a.Property))}];\n");
        sb.Append("}\n");

        foreach (var area in result.Areas)
        {
            sb.Append('\n');
            sb.Append($"/// <summary>Buttons in area {Escape(area.Name)}.</summary>\n");
            sb.Append($"public sealed class {area.Property}Buttons : ButtonArea\n");
            sb.Append("{\n");
            sb.Append($"    public {area.Property}Buttons() : base(\"{Escape(area.Id)}\", \"{Escape(area.Name)}\")\n");
            sb.Append("    {\n");
            sb.Append($"        Buttons = [{string.Join(", ", area.Buttons.Select(b => b.Property))}];\n");
            sb.Append("    }\n");
            foreach (var button in area.Buttons)
            {
                sb.Append('\n');
                sb.Append($"    public ButtonDevice {button.Property} {{ get; }} = new(\"{Escape(button.DeviceId)}\", \"{Escape(button.Name)}\");\n");
            }
            sb.Append("}\n");
        }
        return sb.ToString();
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
