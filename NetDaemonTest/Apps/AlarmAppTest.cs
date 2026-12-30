using Moq;
using NetDaemon.HassModel;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Apps;

public class AlarmAppTest : TestBase
{
    private const string Image = "/local/alarm.jpg?t=1";
    private readonly Subject<string> alarmStateChanges = new();
    private readonly Subject<HouseStateEvent> houseStateEvents = new();
    private readonly Subject<NotifyActionEnum> actionPressed = new();
    private readonly Subject<ButtonSetting> testPresses = new();
    private string storedState = "Disarmed";

    /// <summary>A service call as the app made it.</summary>
    private sealed record Call(string Domain, string Service, string? Entity, object? Data);

    private List<Call> Calls() => HaMock.Invocations
        .Where(i => i.Method.Name == nameof(HaContextMockImpl.CallService))
        .Select(i => new Call((string)i.Arguments[0]!, (string)i.Arguments[1]!, ((ServiceTarget?)i.Arguments[2])?.EntityIds?.SingleOrDefault(), i.Arguments[3]))
        .ToList();

    private List<string?> Siren() => Calls()
        .Where(c => c.Entity == Entities.Select.SireneState.EntityId)
        .Select(c => ((SelectSelectOptionParameters)c.Data!).Option as string)
        .ToList();

    private List<string> StoredStates() => Calls()
        .Where(c => c.Entity == "input_select.alarm_state")
        .Select(c => (string)((InputSelectSelectOptionParameters)c.Data!).Option!)
        .ToList();

    private List<Call> LightCalls(string entity) => Calls().Where(c => c.Entity == entity && c.Domain == "light").ToList();

    private void Advance(TimeSpan time) => Scheduler.AdvanceBy(time.Ticks);

