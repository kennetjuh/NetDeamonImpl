using Moq;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest.Apps;

public class KidsBedReminderAppTest : TestBase
{
    private readonly System.Reactive.Subjects.Subject<TimeOnly> bedAlarmTimeChanges = new();

    private void SetupDefaultMocks(TimeOnly bedAlarmTime)
    {
        // Off, so the tests of the spoken message have no phone notification
        SetToggle(Settings.KidsBedReminder.PhonesOfTheKids, false);
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.Time)).Returns(bedAlarmTime);
        SettingsProviderMock.Setup(x => x.Changes(Settings.KidsBedReminder.Time)).Returns(bedAlarmTimeChanges);
    }

    private void VerifyBedNotifications(bool house, bool kids, bool ken)
    {
        NotifyMock.Verify(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."), Times.Exactly(house ? 1 : 0));
        NotifyMock.Verify(x => x.NotifyGsmKids("Bedtijd", "Jullie mogen je bed aanzetten.", NotifyPriorityEnum.high), Times.Exactly(kids ? 1 : 0));
        NotifyMock.Verify(x => x.NotifyGsmKen("Bedtijd", "Damon en Caitlyn mogen hun bed aanzetten.", NotifyPriorityEnum.high, null, null), Times.Exactly(ken ? 1 : 0));
    }

    [Fact]
    public void KidsBedReminderApp_DailyBedAlarm_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."));

        // Act
        var app = Context.GetApp<KidsBedReminderApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void KidsBedReminderApp_DailyBedAlarmWithTimeChange_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(17, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."));

        // Act
        var app = Context.GetApp<KidsBedReminderApp>();
        bedAlarmTimeChanges.OnNext(new TimeOnly(18, 30));
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void KidsBedReminderApp_DailyBedAlarmDisabled_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(false);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);

        // Act
        var app = Context.GetApp<KidsBedReminderApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData("Holiday", 0)]
    [InlineData("Away", 1)]
    public void KidsBedReminderApp_DailyBedAlarm_NotDuringHoliday(string houseState, int calls)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        NotifyMock.Setup(x => x.NotifyHouse(It.IsAny<string>()));
        HaMock.Object.TriggerStateChange("input_text.housestate", houseState);
        Scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 2, 17, 0, 0, DateTimeKind.Local)).UtcTicks);

        // Act
        var app = Context.GetApp<KidsBedReminderApp>();
        Scheduler.AdvanceBy(TimeSpan.FromHours(2).Ticks);

        // Assert
        NotifyMock.Verify(x => x.NotifyHouse(It.IsAny<string>()), Times.Exactly(calls));
    }

    [Theory]
    [InlineData("Home", true, false, false)]
    [InlineData("Home", false, true, false)]
    [InlineData("Home", false, false, true)]
    [InlineData("Home", true, true, true)]
    [InlineData("Home", false, false, false)]
    [InlineData("Holiday", true, true, true)]
    public void BedNotifications_SameTimeButIndependent(string houseState, bool house, bool kids, bool ken)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SetToggle(Settings.KidsBedReminder.PhonesOfTheKids, kids);
        SetToggle(Settings.KidsBedReminder.PhoneOfKen, ken);
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(house);
        NotifyMock.Setup(x => x.NotifyHouse(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmKids(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>()));
        NotifyMock.Setup(x => x.NotifyGsmKen(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), null, null));
        HaMock.Object.TriggerStateChange("input_text.housestate", houseState);
        Scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 2, 18, 0, 0, DateTimeKind.Local)).UtcTicks);
        var app = Context.GetApp<KidsBedReminderApp>();

        // Act / Assert - nothing before the time
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(29).Ticks);
        VerifyBedNotifications(false, false, false);
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        var home = houseState != "Holiday";
        VerifyBedNotifications(home && house, home && kids, home && ken);
    }

    [Fact]
    public void KidsBedReminderApp_BedAlarmTimeMoved_OldTimeNoLongerUsed()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(17, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        NotifyMock.Setup(x => x.NotifyHouse(It.IsAny<string>()));
        Scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 2, 17, 0, 0, DateTimeKind.Local)).UtcTicks);
        var app = Context.GetApp<KidsBedReminderApp>();

        // Act
        bedAlarmTimeChanges.OnNext(new TimeOnly(18, 30));

        // Assert
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        NotifyMock.Verify(x => x.NotifyHouse(It.IsAny<string>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        NotifyMock.Verify(x => x.NotifyHouse(It.IsAny<string>()), Times.Once);
    }
}
