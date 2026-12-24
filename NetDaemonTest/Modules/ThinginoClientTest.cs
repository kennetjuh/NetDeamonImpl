using Microsoft.Extensions.Logging;
using Microsoft.Reactive.Testing;
using Moq;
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
        public Exception? ThrowOnRun { get; set; }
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
            return new SshResult(0, "");
        }

        public int Rings => Commands.Count(x => x == Ring);
    }

    private readonly FakeSsh ssh = new();
    private readonly TestScheduler scheduler = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();
    private readonly Mock<ILogger<ThinginoClient>> logger = new();

    private ThinginoClient CreateClient() => new(ssh, logger.Object, scheduler);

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
}
