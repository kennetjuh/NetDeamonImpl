using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

public class TimerAppTest : TestBase
{
    private const string sleeptimerbeddenFinishedEvent = @"
{
    ""event_type"": ""timer.finished"",
    ""data"": {
        ""entity_id"": ""timer.sleeptimerbedden""      
    } 
}";
    private const string sleeptimerbeddenkidsFinishedEvent = @"
{
    ""event_type"": ""timer.finished"",
    ""data"": {
        ""entity_id"": ""timer.sleeptimerbeddenkids""      
    } 
}";

    [Fact]
    public void TimerApp_VacuumNoHoliday_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Home" });
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(20).AddMinutes(59).ToUniversalTime().Ticks);

        // Act
        var app = Context.GetApp<TimerApp>();
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        VerifyAllMocks();
    }


    [Fact]
    public void TimerApp_SleeptimerbeddenFinishedEvent_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(sleeptimerbeddenFinishedEvent)!;        
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedKen.EntityId), null));

        // Act
        var sut = Context.GetApp<TimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void TimerApp_SleeptimerbeddenkidsFinishedEvent_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(sleeptimerbeddenkidsFinishedEvent)!;
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedDamon.EntityId), null));
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedCaitlyn.EntityId), null));

        // Act
        var sut = Context.GetApp<TimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData(@"{ ""event_type"": ""timer.finished"" }")]
    [InlineData(@"{ ""event_type"": ""timer.finished"", ""data"": { ""entity_id"": ""timer.other"" } }")]
    [InlineData(@"{ ""event_type"": ""timer.finished"", ""data"": null }")]
    public void TimerApp_OtherOrEmptyTimerFinished_BedsStayOn(string json)
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(json)!;

        // Act
        var sut = Context.GetApp<TimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
    }

    [Theory]
    [InlineData(70, 0.7)]
    [InlineData(35, 0.35)]
    public void TimerApp_SpeakersIdle10Seconds_VolumeOfTheSetting(double setting, double volume)
    {
        // Arrange
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Speakers.VolumeAfterPlaying)).Returns(setting);
        HaMock.Setup(x => x.CallService("media_player", "volume_set",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == Entities.MediaPlayer.Speakers.EntityId),
            It.Is<MediaPlayerVolumeSetParameters>(p => p.VolumeLevel == volume)));
        var sut = Context.GetApp<TimerApp>();

        // Act
        HaMock.TriggerStateChange(Entities.MediaPlayer.Speakers, "idle");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(9).Ticks);
        HaMock.Verify(x => x.CallService("media_player", "volume_set", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);

        // Assert
        HaMock.Verify(x => x.CallService("media_player", "volume_set", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Once);
    }

    [Fact]
    public void TimerApp_SpeakersPlaying_VolumeUnchanged()
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var sut = Context.GetApp<TimerApp>();

        // Act
        HaMock.TriggerStateChange(Entities.MediaPlayer.Speakers, "playing");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);

        // Assert
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
    }

    private void SetDevice(string sensor, params (string, string)[] identifiers) =>
        HaMock.Object.Registrations[sensor] = new EntityRegistration { Id = sensor, Device = TestDevices.Create(sensor, identifiers) };

    private void VerifyZhaCalls(Times times) =>
        HaMock.Verify(x => x.CallService("zha", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), times);

    [Theory]
    [InlineData("binary_sensor.motion_inkom")]
    [InlineData("binary_sensor.motion_keuken")]
    [InlineData("binary_sensor.motion_eetkamer")]
    [InlineData("binary_sensor.motion_veranda")]
    public void TimerApp_MotionOn2Seconds_ResetsTheOccupancyAtTheAddressOfTheDevice(string sensor)
    {
        // Arrange - a device can also have an identifier of another integration, in any order
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("zha", "set_zigbee_cluster_attribute", null, It.IsAny<object>()));
        SetDevice(sensor, ("deconz", "other"), ("zha", "00:11"));
        var sut = Context.GetApp<TimerApp>();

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
    public void TimerApp_SensorReplacedWhileRunning_UsesTheNewAddress()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("zha", "set_zigbee_cluster_attribute", null, It.IsAny<object>()));
        var sensor = Entities.BinarySensor.MotionKeuken.EntityId;
        SetDevice(sensor, ("zha", "00:11"));
        var sut = Context.GetApp<TimerApp>();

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
    public void TimerApp_SensorWithoutZhaDevice_NothingSent(bool otherDevice)
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var sensor = Entities.BinarySensor.MotionKeuken.EntityId;
        if (otherDevice)
        {
            SetDevice(sensor, ("deconz", "other"));
        }
        var sut = Context.GetApp<TimerApp>();

        // Act
        HaMock.Object.TriggerStateChange(sensor, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

        // Assert
        VerifyZhaCalls(Times.Never());
    }
}
