using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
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
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Awake" });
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

    private static long LocalTicks(int day, int hour, int minute) => new DateTimeOffset(new DateTime(2026, 1, day, hour, minute, 0, DateTimeKind.Local)).UtcTicks;

    [Fact]
    public void TimerApp_GaragePlug_OnFrom22To23_EveryOtherDay()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("switch", It.IsAny<string>(), It.IsAny<ServiceTarget>(), null));
        var plug = Entities.Switch.PlugGarage;
        var sut = Context.GetApp<TimerApp>();

        // Act / Assert - 1 January: on at 22:00, off at 23:00
        Scheduler.AdvanceTo(LocalTicks(1, 21, 59));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_on", null, Times.Never());
        Scheduler.AdvanceTo(LocalTicks(1, 22, 1));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_on");
        Scheduler.AdvanceTo(LocalTicks(1, 22, 59));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_off", null, Times.Never());
        Scheduler.AdvanceTo(LocalTicks(1, 23, 1));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_off");

        // Not on 2 January, again on 3 January
        Scheduler.AdvanceTo(LocalTicks(2, 23, 30));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_on");
        Scheduler.AdvanceTo(LocalTicks(3, 23, 30));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_on", null, Times.Exactly(2));
        HaMock.VerifyServiceCalled(plug, "switch", "turn_off", null, Times.Exactly(2));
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

    [Fact]
    public void TimerApp_SpeakersIdle10Seconds_VolumeBackTo70()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("media_player", "volume_set",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == Entities.MediaPlayer.Speakers.EntityId),
            It.Is<MediaPlayerVolumeSetParameters>(p => p.VolumeLevel == 0.7)));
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

    [Fact]
    public void TimerApp_MotionOn2Seconds_ResetsOccupancyOfThatSensor()
    {
        // Arrange
        ResetAllMocks();
        HaMock.Setup(x => x.CallService("zha", "set_zigbee_cluster_attribute", null,
            It.Is<ZhaSetZigbeeClusterAttributeParameters>(p => p.Ieee == "00:15:8D:00:06:5A:27:10" && p.ClusterId == 1280 && p.Attribute == 2)));
        var sut = Context.GetApp<TimerApp>();

        // Act
        HaMock.TriggerStateChange(Entities.BinarySensor.MotionKeuken, "on");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        HaMock.Verify(x => x.CallService("zha", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);

        // Assert
        HaMock.Verify(x => x.CallService("zha", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Once);
        VerifyAllMocks();
    }
}
