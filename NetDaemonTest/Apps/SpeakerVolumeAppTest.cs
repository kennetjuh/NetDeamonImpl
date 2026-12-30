using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Apps;

public class SpeakerVolumeAppTest : TestBase
{
    [Theory]
    [InlineData(70, 0.7)]
    [InlineData(35, 0.35)]
    public void SpeakerVolumeApp_SpeakersIdle10Seconds_VolumeOfTheSetting(double setting, double volume)
    {
        // Arrange
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Get(Settings.Speakers.VolumeAfterPlaying)).Returns(setting);
        HaMock.Setup(x => x.CallService("media_player", "volume_set",
            It.Is<ServiceTarget>(t => t.EntityIds!.Single() == Entities.MediaPlayer.Speakers.EntityId),
            It.Is<MediaPlayerVolumeSetParameters>(p => p.VolumeLevel == volume)));
        var sut = Context.GetApp<SpeakerVolumeApp>();

        // Act
        HaMock.TriggerStateChange(Entities.MediaPlayer.Speakers, "idle");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(9).Ticks);
        HaMock.Verify(x => x.CallService("media_player", "volume_set", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);

        // Assert
        HaMock.Verify(x => x.CallService("media_player", "volume_set", It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Once);
    }

    [Fact]
    public void SpeakerVolumeApp_SpeakersPlaying_VolumeUnchanged()
    {
        // Arrange - strict mock: any service call fails the test
        ResetAllMocks();
        var sut = Context.GetApp<SpeakerVolumeApp>();

        // Act
        HaMock.TriggerStateChange(Entities.MediaPlayer.Speakers, "playing");
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(30).Ticks);

        // Assert
        HaMock.Verify(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()), Times.Never);
    }
}
