using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace NetDaemonInterface;

/// <summary>
/// A setting that lives in Home Assistant as a helper. Define settings in Settings.cs;
/// `dotnet run --project Generate` creates and updates the helpers.
/// </summary>
public abstract record Setting(string Name, string? EntityIdOverride)
{
    public abstract string Domain { get; }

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

/// <summary>A button that starts something in NetDaemon (input_button). It has no value; react to it with ISettingsProvider.Presses.</summary>
public sealed record ButtonSetting(string Name, string? EntityIdOverride = null)
    : Setting(Name, EntityIdOverride)
{
    public override string Domain => "input_button";
}

public static class SettingCatalog
{
    /// <summary>All settings in <see cref="Settings"/>.</summary>
    public static IReadOnlyList<Setting> All { get; } = typeof(Settings).GetNestedTypes(BindingFlags.Public).SelectMany(Of).ToList();

    /// <summary>The settings of one group, in the order of the code.</summary>
    public static IReadOnlyList<Setting> Of(Type group) =>
        group.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => typeof(Setting).IsAssignableFrom(f.FieldType))
            .Select(f => (Setting)f.GetValue(null)!)
            .ToList();
}
