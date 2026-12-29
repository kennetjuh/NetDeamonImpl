using NetDaemonInterface;

namespace NetDaemonImpl.apps;

/// <summary>Sets the volume of the speakers back when they have been idle for 10 seconds (Settings.Speakers.VolumeAfterPlaying).</summary>
[NetDaemonApp]
public class SpeakerVolumeApp : MyNetDaemonBaseApp
{
    public SpeakerVolumeApp(IHaContext haContext, IScheduler scheduler, ILogger<SpeakerVolumeApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        _entities.MediaPlayer.Speakers.StateChanges()
                .WhenStateIsFor(x => x?.State == "idle", TimeSpan.FromSeconds(10), scheduler)
            .Subscribe(x =>
             {
                 if (x.New?.State == "idle")
                 {
                     _entities.MediaPlayer.Speakers.VolumeSet(_settingsProvider.Get(Settings.Speakers.VolumeAfterPlaying) / 100);
                 }
             });
    }
}
