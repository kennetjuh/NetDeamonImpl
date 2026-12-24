using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Apps;

public class CameraActionsAppTest : TestBase
{
    private const string Idle = "Idle";
    private const string Running = "Running";
    private const string Success = "Success";
    private const string Failed = "Failed";

    internal override void ResetAllMocks()
    {
        base.ResetAllMocks();
        HaMock.Setup(x => x.CallService("input_select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()));
    }

    private static InputSelectEntity Select(HaContextMock ha, string name) => new(ha.Object, $"input_select.camera_{name}");

    private void VerifyStatus(InputSelectEntity status, string option, Times times) =>
        HaMock.Verify(x => x.CallService("input_select", "select_option",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == status.EntityId),
            It.Is<InputSelectSelectOptionParameters>(p => (p.Option as string) == option)), times);

    private void VerifyNoStatus() =>
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);

    [Theory]
    [InlineData("woonkamer", "192.168.1.50")]
    [InlineData("garagerechts", "192.168.1.51")]
    [InlineData("veranda", "192.168.1.52")]
    [InlineData("tuin", "192.168.1.53")]
    [InlineData("garagelinks", "192.168.1.54")]
    [InlineData("inkom", "192.168.1.55")]
    [InlineData("voordeur", "192.168.1.56")]
    public void Button_RunsTheActionOnThatCamera(string camera, string host)
    {
        // Arrange - strict mock: any other host or action throws
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.ResetDayNightAsync(host)).ReturnsAsync(true);
        ThinginoClientMock.Setup(x => x.RebootAsync(host)).ReturnsAsync(false);
        var dayNight = Select(HaMock, $"{camera}_day_night_reset");
        var reboot = Select(HaMock, $"{camera}_reboot");
        HaMock.TriggerStateChange(dayNight, Idle);
        HaMock.TriggerStateChange(reboot, Idle);
        using var app = Context.GetApp<CameraActionsApp>();

        // Act + Assert - each button only starts its own action, and gets its own result
        HaMock.TriggerStateChange(dayNight, Running);
        ThinginoClientMock.Verify(x => x.ResetDayNightAsync(host), Times.Once);
        ThinginoClientMock.Verify(x => x.RebootAsync(It.IsAny<string>()), Times.Never);
        VerifyStatus(dayNight, Success, Times.Once());

