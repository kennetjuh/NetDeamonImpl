using Microsoft.Extensions.Logging;
using Microsoft.Reactive.Testing;
using Moq;
using NetDaemonImpl.Extensions;
using NetDaemonImpl.Modules;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Modules;

public class ThinginoClientTest
{
    private const string Host = "camera";
    private const string RingDownload = "[ -f /tmp/ring.opus ] || curl --output-dir /tmp --output ring.opus \"http://192.168.1.3:8123/local/ring.opus\"";
    private const string Ring = "play /tmp/ring.opus";
    private const string LightOn = "light white 1";
    private const string LightOff = "light white 0";

    /// <summary>Records the SSH commands.</summary>
    private class FakeSsh : ISshCommandRunner
    {
        public int ExitStatus { get; set; }
        public Exception? ThrowOnRun { get; set; }
        /// <summary>Exit status per command, for tests where only one command fails.</summary>
        public Func<string, int>? ExitStatusFor { get; set; }
        /// <summary>Exception per command, null for none.</summary>
        public Func<string, Exception?>? ThrowFor { get; set; }
        public List<string> Resets { get; } = new();
        public List<string> Connects { get; } = new();
        public List<string> Commands { get; } = new();

        public void Connect(string host) => Connects.Add(host);

        public void Reset(string host) => Resets.Add(host);

        public SshResult Run(string host, string command)
        {
            Assert.Equal(Host, host);
            if (ThrowOnRun != null) throw ThrowOnRun;
            Commands.Add(command);
            if (ThrowFor?.Invoke(command) is { } exception) throw exception;
            return new SshResult(ExitStatusFor?.Invoke(command) ?? ExitStatus, "");
        }

        public int Rings => Commands.Count(x => x == Ring);
    }

    private readonly FakeSsh ssh = new();
    private readonly TestScheduler scheduler = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();
    private readonly Mock<ILogger<ThinginoClient>> logger = new();

    private ThinginoClient CreateClient() => new(ssh, logger.Object, scheduler, scheduler);

    [Theory]
    [InlineData("hello", "'hello'")]
    [InlineData("it's me", "'it'\\''s me'")]
    [InlineData("", "''")]
    [InlineData("a; rm -rf /", "'a; rm -rf /'")]
    public void QuoteForShell_QuotesText(string text, string expected)
    {
        Assert.Equal(expected, ThinginoClient.QuoteForShell(text));
    }

    [Fact]
    public void Tell_SendsQuotedText()
    {
        CreateClient().Tell(Host, "it's me");

        Assert.Equal(["tell 'it'\\''s me'"], ssh.Commands);
    }

    [Theory]
    [InlineData(true, "prudyntctl json '{\"privacy\":{\"enabled\":true}}'")]
    [InlineData(false, "prudyntctl json '{\"privacy\":{\"enabled\":false}}'")]
    public void SetPrivacyMode_SendsCommand(bool enabled, string expected)
    {
        CreateClient().SetPrivacyMode(Host, enabled);

        Assert.Equal([expected], ssh.Commands);
    }

    [Fact]
    public void Connect_OpensConnection()
    {
        CreateClient().Connect(Host);

        Assert.Equal([Host], ssh.Connects);
    }