    private AlarmApp CreateApp(string state = "Disarmed", string dayNight = "Day")
    {
        ResetAllMocks();
        storedState = state;
        HaMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget?>(), It.IsAny<object?>()));
        HaMock.Object.TriggerStateChange(Entities.InputSelect.DayOrNight.EntityId, new EntityState { State = dayNight });
        SettingsProviderMock.Setup(x => x.Get(It.IsAny<NumberSetting>())).Returns<NumberSetting>(s => s.Default);
        SettingsProviderMock.Setup(x => x.Get(Settings.AlarmBeeps.Volume)).Returns(Settings.AlarmBeeps.Volume.Default);
        SettingsProviderMock.Setup(x => x.Presses(It.IsAny<ButtonSetting>())).Returns<ButtonSetting>(b => testPresses.Where(p => p == b).Select(_ => Unit.Default));
        SettingsProviderMock.Setup(x => x.Get(Settings.Alarm.State)).Returns(() => storedState);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Alarm.State)).Returns(alarmStateChanges);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStateEvents);
        NotifyMock.Setup(x => x.ActionPressed).Returns(actionPressed);
        NotifyMock.Setup(x => x.NotifyHouseAlarm(It.IsAny<string>()));
        NotifyMock.Setup(x => x.NotifyGsmAlarm());
        NotifyMock.Setup(x => x.NotifyAlarm(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()));
        AlarmImageCreatorMock.Setup(x => x.CreateAsync()).ReturnsAsync(Image);
        return Context.GetApp<AlarmApp>();
    }

    private void PressArm(HouseStateEnum state = HouseStateEnum.Sleeping) =>
        houseStateEvents.OnNext(new HouseStateEvent(state, new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.LongPress, DateTime.MinValue), ArmAlarm: true));

    /// <summary>Armed, with the calls so far cleared.</summary>
    private AlarmApp CreateArmed(string dayNight = "Day")
    {
        var app = CreateApp("Armed", dayNight);
        HaMock.Invocations.Clear();
        return app;
    }

    private void Set(NumberSetting setting, double value) => SettingsProviderMock.Setup(x => x.Get(setting)).Returns(value);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    public void Arming_AsManyBeepsAsTheSetting(int count, int expected)
    {
        // Arrange
        CreateApp();
        Set(Settings.AlarmBeeps.ArmingCount, count);

        // Act
        PressArm();
        Advance(TimeSpan.FromSeconds(30));

        // Assert - silent also means that the siren is not touched
        Assert.Equal(expected, Siren().Count(x => x == "light_voice"));
        Assert.Equal(expected, Siren().Count(x => x == "mute"));
    }

    [Fact]
    public void Triggering_MoreBeepsPerInterval()
    {
        // Arrange
        var app = CreateArmed();
        Set(Settings.AlarmBeeps.TriggeringCount, 2);

        // Act
        app.Trigger("Test sensor");
        Advance(TimeSpan.FromMilliseconds(999));

        // Assert - 300 ms on, 100 ms off, twice
        Assert.Equal(["light_voice", "mute", "light_voice", "mute"], Siren());
        Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(5, Siren().Count);
    }

    [Theory]
    [InlineData(10, 300, 2)]
    [InlineData(3, 2000, 1)]
    public void Triggering_BeepsThatDoNotFitInTheInterval_LeftOut(int count, int length, int expected)
    {
        // Arrange
        var app = CreateArmed();
        Set(Settings.AlarmBeeps.TriggeringCount, count);
        Set(Settings.AlarmBeeps.TriggeringLength, length);

        // Act
        app.Trigger("Test sensor");
        Advance(TimeSpan.FromMilliseconds(999));

        // Assert
        Assert.Equal(expected, Siren().Count(x => x == "light_voice"));
    }

    [Fact]
    public void Triggering_NoBeeps_TheRealAlarmStillFollows()
    {
        // Arrange
        var app = CreateArmed();
        Set(Settings.AlarmBeeps.TriggeringCount, 0);

        // Act
        app.Trigger("Test sensor");

        // Assert
        Advance(TimeSpan.FromSeconds(9));
        Assert.Empty(Siren());
        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(["light_voice"], Siren());
    }

    [Fact]
    public void NewBeepsWhileOneIsOn_TheSirenDoesNotStayOn()
    {
        // Arrange - armed at once, so it is triggered during the first beep of Arming
        var app = CreateApp();
        Set(Settings.Alarm.ArmedAfter, 0);
        Set(Settings.AlarmBeeps.TriggeringCount, 0);
        PressArm();
        Advance(TimeSpan.FromTicks(1));

        // Act
        app.Trigger("Test sensor");

        // Assert
        Assert.Equal(["light_voice", "mute"], Siren());
    }

    [Fact]
    public void BeepVolume_FromTheSetting_TheRealAlarmStaysHigh()
    {
        // Arrange
        var app = CreateArmed();
        SettingsProviderMock.Setup(x => x.Get(Settings.AlarmBeeps.Volume)).Returns("Middle");

        // Act
        app.Trigger("Test sensor");
        Advance(TimeSpan.FromSeconds(10));

        // Assert
        var volumes = Calls().Where(c => c.Entity == Entities.Select.SireneVolume.EntityId).Select(c => ((SelectSelectOptionParameters)c.Data!).Option as string).ToList();
        Assert.Equal(["MIDDLE", "HIGH"], volumes.Distinct());
        Assert.Equal("HIGH", volumes[^1]);
    }

    [Fact]
    public void TestButtons_PlayTheBeepsOfTheirAction()
    {
        // Arrange
        CreateApp();

        // Act and assert
        testPresses.OnNext(Settings.AlarmBeeps.DisarmingTest);
        Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(2, Siren().Count(x => x == "light_voice"));

        HaMock.Invocations.Clear();
        testPresses.OnNext(Settings.AlarmBeeps.ArmingTest);
        Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(3, Siren().Count(x => x == "light_voice"));

        // Triggering: three intervals, then silence
        HaMock.Invocations.Clear();
        testPresses.OnNext(Settings.AlarmBeeps.TriggeringTest);
        Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(["light_voice", "mute", "light_voice", "mute", "light_voice", "mute"], Siren());
        Assert.Empty(StoredStates());
        Assert.Empty(LightCalls(Entities.Light.Inkom.EntityId));
    }

    [Fact]
    public void TestButton_WhileTheAlarmIsOn_DoesNothing()
    {
        // Arrange
        CreateArmed();

        // Act
        testPresses.OnNext(Settings.AlarmBeeps.ArmingTest);
        testPresses.OnNext(Settings.AlarmBeeps.TriggeringTest);
        Advance(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Empty(Siren());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Arming_AsManyRedFlashesAsTheSetting(int flashes)
    {
        // Arrange
        CreateApp();
        Set(Settings.AlarmLights.RedFlashesAtArming, flashes);

        // Act
        PressArm();
        Advance(TimeSpan.FromSeconds(30));

        // Assert - each flash goes off again
        var calls = LightCalls(Entities.Light.Inkom.EntityId);
        Assert.Equal(flashes, calls.Count(c => c.Service == "turn_on"));
        Assert.Equal(flashes, calls.Count(c => c.Service == "turn_off"));
    }

    [Fact]
    public void ArmingByHand_NoRedFlashes_LightsAreNotTouched()
    {
        // Arrange
        CreateApp();
        Set(Settings.AlarmLights.RedFlashesAtArming, 0);

        // Act
        alarmStateChanges.OnNext("Arming");
        Advance(TimeSpan.FromSeconds(30));

        // Assert
        Assert.DoesNotContain(Calls(), c => c.Domain is "scene" or "light");
    }

    [Theory]
    [InlineData("Disarmed")]
    [InlineData("Armed")]
    public void Start_NoBeepsAndNoChange(string state)
    {
        // Act
        CreateApp(state);
        Advance(TimeSpan.FromMinutes(5));

        // Assert - no start-up beep any more, and the stored state is kept
        Assert.Empty(Calls());
    }

    [Fact]
    public void ArmButton_ThreeBeepsRedFlashThenArmed()
    {
        // Arrange
        CreateApp();

        // Act
        PressArm();

        // Assert - Arming stored, three beeps of 300 ms with 300 ms pause
        Assert.Equal(["Arming"], StoredStates());
        Assert.Equal(["light_voice"], Siren());
        Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(["light_voice", "mute"], Siren());
        Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(3, Siren().Count);
        Advance(TimeSpan.FromMilliseconds(900));
        Assert.Equal(["light_voice", "mute", "light_voice", "mute", "light_voice", "mute"], Siren());

        // The lights go red one second after the button (the house state turns them off first), at day brightness
        var on = Assert.Single(LightCalls(Entities.Light.Inkom.EntityId));
        Assert.Equal("turn_on", on.Service);
        var data = (LightTurnOnParameters)on.Data!;
        Assert.Equal(80, data.BrightnessPct);
        Assert.Equal([255, 0, 0], data.RgbColor!);
        Assert.Single(LightCalls(Entities.Light.Eetkamer.EntityId));

        // Off after the arm light time, no snapshot is used for a button
        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("turn_off", LightCalls(Entities.Light.Inkom.EntityId).Last().Service);
        Assert.DoesNotContain(Calls(), c => c.Domain == "scene");

        // Armed after the arm delay
        Advance(TimeSpan.FromSeconds(57));
        Assert.Equal(["Arming"], StoredStates());
        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(["Arming", "Armed"], StoredStates());
    }

    [Fact]
    public void ArmButton_AtNight_UsesNightBrightness()
    {
        // Arrange
        CreateApp(dayNight: "Night");

        // Act
        PressArm();
        Advance(AlarmApp.ButtonFlashDelay);

        // Assert
        Assert.Equal(10, ((LightTurnOnParameters)LightCalls(Entities.Light.Inkom.EntityId).Single().Data!).BrightnessPct);
    }

    [Fact]
    public void HouseStateWithoutArm_DoesNothing()
    {
        // Arrange
        CreateApp();

        // Act
        houseStateEvents.OnNext(new HouseStateEvent(HouseStateEnum.Away, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Double, DateTime.MinValue)));

        // Assert
        Assert.Empty(Calls());
    }

    [Fact]
    public void ArmingByHand_SavesAndRestoresTheLights()
    {
        // Arrange
        CreateApp();

        // Act - chosen in Home Assistant: the helper already holds it
        HaMock.Object.TriggerStateChange("input_select.alarm_state", new EntityState { State = "Arming" });
        alarmStateChanges.OnNext("Arming");

        // Assert - not written back, lights saved and red at once, restored after the arm light time
        Assert.Empty(StoredStates());
        Assert.Contains(Calls(), c => c.Domain == "scene" && c.Service == "create");
        Assert.Equal("turn_on", LightCalls(Entities.Light.Inkom.EntityId).Single().Service);
        Advance(TimeSpan.FromSeconds(1));
        Assert.Contains(Calls(), c => c.Domain == "scene" && c.Service == "turn_on" && c.Entity == $"scene.{AlarmApp.LightsSceneId}");
    }

    [Fact]
    public void EchoOfOwnWrite_IsIgnored()
    {
        // Arrange
        CreateApp();
        PressArm();
        HaMock.Invocations.Clear();

        // Act - Home Assistant reports the state the app wrote
        alarmStateChanges.OnNext("Arming");

        // Assert - no second arming
        Assert.Empty(Calls());
    }

    [Fact]
    public void DisarmDuringArming_CancelsArmed()
    {
        // Arrange
        CreateApp();
        PressArm();

        // Act
        alarmStateChanges.OnNext("Disarmed");
        Advance(TimeSpan.FromMinutes(2));

        // Assert
        Assert.DoesNotContain("Armed", StoredStates());
    }

    [Fact]
    public void Armed_Trigger_TriggeringThenTriggered()
    {
        // Arrange
        var app = CreateArmed();

        // Act
        app.Trigger("Test sensor");

        // Assert - Triggering: one beep per second, lights saved and red for half a second
        Assert.Equal(["Triggering"], StoredStates());
        Assert.Contains(Calls(), c => c.Domain == "scene" && c.Service == "create");
        Assert.Equal("turn_on", LightCalls(Entities.Light.Inkom.EntityId).Single().Service);
        Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal("turn_off", LightCalls(Entities.Light.Inkom.EntityId).Last().Service);
        Advance(TimeSpan.FromMilliseconds(9400));
        Assert.Equal(10, Siren().Count(s => s == "light_voice"));
        NotifyMock.Verify(x => x.NotifyGsmAlarm(), Times.Never);

        // Triggered after ten seconds: loud siren and all notifications
        Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(["Triggering", "Triggered"], StoredStates());
        Assert.Contains(Calls(), c => c.Entity == Entities.Select.SireneVolume.EntityId && Equals(((SelectSelectOptionParameters)c.Data!).Option, "HIGH"));
        Assert.Equal("light_voice", Siren().Last());
        NotifyMock.Verify(x => x.NotifyHouseAlarm("Alarm geactiveerd!"));
        NotifyMock.Verify(x => x.NotifyGsmAlarm());
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm gaat af!", It.Is<string>(m => m.StartsWith("Test sensor om ")), Image));

        // The lights keep flashing, the siren is not muted by the beeps any more
        var flashes = LightCalls(Entities.Light.Inkom.EntityId).Count;
        Advance(TimeSpan.FromSeconds(10));
        Assert.True(LightCalls(Entities.Light.Inkom.EntityId).Count >= flashes + 20);
        Assert.Equal("light_voice", Siren().Last());
    }

    [Fact]
    public void Triggered_DisarmButton_MutesRestoresAndUpdatesNotification()
    {
        // Arrange
        var app = CreateArmed();
        app.Trigger("Test sensor");
        Advance(TimeSpan.FromSeconds(10));
        HaMock.Invocations.Clear();

        // Act
        actionPressed.OnNext(NotifyActionEnum.AlarmDisarm);

        // Assert - muted, lights back as they were, two fast beeps
        Assert.Equal(["Disarmed"], StoredStates());
        Assert.Equal("mute", Siren().First());
        Assert.Contains(Calls(), c => c.Domain == "scene" && c.Service == "turn_on");
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm uitgezet", It.Is<string>(m => m.StartsWith("Test sensor, uitgezet om ")), Image));
        Advance(TimeSpan.FromMilliseconds(700));
        Assert.Equal(["mute", "light_voice", "mute", "light_voice", "mute"], Siren());

        // No more flashing
        var lights = LightCalls(Entities.Light.Inkom.EntityId).Count;
        Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(lights, LightCalls(Entities.Light.Inkom.EntityId).Count);
    }

    [Fact]
    public void DisarmBeeps_FasterThanArmBeeps()
    {
        // Arrange
        CreateApp("Armed");
        HaMock.Invocations.Clear();

        // Act
        alarmStateChanges.OnNext("Disarmed");

        // Assert - the second beep starts after 300 + 100 ms
        Advance(TimeSpan.FromMilliseconds(399));
        Assert.Equal(1, Siren().Count(s => s == "light_voice"));
        Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(2, Siren().Count(s => s == "light_voice"));
        NotifyMock.Verify(x => x.NotifyAlarm(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Theory]
    [InlineData("Disarmed")]
    [InlineData("Arming")]
    public void Trigger_NotArmed_DoesNothing(string state)
    {
        // Arrange
        var app = CreateApp(state);

        // Act
        app.Trigger("Test sensor");

        // Assert
        Assert.Empty(Calls());
    }

    [Fact]
    public void Restart_InArming_ArmedAfterDelayWithoutBeeps()
    {
        // Act
        CreateApp("Arming");

        // Assert
        Assert.Empty(Siren());
        Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(["Armed"], StoredStates());
        Assert.Empty(Siren());
    }

    [Fact]
    public void Restart_InTriggering_StartsTheCountAgain()
    {
        // Act
        CreateApp("Triggering");

        // Assert
        Assert.Contains("light_voice", Siren());
        Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(["Triggered"], StoredStates());
    }

    [Fact]
    public void Restart_InTriggered_FlashesWithoutNewNotifications()
    {
        // Act
        CreateApp("Triggered");
        Advance(TimeSpan.FromSeconds(2));

        // Assert
        Assert.NotEmpty(LightCalls(Entities.Light.Inkom.EntityId));
        Assert.Empty(Siren());
        NotifyMock.Verify(x => x.NotifyGsmAlarm(), Times.Never);
    }

    [Fact]
    public void TriggeredByHand_RealAlarm()
    {
        // Arrange
        CreateApp();

        // Act
        alarmStateChanges.OnNext("Triggered");

        // Assert
        NotifyMock.Verify(x => x.NotifyGsmAlarm());
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm gaat af!", It.IsAny<string>(), Image));
    }

    [Fact]
    public void Triggered_NoPicture_NotifiesWithoutImage()
    {
        // Arrange
        CreateApp();
        AlarmImageCreatorMock.Setup(x => x.CreateAsync()).ThrowsAsync(new InvalidOperationException("no frigate"));

        // Act
        alarmStateChanges.OnNext("Triggered");

        // Assert
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm gaat af!", It.IsAny<string>(), null));
    }

    [Fact]
    public void DisarmedWhileThePictureIsMade_NoTriggeredNotificationAfterwards()
    {
        // Arrange
        CreateApp();
        var picture = new TaskCompletionSource<string?>();
        AlarmImageCreatorMock.Setup(x => x.CreateAsync()).Returns(picture.Task);
        alarmStateChanges.OnNext("Triggered");

        // Act
        alarmStateChanges.OnNext("Disarmed");
        picture.SetResult(Image);

        // Assert
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm uitgezet", It.IsAny<string>(), It.IsAny<string?>()));
        NotifyMock.Verify(x => x.NotifyAlarm("Alarm gaat af!", It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }
}
