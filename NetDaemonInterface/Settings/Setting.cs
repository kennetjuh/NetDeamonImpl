using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace NetDaemonInterface;

/// <summary>
/// A setting that lives in Home Assistant as a helper. Define settings in Settings.cs;
/// `dotnet run --project Generate` creates and updates the helpers and the settings dashboard.
/// </summary>
public abstract record Setting(string Name, string? EntityIdOverride)
{
    public abstract string Domain { get; }

    /// <summary>A shorter name for the settings dashboard, for when the full name does not fit on a phone.</summary>
    public string? DashboardName { get; init; }

    /// <summary>The helper's entity id: the domain plus the name as Home Assistant makes it, unless overridden.</summary>
    public string EntityId => EntityIdOverride ?? $"{Domain}.{Slugify(Name)}";

    /// <summary>"Night brightness Hal" becomes night_brightness_hal, like Home Assistant does for a new helper.</summary>
    public static string Slugify(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                sb.Append(c);
            }
            else if (sb.Length > 0 && sb[^1] != '_')
            {
                sb.Append('_');
            }
        }
        return sb.ToString().TrimEnd('_');
    }
}

/// <summary>A number with a slider (input_number).</summary>
public sealed record NumberSetting(string Name, double Min, double Max, double Default, double Step = 1, string? Unit = null, string? EntityIdOverride = null)
    : Setting(Name, EntityIdOverride)
{
    public override string Domain => "input_number";
}

/// <summary>An on/off toggle (input_boolean).</summary>
public sealed record ToggleSetting(string Name, bool Default = false, string? EntityIdOverride = null)
    : Setting(Name, EntityIdOverride)
{
    public override string Domain => "input_boolean";
}

/// <summary>A time of day (input_datetime without a date).</summary>
public sealed record TimeSetting(string Name, TimeOnly Default, string? EntityIdOverride = null)
    : Setting(Name, EntityIdOverride)
{
    public override string Domain => "input_datetime";
}

/// <summary>A choice from a fixed list, shown as a dropdown (input_select).</summary>
public sealed record SelectSetting(string Name, IReadOnlyList<string> Options, string Default, string? EntityIdOverride = null)
    : Setting(Name, EntityIdOverride)
{
    public override string Domain => "input_select";
}

/// <summary>The icon of a section on the settings dashboard, for example "mdi:bell".</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SettingsIconAttribute(string icon) : Attribute
{
    public string Icon { get; } = icon;
}

/// <summary>A group of settings: one nested class in Settings, one section on the settings dashboard.</summary>
public sealed record SettingSection(string Title, IReadOnlyList<Setting> Settings, string Icon = SettingSection.DefaultIcon)
{
    public const string DefaultIcon = "mdi:cog";
}

public static class SettingCatalog
{
    /// <summary>All sections of <see cref="Settings"/>, in the order of the code.</summary>
    public static IReadOnlyList<SettingSection> Sections { get; } = Read(typeof(Settings));

    public static IReadOnlyList<SettingSection> Read(Type root) =>
        root.GetNestedTypes(BindingFlags.Public)
            .Select(type => new SettingSection(
                Title(type.Name),
                type.GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Where(f => typeof(Setting).IsAssignableFrom(f.FieldType))
                    .Select(f => (Setting)f.GetValue(null)!)
                    .ToList(),
                type.GetCustomAttribute<SettingsIconAttribute>()?.Icon ?? SettingSection.DefaultIcon))
            .Where(section => section.Settings.Count > 0)
            .ToList();

    /// <summary>"NightBrightness" becomes "Night brightness".</summary>
    public static string Title(string typeName)
    {
        var sb = new StringBuilder();
        foreach (var c in typeName)
        {
            if (char.IsUpper(c) && sb.Length > 0)
            {
                sb.Append(' ').Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
