using NetDaemonInterface;
using System.Linq;
using Xunit;

namespace NetDaemonTest;

public class SettingCatalogTest
{
    public static class TestSettings
    {
        [SettingsIcon("mdi:lamp")]
        public static class NightBrightness
        {
            public static readonly NumberSetting Hal = new("Night brightness Hal", 1, 255, Default: 1);
            public static readonly NumberSetting Keuken = new("Night brightness Keuken", 1, 255, Default: 1);
            public static readonly string NotASetting = "ignored";
        }

        public static class Kids
        {
            public static readonly ToggleSetting Alarm = new("Kids alarm");
        }

        public static class Empty
        {
        }
    }

    [Fact]
    public void Read_SectionPerNestedClass_InCodeOrder()
    {
        var sections = SettingCatalog.Read(typeof(TestSettings));

        Assert.Equal(["Night brightness", "Kids"], sections.Select(s => s.Title));
        Assert.Equal([TestSettings.NightBrightness.Hal, TestSettings.NightBrightness.Keuken], sections[0].Settings);
        Assert.Equal(["mdi:lamp", SettingSection.DefaultIcon], sections.Select(s => s.Icon));
    }

    [Fact]
    public void Sections_EachButtonHasItsOwnIcon()
    {
        var icons = SettingCatalog.Sections.Where(s => s.Settings.Count > Generate.SettingsSync.MaxSettingsOnStartPage).Select(s => s.Icon).ToList();

        Assert.DoesNotContain(SettingSection.DefaultIcon, icons);
        Assert.Equal(icons.Distinct(), icons);
    }

    [Fact]
    public void Sections_ContainsTheRealSettings()
    {
        var kids = Assert.Single(SettingCatalog.Sections, s => s.Title == "Kids");
        Assert.Contains(Settings.Kids.BeddenAlarm, kids.Settings);
        Assert.Contains(Settings.Kids.BeddenAlarmTime, kids.Settings);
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
        Assert.Equal("input_number.night_brightness_hal", TestSettings.NightBrightness.Hal.EntityId);
        Assert.Equal("input_boolean.kids_alarm", TestSettings.Kids.Alarm.EntityId);
        Assert.Equal("input_datetime.beddenalarmkids", Settings.Kids.BeddenAlarmTime.EntityId);
    }
}
