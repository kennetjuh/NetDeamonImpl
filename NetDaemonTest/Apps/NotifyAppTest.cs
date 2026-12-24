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
        SettingsProviderMock.Setup(x => x.Get(Settings.Kids.BeddenAlarmTime)).Returns(bedAlarmTime ?? new TimeOnly(20, 30));
        SettingsProviderMock.Setup(x => x.Changes(Settings.Kids.BeddenAlarmTime)).Returns(bedAlarmTimeChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Heating.TadoSchedule)).Returns(tadoScheduleChanges);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Alarm.State)).Returns(alarmStateChanges);
        NotifyMock.Setup(x => x.ActionPressed).Returns(actionPressed);
        // The configuration goes to a real picture, so tests can check what it shows
        Picture = new HouseNotificationImageCreator(Scheduler);
        HouseNotificationImageCreatorMock.Setup(x => x.Status(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<Func<bool>>(), It.IsAny<bool>()))
            .Callback<byte[], string, Func<bool>, bool>((i, l, c, h) => Picture.Status(i, l, c, h));
        HouseNotificationImageCreatorMock.Setup(x => x.Value(It.IsAny<ImageSide>(), It.IsAny<byte[]>(), It.IsAny<Func<string?>>(), It.IsAny<Func<string?>?>(), It.IsAny<bool>()))
            .Callback<ImageSide, byte[], Func<string?>, Func<string?>?, bool>((s, i, v, n, l) => Picture.Value(s, i, v, n, l));
        HouseNotificationImageCreatorMock.Setup(x => x.Footer(It.IsAny<Func<string?>>()))
            .Callback<Func<string?>>(f => Picture.Footer(f));
        HouseNotificationImageCreatorMock.Setup(x => x.CreateImage());
        HouseNotificationImageCreatorMock.Setup(x => x.GetImagePath()).Returns(imageName);
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", "HA startup", imageName, NotifyPriorityEnum.high, It.IsAny<List<NotifyActionEnum>>()));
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
        SettingsProviderMock.Setup(x => x.Get(Settings.Kids.BeddenAlarm)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Attentie, Damon en Caitlyn jullie mogen je bed aan zetten."));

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
        SettingsProviderMock.Setup(x => x.Get(Settings.Kids.BeddenAlarm)).Returns(true);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);
        NotifyMock.Setup(x => x.NotifyHouse("Attentie, Damon en Caitlyn jullie mogen je bed aan zetten."));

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
        SettingsProviderMock.Setup(x => x.Get(Settings.Kids.BeddenAlarm)).Returns(false);
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(18).AddMinutes(29).ToUniversalTime().Ticks);

        // Act
        var app = Context.GetApp<NotifyApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(1).Ticks);

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_HouseState_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        HouseNotificationImageCreatorMock.Setup(x => x.CreateImage());
        HouseNotificationImageCreatorMock.Setup(x => x.GetImagePath()).Returns(imageName);

        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", "House state: Awake", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.InputText.Housestate, "Awake");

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

        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", "Day/Night state: Day", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.InputSelect.DayNight, "Day");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_LocationChangeKenWerkAfterTime_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(16).ToUniversalTime().Ticks);
        HaMock.TriggerStateChange(Entities.Zone.WerkKen, "WerkKen", new ZoneAttributes { FriendlyName = "Werk Ken" });
        HaMock.TriggerStateChange(Entities.Person.Ken, Entities.Zone.WerkKen.Attributes?.FriendlyName!);
        //NotifyMock.Setup(x => x.NotifyGsmGreet("Ken lokatie", "Ken is vertrokken vanuit werk", NotifyPriorityEnum.high, null, null));
        //NotifyMock.Setup(x => x.NotifyHouse("Attentie, Ken is vertrokken vanuit werk"));

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.Person.Ken, "Away");

        // Assert - Ken is not on the picture, so no house state notification
        VerifyAllMocks();
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen(It.IsAny<string>(), It.Is<string>(m => m.StartsWith("Ken")), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<List<NotifyActionEnum>>()), Times.Never);
    }

    [Fact]
    public void NotifyApp_LocationChangeKenWerkBeforeTime_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        Scheduler.AdvanceTo(DateTime.Now.Date.AddHours(12).ToUniversalTime().Ticks);
        HaMock.TriggerStateChange(Entities.Zone.WerkKen, "WerkKen", new ZoneAttributes { FriendlyName = "Werk Ken" });
        HaMock.TriggerStateChange(Entities.Person.Ken, Entities.Zone.WerkKen.Attributes?.FriendlyName!);

        // Act
        var app = Context.GetApp<NotifyApp>();
        HaMock.TriggerStateChange(Entities.Person.Ken, "Away");

        // Assert - Ken is not on the picture, so no house state notification
        VerifyAllMocks();
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen(It.IsAny<string>(), It.Is<string>(m => m.StartsWith("Ken")), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<List<NotifyActionEnum>>()), Times.Never);
    }

    [Fact]
    public void NotifyApp_LocalCalendarOff_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        var app = Context.GetApp<NotifyApp>();
        // Act
        HaMock.TriggerStateChange(Entities.Calendar.Local, "off");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_LocalCalendarOn_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        var app = Context.GetApp<NotifyApp>();
        NotifyMock.Setup(x => x.NotifyGsmKen("Calendar notify test", "Test", NotifyPriorityEnum.high, null, null));

        // Act
        HaMock.TriggerStateChange(Entities.Calendar.Local, "on", new CalendarAttributes() { FriendlyName = "[NotifyHouse] Test" });

        // Assert
        VerifyAllMocks();
    }

    [Theory]
    [InlineData("Armed", "Alarm: Armed")]
    [InlineData("Disarmed", "Alarm: Disarmed")]
    public void NotifyApp_AlarmChanged_NotifiesNewState(string state, string expected)
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", expected, imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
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
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.TadoSchedule)).Returns("Kantoor week");
        HaMock.Object.TriggerStateChange(Entities.InputText.Housestate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Away" });
        HaMock.Object.TriggerStateChange(Entities.InputSelect.DayNight.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Night" });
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
        Assert.Equal(["Away", "Night", "Alarm on", "18.9°", "15.0°", "Kantoor week", "19.0°", next, "8.0°", "8.5°", "Lux 12 · 7  ·  1 update  ·  1 ZHA offline"], texts[..^1]);
        Assert.True(Assert.Single(Picture.Layout(), i => i.Kind == ImageItemKind.Chip && i.Highlight).Rect.Left > 0);
        // Only the setpoint and the tado schedule send a notification when they change: only they are bright
        var bright = Picture.Layout().Where(i => i.Kind == ImageItemKind.Text && i.Alpha == HouseNotificationImageCreator.Bright).Select(i => i.Text);
        Assert.Equal(["Away", "Night", "Alarm on", "15.0°", "Kantoor week"], bright);
    }

    [Fact]
    public void Picture_AlarmOffAndUnknownThermostat()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.TadoSchedule)).Returns("Vakantie");
        HaMock.Object.TriggerStateChange(Entities.InputText.Housestate.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Sleeping" });
        HaMock.Object.TriggerStateChange(Entities.InputSelect.DayNight.EntityId, new NetDaemon.HassModel.Entities.EntityState { State = "Day" });
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns("Disarmed");

        // Act
        var app = Context.GetApp<NotifyApp>();

        // Assert
        var texts = PictureTexts();
        var dash = HouseNotificationImageCreator.Dash;
        Assert.Equal(["Sleeping", "Day", "Alarm off", dash, dash, "Vakantie", dash, dash, dash], texts[..9]);
        Assert.DoesNotContain(Picture.Layout(), i => i.Highlight);
        // No updates, no offline devices: only lux in the footer
        Assert.Equal($"Lux {dash} · {dash}", texts[9]);
    }

    [Fact]
    public void NotifyApp_TadoScheduleChanged_Notifies()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", "Tado schedule: Kids week", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()));
        var app = Context.GetApp<NotifyApp>();

        // Act
        tadoScheduleChanges.OnNext("Kids week");

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void NotifyApp_RefreshButton_NewPictureSilently_OtherButtonsIgnored()
    {
        // Arrange
        ResetAllMocks();
        SetupDefaultMocks();
        NotifyMock.Setup(x => x.NotifyHouseStateGsmKen("House State", "Refreshed", imageName, NotifyPriorityEnum.low,
            It.Is<List<NotifyActionEnum>>(x => x.SequenceEqual(new[] { NotifyActionEnum.RefreshHouseState, NotifyActionEnum.UriDashboard }))));
        var app = Context.GetApp<NotifyApp>();

        // Act
        actionPressed.OnNext(NotifyActionEnum.AnswerCall);
        actionPressed.OnNext(NotifyActionEnum.RefreshHouseState);

        // Assert
        VerifyAllMocks();
        NotifyMock.Verify(x => x.NotifyHouseStateGsmKen("House State", "Refreshed", imageName, NotifyPriorityEnum.low, It.IsAny<List<NotifyActionEnum>>()), Times.Once);
        HouseNotificationImageCreatorMock.Verify(x => x.CreateImage(), Times.Exactly(2));
    }
}
