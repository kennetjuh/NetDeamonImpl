using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

public class SleepTimerAppTest : TestBase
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
    public void SleepTimerApp_VacuumNoHoliday_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        HaMock.TriggerStateChange(Entities.InputText.Housestate.EntityId, new EntityState() { State = "Home" });
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(20).AddMinutes(59).ToUniversalTime().Ticks);

        // Act
        var app = Context.GetApp<SleepTimerApp>();
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);

        // Assert
        VerifyAllMocks();
    }


    [Fact]
    public void SleepTimerApp_SleeptimerbeddenFinishedEvent_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(sleeptimerbeddenFinishedEvent)!;        
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedKen.EntityId), null));

        // Act
        var sut = Context.GetApp<SleepTimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void SleepTimerApp_SleeptimerbeddenkidsFinishedEvent_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(sleeptimerbeddenkidsFinishedEvent)!;
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedDamon.EntityId), null));
        HaMock.Setup(x => x.CallService("switch", "turn_off", It.Is<ServiceTarget>(x => x.EntityIds!.SingleOrDefault()! == Entities.Switch.BedCaitlyn.EntityId), null));

        // Act
        var sut = Context.GetApp<SleepTimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData(@"{ ""event_type"": ""timer.finished"" }")]
    [InlineData(@"{ ""event_type"": ""timer.finished"", ""data"": { ""entity_id"": ""timer.other"" } }")]
    [InlineData(@"{ ""event_type"": ""timer.finished"", ""data"": null }")]
    public void SleepTimerApp_OtherOrEmptyTimerFinished_BedsStayOn(string json)
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var @event = JsonSerializer.Deserialize<Event>(json)!;

        // Act
        var sut = Context.GetApp<SleepTimerApp>();
        HaMock.TriggerEvent(@event);

        // Assert
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
    }
}
