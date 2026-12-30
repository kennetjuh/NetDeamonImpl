using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

/// <summary>Tuesday 13 January 2026 is a collection day.</summary>
public class WasteReminderAppTest : TestBase
{
    private static readonly DateOnly Tuesday = new(2026, 1, 13);

    private readonly Subject<NotifyActionEnum> _pressed = new();
    private readonly Subject<TimeOnly> _timeChanges = new();
    private readonly Subject<TimeOnly> _reminderChanges = new();
    private readonly List<(DateTime Time, string Title, string Message)> _sent = [];
    private readonly List<DateTime> _cleared = [];
    private bool _done;

    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 1, day, hour, minute, 0, DateTimeKind.Local);

    private void GoTo(DateTime time) => Scheduler.AdvanceTo(new DateTimeOffset(time).UtcTicks);

    private void SetDone(bool on)
    {
        _done = on;
        SetToggle(Settings.Waste.AlreadyAtTheStreet, on);
    }

    private void Start(DateTime time, params (WasteKind, DateOnly)[] days)
    {
        ResetAllMocks();
        GoTo(time);
        SettingsProviderMock.Setup(x => x.Get(Settings.Waste.FirstReminder)).Returns(new TimeOnly(8, 0));
        SettingsProviderMock.Setup(x => x.Changes(Settings.Waste.FirstReminder)).Returns(_timeChanges);
        SettingsProviderMock.Setup(x => x.Get(Settings.Waste.SecondReminder)).Returns(new TimeOnly(18, 0));
        SettingsProviderMock.Setup(x => x.Changes(Settings.Waste.SecondReminder)).Returns(_reminderChanges);
        NotifyMock.Setup(x => x.ActionPressed).Returns(_pressed);
        NotifyMock.Setup(x => x.Clear(NotifyTagEnum.Waste)).Callback(() => _cleared.Add(Scheduler.Now.LocalDateTime));
        NotifyMock.Setup(x => x.NotifyGsmKenPersistent(It.IsAny<string>(), It.IsAny<string>(), NotifyTagEnum.Waste,
                It.Is<List<NotifyActionEnum>>(a => a.SequenceEqual(new[] { NotifyActionEnum.WasteDone }))))
            .Callback<string, string, NotifyTagEnum, List<NotifyActionEnum>>((t, m, _, _) => _sent.Add((Scheduler.Now.LocalDateTime, t, m)));
        HaMock.Setup(x => x.CallService("input_boolean", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, service, target, _) =>
            {
                Assert.Equal(Settings.Waste.AlreadyAtTheStreet.EntityId, target!.EntityIds!.Single());
                SetDone(service == "turn_on");
            });
        Context.GetApp<WasteReminderApp>();
        Waste.Set(days);
    }

    [Fact]
    public void DayBefore_MorningAndEvening_NothingOnOtherDays_RemovedAfterTheCollection()
    {
        Start(At(9, 12), (WasteKind.Waste, Tuesday));

        GoTo(At(20, 12));

        Assert.Equal([At(12, 8), At(12, 18)], _sent.Select(x => x.Time));
        Assert.All(_sent, x => Assert.Equal(("Afval", "Morgen (dinsdag) ophaling, vandaag aan straat zetten"), (x.Title, x.Message)));
        Assert.Equal([At(14, 0)], _cleared);
    }

    [Theory]
    [InlineData(true, false, "Afval")]
    [InlineData(false, true, "Papier")]
    [InlineData(true, true, "Afval en papier")]
    public void TitleSaysWhat(bool waste, bool paper, string expected)
    {
        var days = new List<(WasteKind, DateOnly)>();
        if (waste) days.Add((WasteKind.Waste, Tuesday));
        if (paper) days.Add((WasteKind.Paper, Tuesday));
        Start(At(12, 7), [.. days]);

        GoTo(At(12, 9));

        Assert.Equal(expected, Assert.Single(_sent).Title);
    }

    [Fact]
    public void Done_RemovesIt_NoReminder_NextTimeAsksAgain()
    {
        Start(At(12, 7), (WasteKind.Waste, Tuesday), (WasteKind.Paper, new DateOnly(2026, 1, 17)));
        GoTo(At(12, 9));

        _pressed.OnNext(NotifyActionEnum.WasteDone);

        Assert.True(_done);
        Assert.Equal([At(12, 9)], _cleared);
        GoTo(At(12, 23));
        Assert.Single(_sent);
        Assert.True(_done);
        GoTo(At(13, 1));
        Assert.False(_done);
        GoTo(At(16, 9));
        Assert.Equal((At(16, 8), "Papier"), (_sent[^1].Time, _sent[^1].Title));
    }

    [Fact]
    public void DonePressedWhileAlreadyDone_StillRemovesIt()
    {
        Start(At(12, 7), (WasteKind.Waste, Tuesday));
        SetDone(true);
        _cleared.Clear();

        _pressed.OnNext(NotifyActionEnum.WasteDone);

        Assert.Single(_cleared);
        Assert.True(_done);
    }

    [Fact]
    public void OtherButton_Ignored()
    {
        Start(At(12, 9), (WasteKind.Waste, Tuesday));

        _pressed.OnNext(NotifyActionEnum.AlarmDisarm);

        Assert.False(_done);
        Assert.Empty(_cleared);
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(10, false)]
    public void DoneAtStart_OnlyKeptAroundTheCollection(int day, bool kept)
    {
        Start(At(day, 12));
        SetDone(true);

        Waste.Set((WasteKind.Waste, Tuesday));

        Assert.Equal(kept, _done);
    }

    [Fact]
    public void RestartAfterDone_NoReminder()
    {
        Start(At(12, 12));
        SetDone(true);
        Waste.Set((WasteKind.Waste, Tuesday));

        GoTo(At(12, 20));

        Assert.Empty(_sent);
    }

    [Theory]
    [InlineData("Holiday", 0)]
    [InlineData("Away", 1)]
    public void Holiday_NothingSent(string houseState, int sent)
    {
        Start(At(12, 7), (WasteKind.Waste, Tuesday));
        HaMock.TriggerStateChange(Entities.InputText.Housestate, houseState);

        GoTo(At(12, 9));

        Assert.Equal(sent, _sent.Count);
    }

    [Fact]
    public void ToggleOff_RemovesIt_NothingSent()
    {
        Start(At(12, 7), (WasteKind.Waste, Tuesday));
        GoTo(At(12, 9));

        SetToggle(Settings.Waste.RemindTheDayBefore, false);

        Assert.Single(_cleared);
        GoTo(At(12, 20));
        Assert.Single(_sent);
        SetToggle(Settings.Waste.RemindTheDayBefore, true);
        Assert.Single(_cleared);
    }

    [Fact]
    public void TimesChanged_OldTimesNoLongerUsed()
    {
        Start(At(12, 7), (WasteKind.Waste, Tuesday));

        _timeChanges.OnNext(new TimeOnly(9, 30));
        _reminderChanges.OnNext(new TimeOnly(19, 0));
        GoTo(At(12, 23));

        Assert.Equal([At(12, 9, 30), At(12, 19)], _sent.Select(x => x.Time));
    }

    [Fact]
    public void ReadsTheCalendar_AtStart_EveryHour_AndWhenItIsLoaded()
    {
        Start(At(12, 9));
        Assert.Equal(1, Waste.RefreshCalls);

        GoTo(At(12, 11, 30));
        Assert.Equal(3, Waste.RefreshCalls);

        HaMock.Object.TriggerStateChange("calendar.afval", "off");
        Assert.Equal(4, Waste.RefreshCalls);
        HaMock.Object.TriggerStateChange("calendar.afval", "on");
        Assert.Equal(4, Waste.RefreshCalls);
        HaMock.Object.TriggerStateChange("calendar.afval", "unavailable");
        HaMock.Object.TriggerStateChange("calendar.afval", "on");
        Assert.Equal(5, Waste.RefreshCalls);
    }
}