    [Fact]
    public void Command_ConnectionFails_ResetsConnectionAndLogs()
    {
        // Arrange
        ssh.ThrowOnRun = new InvalidOperationException("connection lost");
        var sut = CreateClient();

        // Act - must not throw
        sut.SetLight(Host, true);

        // Assert - next command reconnects
        Assert.Equal([Host], ssh.Resets);
        logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public void Deurbel_RunsOnScheduler_NotOnCallerThread()
    {
        // Arrange
        using var sut = CreateClient();

        // Act
        sut.Deurbel(Host);

        // Assert - nothing sent until the scheduler runs
        Assert.Empty(ssh.Commands);
        scheduler.AdvanceBy(1);
        Assert.Equal([RingDownload, LightOn, Ring], ssh.Commands);
    }

    [Fact]
    public void Deurbel_RingsEvery4SecondsFor30SecondsThenLightOff()
    {
        // Arrange
        using var sut = CreateClient();

        // Act
        sut.Deurbel(Host);
        scheduler.AdvanceBy(1);

        // Every 4 seconds a ring: 8 in total (0, 4, ... 28 s)
        for (var ring = 2; ring <= 8; ring++)
        {
            scheduler.AdvanceBy(TimeSpan.FromSeconds(4).Ticks - 1);
            Assert.Equal(ring - 1, ssh.Rings);
            scheduler.AdvanceBy(1);
            Assert.Equal(ring, ssh.Rings);
        }
        Assert.DoesNotContain(LightOff, ssh.Commands);

        // Then, at 32 s, the light goes off and nothing more happens
        scheduler.AdvanceBy(TimeSpan.FromSeconds(4).Ticks);
        Assert.Equal(LightOff, ssh.Commands.Last());
        scheduler.AdvanceBy(TimeSpan.FromSeconds(60).Ticks);
        Assert.Equal(8, ssh.Rings);
        Assert.Equal(LightOff, ssh.Commands.Last());
    }

    [Fact]
    public void Deurbel_SecondRing_RestartsSequence()
    {
        // Arrange
        using var sut = CreateClient();
        sut.Deurbel(Host);
        // The TestScheduler runs "now" one tick later
        scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks + 1);
        Assert.Equal(6, ssh.Rings);

        // Act - ring again at 20 s
        sut.Deurbel(Host);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(32).Ticks + 1);

