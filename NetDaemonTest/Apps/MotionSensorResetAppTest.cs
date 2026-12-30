using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest.Apps;

public class MotionSensorResetAppTest : TestBase
{
    private void SetDevice(string sensor, params (string, string)[] identifiers) =>
        HaMock.Object.Registrations[sensor] = new EntityRegistration { Id = sensor, Device = TestDevices.Create(sensor, identifiers) };

    private void VerifyZhaCalls(Times times) =>
        HaMock.Verify(x => x.CallService("zha", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), times);

    [Theory]
    [InlineData("binary_sensor.motion_inkom")]
    [InlineData("binary_sensor.motion_keuken")]
    [InlineData("binary_sensor.motion_eetkamer")]
    [InlineData("binary_sensor.motion_veranda")]
    public void MotionSensorResetApp_MotionOn2Seconds_ResetsTheOccupancyAtTheAddressOfTheDevice(string sensor)
    {
        // Arrange - a device can also have an identifier of another integration, in any order
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("zha", "set_zigbee_cluster_attribute", null, It.IsAny<object>()));
        SetDevice(sensor, ("deconz", "other"), ("zha", "00:11"));
        var sut = Context.GetApp<MotionSensorResetApp>();

        // Act
        HaMock.Object.TriggerStateChange(sensor, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks - 1);
        VerifyZhaCalls(Times.Never());
        Scheduler.AdvanceBy(1);

        // Assert
        VerifyZhaCalls(Times.Once());
        HaMock.Verify(x => x.CallService("zha", "set_zigbee_cluster_attribute", null,
            It.Is<ZhaSetZigbeeClusterAttributeParameters>(p => p.Ieee == "00:11" && p.EndpointId == 1 && p.ClusterId == 1280
                && (string?)p.ClusterType == "in" && p.Attribute == 2 && (string?)p.Value == "0")), Times.Once);
    }

    [Fact]
    public void MotionSensorResetApp_SensorReplacedWhileRunning_UsesTheNewAddress()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("zha", "set_zigbee_cluster_attribute", null, It.IsAny<object>()));
        var sensor = Entities.BinarySensor.MotionKeuken.EntityId;
        SetDevice(sensor, ("zha", "00:11"));
        var sut = Context.GetApp<MotionSensorResetApp>();

        // Act
        SetDevice(sensor, ("zha", "00:22"));
        HaMock.Object.TriggerStateChange(sensor, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);

        // Assert
        VerifyZhaCalls(Times.Once());
        HaMock.Verify(x => x.CallService("zha", "set_zigbee_cluster_attribute", null,
            It.Is<ZhaSetZigbeeClusterAttributeParameters>(p => p.Ieee == "00:22")), Times.Once);
    }

    [Theory]
    [InlineData(false)] // no device at all
    [InlineData(true)] // a device of another integration
    public void MotionSensorResetApp_SensorWithoutZhaDevice_NothingSent(bool otherDevice)
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var sensor = Entities.BinarySensor.MotionKeuken.EntityId;
        if (otherDevice)
        {
            SetDevice(sensor, ("deconz", "other"));
        }
        var sut = Context.GetApp<MotionSensorResetApp>();

        // Act
        HaMock.Object.TriggerStateChange(sensor, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

        // Assert
        VerifyZhaCalls(Times.Never());
    }
}
