using Moq;
using NetDaemonImpl.apps;
using NetDaemonImpl.Modules;
using System.Linq;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using Xunit;

namespace NetDaemonTest.Apps;

public class NotifyAppTest : TestBase
{
    const string imageName = "imageName";
    private HouseNotificationImageCreator Picture = null!;

    private void SetZhaDevice(string deviceId, params (string EntityId, string State)[] entities)
    {
        foreach (var (entityId, state) in entities)
        {
            HaMock.Object.Registrations[entityId] = new NetDaemon.HassModel.Entities.EntityRegistration { Id = entityId, Platform = "zha", Device = TestDevices.Create(deviceId) };
            HaMock.Object.TriggerStateChange(entityId, new NetDaemon.HassModel.Entities.EntityState { State = state });
        }
    }

    private string[] PictureTexts() => Picture.Layout().Where(i => i.Kind == ImageItemKind.Text).Select(i => i.Text!).ToArray();
    private readonly System.Reactive.Subjects.Subject<TimeOnly> bedAlarmTimeChanges = new();
    private readonly System.Reactive.Subjects.Subject<string> tadoScheduleChanges = new();
    private readonly System.Reactive.Subjects.Subject<NotifyActionEnum> actionPressed = new();
    private readonly System.Reactive.Subjects.Subject<string> alarmStateChanges = new();