        // Assert - 6 rings of the first sequence, 8 of the second, then the light goes off
        Assert.Equal(14, ssh.Rings);
        Assert.Equal(LightOff, ssh.Commands.Last());
        Assert.Equal(1, ssh.Commands.Count(x => x == LightOff));
    }

    [Fact]
    public async Task AnswerDeurbel_StopsRingingPlaysAnsweredAndLightOffAfter2Seconds()
    {
        // Arrange
        using var sut = CreateClient();
        sut.Deurbel(Host);
        scheduler.AdvanceBy(1);

        // Act
        var answer = sut.AnswerDeurbelAsync(Host);

        // Assert - answered sound right away, light still on
        Assert.Contains("play /tmp/ringanswered.opus", ssh.Commands);
        Assert.DoesNotContain(LightOff, ssh.Commands);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks - 1);
        Assert.False(answer.IsCompleted);

        scheduler.AdvanceBy(1);
        await answer;
        Assert.Equal(LightOff, ssh.Commands.Last());

        // The ringing has stopped
        scheduler.AdvanceBy(TimeSpan.FromSeconds(8).Ticks);
        Assert.Equal(1, ssh.Rings);
    }

    [Fact]
    public void StopAndReset_StopsRingingAndLightOff()
    {
        // Arrange
        using var sut = CreateClient();
        sut.Deurbel(Host);
        scheduler.AdvanceBy(1);

        // Act
        sut.StopAndReset(Host);

        // Assert
        Assert.Equal(LightOff, ssh.Commands.Last());
        scheduler.AdvanceBy(TimeSpan.FromSeconds(8).Ticks);
        Assert.Equal(1, ssh.Rings);
    }

    [Fact]
    public void Dispose_StopsRinging()
    {
        // Arrange
        var sut = CreateClient();
        sut.Deurbel(Host);
        scheduler.AdvanceBy(1);

        // Act
        sut.Dispose();
        scheduler.AdvanceBy(TimeSpan.FromSeconds(60).Ticks);

        // Assert
        Assert.Equal(1, ssh.Rings);
        Assert.DoesNotContain(LightOff, ssh.Commands);
    }

    [Fact]
    public void AnswerDeurbel_DownloadsTheAnsweredSoundFirst()
    {
        // Arrange
        using var sut = CreateClient();

        // Act
        _ = sut.AnswerDeurbelAsync(Host);

        // Assert
        Assert.Equal(["[ -f /tmp/ringanswered.opus ] || curl --output-dir /tmp --output ringanswered.opus \"http://192.168.1.3:8123/local/ringanswered.opus\"",
            "play /tmp/ringanswered.opus"], ssh.Commands);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Command_ExitCode_WarnsOnlyWhenNotZero(int exitStatus, int warnings)
    {
        // Arrange
        ssh.ExitStatus = exitStatus;

        // Act
        CreateClient().SetLight(Host, true);

        // Assert
        logger.Verify(x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Exactly(warnings));
        Assert.Empty(ssh.Resets);
    }

    private const string Day = "prudyntctl json '{\"daynight\":{\"enabled\":false,\"force_mode\":\"day\"}}' | grep -qF '\"force_mode\":\"day\"'";
    private const string Night = "prudyntctl json '{\"daynight\":{\"enabled\":false,\"force_mode\":\"night\"}}' | grep -qF '\"force_mode\":\"night\"'";
    private const string Auto = "prudyntctl json '{\"daynight\":{\"enabled\":true}}' | grep -qF '\"daynight\":{\"enabled\":true'";
    private const string Reboot = "(sleep 1; reboot) </dev/null >/dev/null 2>&1 &";

    [Fact]
    public async Task ResetDayNight_DayNightDayAuto_2SecondsApart()
    {
        // Act - nothing on the caller thread
        var reset = CreateClient().ResetDayNightAsync(Host);
        Assert.Empty(ssh.Commands);

        // Assert
        scheduler.AdvanceBy(1);
        Assert.Equal([Day], ssh.Commands);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks - 1);
        Assert.Equal([Day], ssh.Commands);
        scheduler.AdvanceBy(1);
        Assert.Equal([Day, Night], ssh.Commands);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);
        Assert.Equal([Day, Night, Day], ssh.Commands);
        Assert.False(reset.IsCompleted);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);
        Assert.Equal([Day, Night, Day, Auto], ssh.Commands);
        Assert.True(await reset);
    }

    [Theory]
    [InlineData(Day)]
    [InlineData(Night)]
    [InlineData(Auto)]
    public async Task ResetDayNight_StepFails_ReturnsFalseAndStillEndsOnAuto(string failing)
    {
        ssh.ExitStatusFor = command => command == failing ? 1 : 0;

        var reset = CreateClient().ResetDayNightAsync(Host);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(10).Ticks);

        Assert.False(await reset);
        Assert.Equal(Auto, ssh.Commands.Last());
    }

    [Fact]
    public async Task ResetDayNight_CameraOffline_ReturnsFalse()
    {
        ssh.ThrowOnRun = new InvalidOperationException("offline");

        var reset = CreateClient().ResetDayNightAsync(Host);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(10).Ticks);

        Assert.False(await reset);
    }

    [Fact]
    public async Task Reboot_WaitsUntilTheCameraIsBack()
    {
        // Arrange - offline until 50 seconds after the reboot
        var start = scheduler.Now;
        ssh.ThrowFor = command => command != Reboot && scheduler.Now - start < TimeSpan.FromSeconds(50)
            ? new InvalidOperationException("offline") : null;

        // Act
        var reboot = CreateClient().RebootAsync(Host);
        Assert.Empty(ssh.Commands);
        scheduler.AdvanceBy(1);

        // Assert - the old connection is closed, the first check is after 30 seconds
        Assert.Equal([Reboot], ssh.Commands);
        Assert.Equal([Host], ssh.Resets);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(29).Ticks);
        Assert.Single(ssh.Commands);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(20).Ticks);
        Assert.False(reboot.IsCompleted);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);
        Assert.True(await reboot);
        Assert.Equal([Reboot, Uptime(30), Uptime(40), Uptime(50)], ssh.Commands);
    }

    [Theory]
    [InlineData(true)] // stays offline
    [InlineData(false)] // answers, but its uptime shows that it did not reboot
    public async Task Reboot_NotBackWithin3Minutes_ReturnsFalse(bool offline)
    {
        ssh.ThrowFor = command => offline && command != Reboot ? new InvalidOperationException("offline") : null;
        ssh.ExitStatusFor = command => command == Reboot ? 0 : 1;

        var reboot = CreateClient().RebootAsync(Host);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(179).Ticks);
        Assert.False(reboot.IsCompleted);
        scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);

        Assert.False(await reboot);
        logger.Verify(x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task Reboot_CommandFails_ReturnsFalseAtOnce()
    {
        ssh.ExitStatus = 1;

        var reboot = CreateClient().RebootAsync(Host);
        scheduler.AdvanceBy(1);

        Assert.False(await reboot);
        Assert.Equal([Reboot], ssh.Commands);
    }

    private static string Uptime(int seconds) => $"[ \"$(cut -d. -f1 /proc/uptime)\" -lt {seconds} ]";

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task RefreshDayNight_ResultOfTheCommand(int exitStatus, bool expected)
    {
        ssh.ExitStatus = exitStatus;

        var refresh = CreateClient().RefreshDayNightAsync(Host);
        Assert.Empty(ssh.Commands);
        scheduler.AdvanceBy(1);

        Assert.Equal(expected, await refresh);
        Assert.Equal([ThinginoClient.RefreshCommand], ssh.Commands);
    }

    /// <summary>Runs the command in a real shell with fake camera tools, which log each switch.</summary>
    [Theory]
    [InlineData("true", "night", "001", 0, "night 100000")]
    [InlineData("true", "day", "110", 0, "day 100000")]
    [InlineData("true", "night", "101", 1, "night 100000")] // filter still in day position
    [InlineData("true", "day", "010", 1, "day 100000")]
    [InlineData("true", "", "110", 1, " 100000")] // mode unknown
    [InlineData("false", "night", "110", 0, "")] // not on auto: change nothing
    [InlineData("error", "night", "001", 1, "")] // no valid answer
    public void RefreshCommand_InShell(string auto, string mode, string state, int exitStatus, string switched)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Needs a shell");
        var script = $$$$"""
            prudyntctl() { echo '{"daynight":{"enabled":{{{{auto}}}},"controls":{"color":true}}}'; }
            daynight() { if [ "$1" = read ]; then echo '{{{{mode}}}}'; else echo "$1 $IRCUT_PULSE_US" >&3; fi; }
            ircut() { printf '{{{{state[0]}}}}'; }
            color() { printf '{{{{state[1]}}}}'; }
            light() { [ "$1 $2" = 'ir850 read' ] && printf '{{{{state[2]}}}}'; }
            sleep() { :; }
            exec 3>&2
            {{{{ThinginoClient.RefreshCommand}}}}
            """.Replace("\r\n", "\n");
        var start = new System.Diagnostics.ProcessStartInfo("sh", ["-c", script]) { RedirectStandardError = true };

        using var process = System.Diagnostics.Process.Start(start)!;
        var log = process.StandardError.ReadToEnd().TrimEnd('\n');
        process.WaitForExit();

        Assert.Equal(switched, log);
        Assert.Equal(exitStatus, process.ExitCode);
    }

    [Fact]
    public async Task CameraActions_RunOnlyOnTheCameraScheduler()
    {
        // Arrange
        var camera = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();
        ssh.ExitStatusFor = _ => 0;
        var client = new ThinginoClient(ssh, logger.Object, scheduler, camera);

        // Act
        Task<bool>[] actions = [client.RefreshDayNightAsync(Host), client.ResetDayNightAsync(Host), client.RebootAsync(Host)];
        scheduler.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);

        // Assert - nothing on the shared scheduler
        Assert.Empty(ssh.Commands);
        camera.AdvanceBy(TimeSpan.FromMinutes(5).Ticks);
        var results = await Task.WhenAll(actions);
        Assert.All(results, Assert.True);
    }

    [Fact]
    public async Task CameraActions_RealScheduler_DoNotRunOnTheThreadPool()
    {
        // Arrange - as in program.cs
        var onThreadPool = new System.Collections.Concurrent.ConcurrentBag<bool>();
        ssh.ExitStatusFor = _ => { onThreadPool.Add(System.Threading.Thread.CurrentThread.IsThreadPoolThread); return 0; };
        var client = new ThinginoClient(ssh, logger.Object, scheduler,
            SharedScheduler.Create(System.Reactive.Concurrency.NewThreadScheduler.Default, logger.Object));

        // Act
        await client.RefreshDayNightAsync(Host).WaitAsync(TimeSpan.FromSeconds(30), Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([false], onThreadPool);
    }
}
