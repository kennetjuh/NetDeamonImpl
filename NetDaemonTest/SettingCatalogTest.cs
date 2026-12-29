using NetDaemonInterface;
using System.Linq;
using Xunit;

namespace NetDaemonTest;

public class SettingCatalogTest
{
    public static class Group
    {
        public static readonly NumberSetting Hal = new("Night brightness Hal", 1, 255, Default: 1);
        public static readonly ToggleSetting Alarm = new("Kids alarm");
        public static readonly string NotASetting = "ignored";
    }

    [Fact]
    public void Of_OnlyTheSettings_InCodeOrder()
    {
        Assert.Equal([Group.Hal, Group.Alarm], SettingCatalog.Of(typeof(Group)));
    }

    [Fact]
    public void All_HasTheSettingsOfEveryGroup()
    {
        Assert.Contains(Settings.KidsBedReminder.Time, SettingCatalog.All);
        Assert.Contains(Settings.BrightnessDaylightSteps.Step1, SettingCatalog.All);
        Assert.Equal(SettingCatalog.All.Count, SettingCatalog.All.Select(s => s.EntityId).Distinct().Count());
    }

    [Fact]
    public void All_DefaultIsInTheRange()
    {
        Assert.All(SettingCatalog.All.OfType<NumberSetting>(), n => Assert.InRange(n.Default, n.Min, n.Max));
    }

    [Theory]
    [InlineData("Night brightness Hal", "night_brightness_hal")]
    [InlineData("  Kids: alarm (bed)  ", "kids_alarm_bed")]
    public void Slugify_LikeHomeAssistant(string name, string expected)
    {
        Assert.Equal(expected, Setting.Slugify(name));
    }

    [Fact]
    public void EntityId_FromDomainAndName_OrOverride()
    {
        Assert.Equal("input_number.night_brightness_hal", Group.Hal.EntityId);
        Assert.Equal("input_boolean.kids_alarm", Group.Alarm.EntityId);
        Assert.Equal("input_datetime.kids_bed_reminder_time", Settings.KidsBedReminder.Time.EntityId);
    }
}
