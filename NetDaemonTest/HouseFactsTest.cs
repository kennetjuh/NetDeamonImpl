using NetDaemon.HassModel.Entities;
using NetDaemonImpl;
using NetDaemonTest.Apps.Helpers;
using System;
using Xunit;

namespace NetDaemonTest;

public class HouseFactsTest
{
    private readonly HaContextMock ha = new(Moq.MockBehavior.Loose);

    private void Set(string entityId, string state, string? platform = null, string? deviceId = null)
    {
        if (platform is not null)
        {
            ha.Object.Registrations[entityId] = new EntityRegistration { Id = entityId, Platform = platform, Device = deviceId is null ? null : TestDevices.Create(deviceId) };
        }
        ha.Object.TriggerStateChange(entityId, new EntityState { State = state });
    }

    [Fact]
    public void HomelabUpdates_CountsOnAndUnavailable_OnlyHomelabEntities()
    {
        Set("update.homelab_updates_frigate", "on");
        Set("update.homelab_updates_crafty", "off");
        Set("binary_sensor.homelab_updates_update_check", "unavailable");
        Set("update.other_update", "on");
        Set("binary_sensor.homelab_updates_omada_backup", "off");

        Assert.Equal(2, HouseFacts.HomelabUpdates(ha.Object));
    }

    [Fact]
    public void OfflineZhaDevices_OnlyDevicesWithAllEntitiesUnavailable()
    {
        Set("sensor.a_battery", "unavailable", "zha", "a");
        Set("binary_sensor.a", "unavailable", "zha", "a");
        Set("sensor.b_battery", "unavailable", "zha", "b");
        Set("binary_sensor.b", "on", "zha", "b");
        Set("light.hue", "unavailable", "hue", "c");
        Set("sensor.zha_without_device", "unavailable", "zha");
        Set("sensor.no_registration", "unavailable");

        Assert.Equal(1, HouseFacts.OfflineZhaDevices(ha.Object));
    }

    [Fact]
    public void Counts_ZeroWhenNothing()
    {
        Assert.Equal(0, HouseFacts.HomelabUpdates(ha.Object));
        Assert.Equal(0, HouseFacts.OfflineZhaDevices(ha.Object));
    }

    [Theory]
    [InlineData(2, "14:00")]
    [InlineData(24, "Tue 12:00")]
    [InlineData(-13, "Sun 23:00")]
    public void ScheduleTime_LocalTime_WeekdayOnlyOnAnotherDay(double hours, string expected)
    {
        var now = new DateTimeOffset(new DateTime(2026, 1, 5, 12, 0, 0, DateTimeKind.Local));
        var state = now.AddHours(hours).ToUniversalTime().ToString("O");

        Assert.Equal(expected, HouseFacts.ScheduleTime(state, now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown")]
    [InlineData("unavailable")]
    public void ScheduleTime_Unknown_Null(string? state) =>
        Assert.Null(HouseFacts.ScheduleTime(state, DateTimeOffset.Now));

    [Fact]
    public void HomelabUpdates_OffIsNotCounted()
    {
        Set("update.homelab_updates_crafty", "off");
        Set("update.homelab_updates_frigate", "off");

        Assert.Equal(0, HouseFacts.HomelabUpdates(ha.Object));
    }
}