    private void SetupDefaultMocks(TimeOnly? bedAlarmTime = null)
    {
        // Off, so the tests of the spoken message have no phone notification
        SetToggle(Settings.KidsBedReminder.PhonesOfTheKids, false);
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.Time)).Returns(bedAlarmTime ?? new TimeOnly(20, 30));
        SettingsProviderMock.Setup(x => x.Changes(Settings.KidsBedReminder.Time)).Returns(bedAlarmTimeChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Heating.Mode)).Returns(tadoScheduleChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Alarm.State)).Returns(alarmStateChanges);
        NotifyMock.Setup(x => x.ActionPressed).Returns(actionPressed);
        // The configuration goes to a real picture, so tests can check what it shows
        Picture = new HouseNotificationImageCreator(Scheduler);
        HouseNotificationImageCreatorMock.Setup(x => x.Clear()).Callback(() => Picture.Clear());
        HouseNotificationImageCreatorMock.Setup(x => x.Status(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<Func<bool>>(), It.IsAny<bool>()))
            .Callback<byte[], string, Func<bool>, bool>((i, l, c, h) => Picture.Status(i, l, c, h));
        HouseNotificationImageCreatorMock.Setup(x => x.Value(It.IsAny<ImageSide>(), It.IsAny<byte[]>(), It.IsAny<Func<string?>>(), It.IsAny<Func<string?>?>(), It.IsAny<bool>(), It.IsAny<Func<byte[]?>?>()))
            .Callback<ImageSide, byte[], Func<string?>, Func<string?>?, bool, Func<byte[]?>?>((s, i, v, n, l, vi) => Picture.Value(s, i, v, n, l, vi));
        HouseNotificationImageCreatorMock.Setup(x => x.Footer(It.IsAny<Func<string?>>()))
            .Callback<Func<string?>>(f => Picture.Footer(f));
        HouseNotificationImageCreatorMock.Setup(x => x.CreateImage());
        HouseNotificationImageCreatorMock.Setup(x => x.GetImagePath()).Returns(imageName);
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Home Assistant gestart", imageName, NotifyPriorityEnum.high, It.IsAny<List<NotifyActionEnum>>()));
    }

    [Fact]
    public void NotifyApp_Constructor_CheckEvents()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_DailyBedAlarm_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."));

        // Act
        var app = Context.GetApp<NotifyApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_DailyBedAlarmWithTimeChange_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(17, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."));

        // Act
        var app = Context.GetApp<NotifyApp>();
        bedAlarmTimeChanges.OnNext(new TimeOnly(18, 30));
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_DailyBedAlarmDisabled_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(false);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);

        // Act
        var app = Context.GetApp<NotifyApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData("Holiday", 0)]
    [InlineData("Away", 1)]
    public void NotifyApp_DailyBedAlarm_NotDuringHoliday(string houseState, int calls)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(18, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        NotifyMock.Setup(x => x.NotifyHouse(It.IsAny<string>()));
        HaMock.Object.TriggerStateChange("input_text.housestate", houseState);
        Scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 2, 17, 0, 0, DateTimeKind.Local)).UtcTicks);

        // Act
        var app = Context.GetApp<NotifyApp>();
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
        var app = Context.GetApp<NotifyApp>();

        // Act / Assert - nothing before the time
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(29).Ticks);
        VerifyBedNotifications(false, false, false);
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);
        var home = houseState != "Holiday";
        VerifyBedNotifications(home && house, home && kids, home && ken);
    }

    private void VerifyBedNotifications(bool house, bool kids, bool ken)
    {
        NotifyMock.Verify(x => x.NotifyHouse("Damon en Caitlyn, jullie mogen je bed aanzetten."), Times.Exactly(house ? 1 : 0));
        NotifyMock.Verify(x => x.NotifyGsmKids("Bedtijd", "Jullie mogen je bed aanzetten.", NotifyPriorityEnum.high), Times.Exactly(kids ? 1 : 0));
        NotifyMock.Verify(x => x.NotifyGsmKen("Bedtijd", "Damon en Caitlyn mogen hun bed aanzetten.", NotifyPriorityEnum.high, null, null), Times.Exactly(ken ? 1 : 0));
    }

    [Fact]
    public void NotifyApp_HouseState_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        HouseNotificationImageCreatorMock.Setup(x => x.CreateImage());
        HouseNotificationImageCreatorMock.Setup(x => x.GetImagePath()).Returns(imageName);

        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Thuis", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Home");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_DayNightState_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        HouseNotificationImageCreatorMock.Setup(x => x.CreateImage());
        HouseNotificationImageCreatorMock.Setup(x => x.GetImagePath()).Returns(imageName);

        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Het is dag", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight, "Day");

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData("Away", "Weg")]
    [InlineData("Sleeping", "Slapen")]
    [InlineData("Holiday", "Op reis")]
    [InlineData("invalid", "Thuis")]
    public void NotifyApp_HouseStateChanged_SameWordAsOnThePicture(string state, string expected)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Vakantie");
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputText.Housestate, state);

        // Assert
        VerifyHouseStateNotifications(expected, Times.Once());
        Assert.Equal(expected, PictureTexts()[0]);
    }

    [Fact]
    public void NotifyApp_Night_Notifies()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Het is nacht", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputSelect.DayOrNight, "Night");

        // Assert
        VerifyHouseStateNotifications("Het is nacht", Times.Once());
    }

    [Fact]
    public void NotifyApp_LocationChangeKen_NoHouseStateNotification()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        HaMock.TriggerStateChange(Entities.Person.Ken, "Werk Ken");
        var app = Context.GetApp<NotifyApp>();
        NotifyMock.Invocations.Clear();

        // Act
        HaMock.TriggerStateChange(Entities.Person.Ken, "Away");

        // Assert - Ken is not on the picture
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<List<NotifyActionEnum>>()), Times.Never);
    }

    [Theory]
    [InlineData("Armed", "Alarm aan")]
    [InlineData("Disarmed", "Alarm uit")]
    public void NotifyApp_AlarmChanged_NotifiesNewState(string state, string expected)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act
        alarmStateChanges.OnNext(state);

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData("Arming")]
    [InlineData("Triggering")]
    [InlineData("Triggered")]
    public void NotifyApp_AlarmPhaseBetween_NoHouseStateNotification(string state)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        var app = Context.GetApp<NotifyApp>();

        // Act - the strict mock fails on any other notification
        alarmStateChanges.OnNext(state);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Picture_ShowsHouseStateDayNightAlarmThermostatAndLux()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Kantoor week");
        HaMock.Object.TriggerStateChange(Entities.InputText.Housestate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Away" });
        HaMock.Object.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Night" });
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Armed");
        HaMock.Object.TriggerStateChange(Entities.Climate.TadoSmartThermostatRu3248113920.EntityId, "heat", new { current_temperature = 18.94, temperature = 15.0 });
        HaMock.Object.TriggerStateChange(Entities.Sensor.SensorLux1.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "12" });
        HaMock.Object.TriggerStateChange(Entities.Sensor.SensorLux2.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "7" });
        HaMock.Object.TriggerStateChange(Entities.Sensor.MultiBuitenVerandaTemperature.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "7.96" });
        HaMock.Object.TriggerStateChange(Entities.Sensor.MultiBuitenTemperature.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "8.48" });
        HaMock.Object.TriggerStateChange(Entities.Sensor.KeukenNextScheduleTemperature.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "19" });
        var nextChange = Scheduler.Now.AddMinutes(30).ToString("O");
        HaMock.Object.TriggerStateChange(Entities.Sensor.KeukenNextScheduleChange.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = nextChange });
        HaMock.Object.TriggerStateChange(Entities.Update.HomelabUpdatesFrigate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "on" });
        HaMock.Object.TriggerStateChange(Entities.Update.HomelabUpdatesCrafty.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "off" });
        SetZhaDevice("dev1", ("sensor.motion_veranda_battery", "unavailable"), ("binary_sensor.motion_veranda", "unavailable"));

        Assert.Equal(1, NetDaemonImpl.HouseFacts.OfflineZhaDevices(HaMock.Object));

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        var texts = PictureTexts();
        var next = NetDaemonImpl.HouseFacts.ScheduleTime(nextChange, Scheduler.Now);
        Assert.NotNull(next);
        var dash = HouseNotificationImageCreator.Dash; // the waste calendar is not loaded
        Assert.Equal(["Weg", "Nacht", "Alarm aan", "18.9°", "15.0°", "Kantoor week", "19.0°", next, "8.0°", "8.5°", dash, dash, "Lux 12 · 7  ·  1 update  ·  1 ZHA offline"], texts[..^1]);
        Assert.True(Assert.Single(Picture.Layout(), i => i.Kind == ImageItemKind.Chip && i.Highlight).Rect.Left > 0);
        // Only the setpoint and the tado schedule send a notification when they change: only they are bright
        var bright = Picture.Layout().Where(i => i.Kind == ImageItemKind.Text && i.Alpha == HouseNotificationImageCreator.Bright).Select(i => i.Text);
        Assert.Equal(["Weg", "Nacht", "Alarm aan", "15.0°", "Kantoor week"], bright);
    }

    [Theory]
    [InlineData("Away", 15.0, "15.0°", "Afwezig")]
    [InlineData("17°", 17.0, "17.0°", "Vast")]
    [InlineData("18°", 18.0, "18.0°", "Vast")]
    public void Picture_NoActiveSchedule_NoNextSwitchPoint(string option, double setpoint, string expectedSetpoint, string expectedNote)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns(option);
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Armed");
        HaMock.Object.TriggerStateChange(Entities.InputText.Housestate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Holiday" });
        HaMock.TriggerStateChange(Entities.Climate.TadoSmartThermostatRu3248113920, "heat", new { current_temperature = 18.2, temperature = setpoint });
        // Tado still reports the next switch point of the schedule
        HaMock.TriggerStateChange(Entities.Sensor.KeukenNextScheduleTemperature, "19.0");
        HaMock.TriggerStateChange(Entities.Sensor.KeukenNextScheduleChange, Scheduler.Now.AddHours(3).ToString("O"));

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        var texts = PictureTexts();
        Assert.Equal(["18.2°", expectedSetpoint, expectedNote, HouseNotificationImageCreator.Dash, "Geen schema"], texts[3..8]);
        Assert.DoesNotContain("19.0°", texts);
    }

    [Fact]
    public void Picture_AppLoadedAgain_NothingDouble()
    {
        // After a Home Assistant restart the apps are created again, but the picture is the same object
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Vakantie");
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");
        Context.GetApp<NotifyApp>().Dispose();
        var first = Picture.Layout();

        Context.GetApp<NotifyApp>();

        Assert.True(first.Count > 2);
        Assert.Equal(first.Select(i => (i.Kind, i.Rect, i.Text)), Picture.Layout().Select(i => (i.Kind, i.Rect, i.Text)));
    }

    [Fact]
    public void Picture_AlarmOffAndUnknownThermostat()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Vakantie");
        HaMock.Object.TriggerStateChange(Entities.InputText.Housestate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Sleeping" });
        HaMock.Object.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Day" });
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        var texts = PictureTexts();
        var dash = HouseNotificationImageCreator.Dash;
        Assert.Equal(["Slapen", "Dag", "Alarm uit", dash, dash, "Vakantie", dash, dash, dash, dash, dash], texts[..11]);
        Assert.DoesNotContain(Picture.Layout(), i => i.Highlight);
        // No updates, no offline devices: only lux in the footer
        Assert.Equal($"Lux {dash} · {dash}", texts[11]);
    }

    [Theory]
    [InlineData("Kids week", "Verwarming: Kids week")]
    [InlineData("Away", "Verwarming: Afwezig")]
    public void NotifyApp_TadoScheduleChanged_Notifies(string option, string expected)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act
        tadoScheduleChanges.OnNext(option);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_RefreshButton_NewPictureSilently_OtherButtonsIgnored()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Vernieuwd", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));
        var app = Context.GetApp<NotifyApp>();

        // Act
        actionPressed.OnNext(NotifyActionEnum.AnswerCall);
        actionPressed.OnNext(NotifyActionEnum.RefreshHouseState);

        // Assert
        VerifyAllMocks();
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen("Huis", "Vernieuwd", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()), Times.Once);
        HouseNotificationImageCreatorMock.Verify(x => x.CreateImage(), Times.Exactly(2));
    }

    [Theory]
    [InlineData("Home", "Thuis")]
    [InlineData("Holiday", "Op reis")]
    public void Picture_ShowsTheOtherHouseStates_RoundedLuxAndSeveralUpdates(string houseState, string label)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Vakantie");
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");
        HaMock.TriggerStateChange(Entities.InputText.Housestate, houseState);
        HaMock.TriggerStateChange(Entities.Sensor.SensorLux1, "12.6");
        HaMock.TriggerStateChange(Entities.Sensor.SensorLux2, "7.4");
        HaMock.TriggerStateChange(Entities.Update.HomelabUpdatesFrigate, "on");
        HaMock.TriggerStateChange(Entities.Update.HomelabUpdatesCrafty, "on");

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        var texts = PictureTexts();
        Assert.Equal([label, "Dag", "Alarm uit"], texts[..3]);
        Assert.Equal("Lux 13 · 7  ·  2 updates", texts[^2]);
    }

    [Fact]
    public void NotifyApp_OtherNotificationButton_NoNewPicture()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        var app = Context.GetApp<NotifyApp>();

        // Act - the strict mock fails on any other notification
        actionPressed.OnNext(NotifyActionEnum.AnswerCall);

        // Assert - only the picture of the start
        HouseNotificationImageCreatorMock.Verify(x => x.CreateImage(), Times.Once);
    }

    [Fact]
    public void NotifyApp_ThermostatSetpointChanged_NotifiesOnlyThen()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        var thermostat = Entities.Climate.TadoSmartThermostatRu3248113920;
        HaMock.TriggerStateChange(thermostat, "heat", new { temperature = 15.0, current_temperature = 18.0 });
        var expected = $"Thermostaat: {19.5:F1}°C";
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act - first only the room temperature, then the setpoint
        HaMock.TriggerStateChange(thermostat, "heat", new { temperature = 15.0, current_temperature = 18.5 });
        HouseNotificationImageCreatorMock.Verify(x => x.CreateImage(), Times.Once);
        HaMock.TriggerStateChange(thermostat, "heat", new { temperature = 19.54, current_temperature = 18.5 });

        // Assert
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen("Huis", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()), Times.Once);
    }

    [Fact]
    public void NotifyApp_BedAlarmTimeMoved_OldTimeNoLongerUsed()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks(new TimeOnly(17, 30));
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(true);
        NotifyMock.Setup(x => x.NotifyHouse(It.IsAny<string>()));
        Scheduler.AdvanceTo(new DateTimeOffset(new DateTime(2026, 1, 2, 17, 0, 0, DateTimeKind.Local)).UtcTicks);
        var app = Context.GetApp<NotifyApp>();

        // Act
        bedAlarmTimeChanges.OnNext(new TimeOnly(18, 30));

        // Assert
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        NotifyMock.Verify(x => x.NotifyHouse(It.IsAny<string>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromHours(1).Ticks);
        NotifyMock.Verify(x => x.NotifyHouse(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public void Picture_WasteDays_TruckOnTheDayItself()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.Mode)).Returns("Vakantie");
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");
        SettingsProviderMock.Setup(x => x.Get(Settings.KidsBedReminder.SpokenInTheHouse)).Returns(false);
        var today = DateOnly.FromDateTime(Scheduler.Now.LocalDateTime);
        Waste.Set((WasteKind.Waste, today.AddDays(6)), (WasteKind.Paper, today.AddDays(1)));
        var app = Context.GetApp<NotifyApp>();

        // Act / Assert
        Assert.Equal(["6d", "1d"], PictureTexts()[^4..^2]);
        var icons = Picture.Layout().Count(i => i.Kind == ImageItemKind.Icon);

        // The next day: the paper is collected
        Scheduler.AdvanceBy(TimeSpan.FromDays(1).Ticks);
        Assert.Equal("5d", PictureTexts()[^3]);
        Assert.DoesNotContain("0d", PictureTexts());
        Assert.Equal(icons + 1, Picture.Layout().Count(i => i.Kind == ImageItemKind.Icon));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void WasteCalendarReadAfterTheStart_OneNewPicture(bool loadedAtStart, int pictures)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Home Assistant gestart", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        if (loadedAtStart)
        {
            Waste.Set();
        }
        var app = Context.GetApp<NotifyApp>();

        // Act
        Waste.Set();
        Waste.Set();

        // Assert
        HouseNotificationImageCreatorMock.Verify(x => x.CreateImage(), Times.Exactly(pictures));
    }

    private void VerifyHouseStateNotifications(string message, Times times) =>
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen("Huis", message, imageName, It.IsAny<NotifyPriorityEnum>(), It.IsAny<List<NotifyActionEnum>>()), times);

    [Fact]
    public void HouseStateNotificationOff_NothingSent_AlsoNotAtStart()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SetToggle(Settings.PhoneNotifications.HouseStatus, false);
        var app = Context.GetApp<NotifyApp>();

        // Act
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Home");
        tadoScheduleChanges.OnNext("Vakantie");

        // Assert
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<List<NotifyActionEnum>>()), Times.Never);
    }

    [Fact]
    public void HouseStateNotification_TurnedOffRemovesIt_TurnedOnSendsItAgain()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.Clear(NotifyTagEnum.HouseStateChanged));
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("Huis", "Melding staat aan", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act / Assert
        SetToggle(Settings.PhoneNotifications.HouseStatus, false);
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.HouseStateChanged), Times.Once);
        VerifyHouseStateNotifications("Melding staat aan", Times.Never());

        SetToggle(Settings.PhoneNotifications.HouseStatus, true);
        VerifyHouseStateNotifications("Melding staat aan", Times.Once());
    }
}
