using Microsoft.Extensions.Logging;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules;
using NetDaemonInterface;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Modules;

public class WasteCalendarTest
{
    private readonly Mock<IHaContext> _ha = new();
    private readonly Mock<ILogger<WasteCalendar>> _logger = new();
    private readonly Microsoft.Reactive.Testing.TestScheduler _scheduler = new();
    private readonly WasteCalendar _sut;
    private int _refreshed;

    public WasteCalendarTest()
    {
        GoTo(new DateTime(2026, 12, 25, 8, 0, 0, DateTimeKind.Local));
        _sut = new WasteCalendar(_ha.Object, _scheduler, _logger.Object);
        _sut.Refreshed.Subscribe(_ => _refreshed++);
    }

    private void GoTo(DateTime local) => _scheduler.AdvanceTo(new DateTimeOffset(local).UtcTicks);

    private void Answer(string? json) =>
        _ha.Setup(x => x.CallServiceWithResponseAsync("calendar", "get_events", It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .ReturnsAsync(json is null ? null : JsonDocument.Parse(json).RootElement);

    private static string Events(params string[] events) => $$$"""{"calendar.afval":{"events":[{{{string.Join(",", events)}}}]}}""";

    private static string Event(string summary, string start) => $$"""{"start":"{{start}}","end":"x","summary":"{{summary}}"}""";

    private void VerifyWarnings(int count) => _logger.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
        It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Exactly(count));

    [Fact]
    public async Task ReadsWasteAndPaper_OtherKindsIgnored()
    {
        Answer(Events(Event("Pmd", "2026-12-26"), Event("Tuinafval", "2026-12-27"), Event("Huisvuil", "2027-01-12"), Event("Huisvuil", "2026-12-29"),
            Event("Papier & karton", "2027-01-30")));

        await _sut.RefreshAsync();

        Assert.True(_sut.Loaded);
        Assert.Equal(1, _refreshed);
        Assert.Equal(4, _sut.DaysUntilNext(WasteKind.Waste));
        Assert.Equal(36, _sut.DaysUntilNext(WasteKind.Paper));
        Assert.True(_sut.IsCollected(WasteKind.Waste, new DateOnly(2026, 12, 29)));
        Assert.False(_sut.IsCollected(WasteKind.Paper, new DateOnly(2026, 12, 29)));
        Assert.False(_sut.IsCollected(WasteKind.Waste, new DateOnly(2026, 12, 26)));
    }

    [Fact]
    public async Task DaysCountDown_TodayIsZero_ThenTheNextOne()
    {
        Answer(Events(Event("Huisvuil", "2026-12-29T06:00:00+01:00"), Event("Huisvuil", "2027-01-12")));
        await _sut.RefreshAsync();

        GoTo(new DateTime(2026, 12, 29, 23, 59, 0, DateTimeKind.Local));
        Assert.Equal(0, _sut.DaysUntilNext(WasteKind.Waste));
        GoTo(new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Local));
        Assert.Equal(13, _sut.DaysUntilNext(WasteKind.Waste));
        Assert.True(_sut.IsCollected(WasteKind.Waste, new DateOnly(2026, 12, 29)));
    }

    [Fact]
    public async Task AsksFromYesterdayToTwoMonthsAhead()
    {
        CalendarGetEventsParameters? data = null;
        _ha.Setup(x => x.CallServiceWithResponseAsync("calendar", "get_events", It.Is<ServiceTarget>(t => t.EntityIds!.Single() == "calendar.afval"), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, _, d) => data = (CalendarGetEventsParameters)d!)
            .ReturnsAsync(JsonDocument.Parse(Events()).RootElement);

        await _sut.RefreshAsync();

        Assert.Equal(new DateTime(2026, 12, 24), data!.StartDateTime);
        Assert.Equal(new DateTime(2027, 2, 25), data.EndDateTime);
        Assert.True(_sut.Loaded);
        Assert.Null(_sut.DaysUntilNext(WasteKind.Waste));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"calendar.afval":{}}""")]
    [InlineData("""{"calendar.afval":{"events":[{"start":"unreadable","summary":"Huisvuil"}]}}""")]
    public async Task WrongAnswer_Warning_KeepsTheEarlierDates(string? answer)
    {
        Answer(answer);
        await _sut.RefreshAsync();
        Assert.False(_sut.Loaded);
        Assert.Null(_sut.DaysUntilNext(WasteKind.Waste));
        Assert.False(_sut.IsCollected(WasteKind.Waste, new DateOnly(2026, 12, 29)));

        Answer(Events(Event("Huisvuil", "2026-12-29")));
        await _sut.RefreshAsync();
        Answer(answer);
        await _sut.RefreshAsync();

        Assert.Equal(4, _sut.DaysUntilNext(WasteKind.Waste));
        Assert.Equal(1, _refreshed);
        VerifyWarnings(2);
    }

    [Fact]
    public async Task NoConnection_Warning_NoException()
    {
        _ha.Setup(x => x.CallServiceWithResponseAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .ThrowsAsync(new InvalidOperationException("No connection"));

        await _sut.RefreshAsync();

        VerifyWarnings(1);
        Assert.False(_sut.Loaded);
    }
}