        HaMock.TriggerStateChange(reboot, Running);
        ThinginoClientMock.Verify(x => x.RebootAsync(host), Times.Once);
        VerifyStatus(reboot, Failed, Times.Once());
    }

    [Fact]
    public void Button_ResultOnlyAfterTheActionIsFinished()
    {
        // Arrange
        ResetAllMocks();
        var result = new TaskCompletionSource<bool>();
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).Returns(result.Task);
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Failed);
        using var app = Context.GetApp<CameraActionsApp>();

        // Act
        HaMock.TriggerStateChange(status, Running);

        // Assert
        VerifyNoStatus();
        result.SetResult(true);
        VerifyStatus(status, Success, Times.Once());
    }

    [Fact]
    public void Button_ActionThrows_Failed()
    {
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("error"));
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Success);
        using var app = Context.GetApp<CameraActionsApp>();

        HaMock.TriggerStateChange(status, Running);

        VerifyStatus(status, Failed, Times.Once());
    }

    [Theory]
    [InlineData("unavailable", Running)] // Home Assistant restored the status after a restart
    [InlineData("unknown", Running)]
    [InlineData(null, Running)]
    [InlineData(Idle, Success)]
    [InlineData(Failed, Idle)]
    public void OtherChanges_DoNotRunAnAction(string? from, string to)
    {
        // Arrange - strict mock: an action would throw and set Failed
        ResetAllMocks();
        var status = Entities.InputSelect.CameraTuinReboot;
        if (from != null) HaMock.TriggerStateChange(status, from);
        using var app = Context.GetApp<CameraActionsApp>();

        HaMock.TriggerStateChange(status, to);

        VerifyNoStatus();
        ThinginoClientMock.Verify(x => x.RebootAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Start_InterruptedAction_FailedWithoutRunningAgain()
    {
        ResetAllMocks();
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Running);

        using var app = Context.GetApp<CameraActionsApp>();

        VerifyStatus(status, Failed, Times.Once());
        ThinginoClientMock.Verify(x => x.RebootAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Dispose_ButtonsNoLongerWork()
    {
        ResetAllMocks();
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Idle);
        Context.GetApp<CameraActionsApp>().Dispose();

        HaMock.TriggerStateChange(status, Running);

        VerifyNoStatus();
        ThinginoClientMock.Verify(x => x.RebootAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void UnloadedDuringTheAction_DoesNotSetAResult()
    {
        // Arrange
        ResetAllMocks();
        var result = new TaskCompletionSource<bool>();
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).Returns(result.Task);
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Idle);
        var app = Context.GetApp<CameraActionsApp>();
        HaMock.TriggerStateChange(status, Running);

        // Act
        app.Dispose();
        result.SetResult(true);

        // Assert
        VerifyNoStatus();
    }

    [Fact]
    public void ResultCannotBeSet_NextPressStillWorks()
    {
        // Arrange
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).ReturnsAsync(true);
        HaMock.Setup(x => x.CallService("input_select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Throws(new InvalidOperationException("connection lost"));
        var status = Entities.InputSelect.CameraTuinReboot;
        HaMock.TriggerStateChange(status, Idle);
        using var app = Context.GetApp<CameraActionsApp>();

        // Act - must not throw
        HaMock.TriggerStateChange(status, Running);
        HaMock.TriggerStateChange(status, Failed);
        HaMock.TriggerStateChange(status, Running);

        // Assert
        ThinginoClientMock.Verify(x => x.RebootAsync(It.IsAny<string>()), Times.Exactly(2));
    }

    private static readonly string[] Hosts = Enumerable.Range(50, 7).Select(x => $"192.168.1.{x}").ToArray();

    /// <summary>All buttons get this status; every camera answers with success, except Tuin.</summary>
    private InputSelectEntity ArrangeRefresh(string status, Func<Task<bool>> tuin)
    {
        ResetAllMocks();
        ThinginoClientMock.Setup(x => x.RefreshDayNightAsync(It.IsAny<string>())).ReturnsAsync(true);
        ThinginoClientMock.Setup(x => x.RefreshDayNightAsync("192.168.1.53")).Returns(tuin);
        var tuinStatus = Entities.InputSelect.CameraTuinDayNightReset;
        HaMock.TriggerStateChange(tuinStatus, status);
        return tuinStatus;
    }

    [Fact]
    public void Refresh_AllCamerasEvery15Minutes()
    {
        // Arrange - the scheduler starts at 12:00
        ArrangeRefresh(Idle, () => Task.FromResult(true));
        using var app = Context.GetApp<CameraActionsApp>();

        // Act + Assert
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(14).Ticks);
        ThinginoClientMock.Verify(x => x.RefreshDayNightAsync(It.IsAny<string>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(2).Ticks);
        foreach (var host in Hosts) ThinginoClientMock.Verify(x => x.RefreshDayNightAsync(host), Times.Once);
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(15).Ticks);
        foreach (var host in Hosts) ThinginoClientMock.Verify(x => x.RefreshDayNightAsync(host), Times.Exactly(2));
        VerifyNoStatus();
    }

    [Theory]
    [InlineData(Idle, true, null)]
    [InlineData(Success, true, null)]
    [InlineData(Failed, true, Success)]
    [InlineData(Idle, false, Failed)]
    [InlineData(Success, false, Failed)]
    [InlineData(Failed, false, null)]
    public void Refresh_ShowsOnlyAChange(string before, bool result, string? expected)
    {
        var status = ArrangeRefresh(before, () => Task.FromResult(result));
        using var app = Context.GetApp<CameraActionsApp>();

        Scheduler.AdvanceBy(TimeSpan.FromMinutes(16).Ticks);

        if (expected == null) VerifyNoStatus();
        else VerifyStatus(status, expected, Times.Once());
    }

    [Fact]
    public void Refresh_Throws_FailedAndTheOthersContinue()
    {
        var status = ArrangeRefresh(Idle, () => throw new InvalidOperationException("error"));
        using var app = Context.GetApp<CameraActionsApp>();

        Scheduler.AdvanceBy(TimeSpan.FromMinutes(16).Ticks);

        VerifyStatus(status, Failed, Times.Once());
        ThinginoClientMock.Verify(x => x.RefreshDayNightAsync("192.168.1.56"), Times.Once);
    }

    [Theory]
    [InlineData("day_night_reset")]
    [InlineData("reboot")]
    public void Refresh_ButtonBusy_SkipsOnlyThatCamera(string button)
    {
        // Arrange
        ArrangeRefresh(Idle, () => Task.FromResult(false));
        var pending = new TaskCompletionSource<bool>();
        ThinginoClientMock.Setup(x => x.ResetDayNightAsync(It.IsAny<string>())).Returns(pending.Task);
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).Returns(pending.Task);
        var pressed = Select(HaMock, $"tuin_{button}");
        HaMock.TriggerStateChange(pressed, Idle);
        using var app = Context.GetApp<CameraActionsApp>();
        HaMock.TriggerStateChange(pressed, Running);

        // Act
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(16).Ticks);

        // Assert
        ThinginoClientMock.Verify(x => x.RefreshDayNightAsync("192.168.1.53"), Times.Never);
        ThinginoClientMock.Verify(x => x.RefreshDayNightAsync("192.168.1.52"), Times.Once);
        VerifyNoStatus();
    }

    [Theory]
    [InlineData("day_night_reset")]
    [InlineData("reboot")]
    public void Refresh_ButtonPressedMeanwhile_LeavesTheResultToTheButton(string button)
    {
        // Arrange
        var refresh = new TaskCompletionSource<bool>();
        ArrangeRefresh(Idle, () => refresh.Task);
        var pending = new TaskCompletionSource<bool>();
        ThinginoClientMock.Setup(x => x.ResetDayNightAsync(It.IsAny<string>())).Returns(pending.Task);
        ThinginoClientMock.Setup(x => x.RebootAsync(It.IsAny<string>())).Returns(pending.Task);
        var pressed = Select(HaMock, $"tuin_{button}");
        HaMock.TriggerStateChange(pressed, Idle);
        using var app = Context.GetApp<CameraActionsApp>();
        Scheduler.AdvanceBy(TimeSpan.FromMinutes(16).Ticks);

        // Act
        HaMock.TriggerStateChange(pressed, Running);
        refresh.SetResult(false);

        // Assert
        VerifyNoStatus();
    }
}
