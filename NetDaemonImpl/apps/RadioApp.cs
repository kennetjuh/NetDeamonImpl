using NetDaemon.HassModel.Entities;
using NetDaemonInterface;

namespace NetDaemonImpl.apps;

/// <summary>
/// The radio on the speakers of Woonkamer and Keuken. The Radio button (script.radio) sets the volume and sends the event
/// radio_play: this app then plays the station of the dropdown. Another station chosen while a speaker plays starts at once,
/// with the same volume; while they are silent the choice is only kept for the next time.
/// </summary>
[NetDaemonApp]
public class RadioApp : MyNetDaemonBaseApp
{
    /// <summary>Event sent by script.radio in Home Assistant.</summary>
    public const string PlayEvent = "radio_play";

    public RadioApp(IHaContext haContext, IScheduler scheduler, ILogger<RadioApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        SubscribeToShared(_haContext.Events.Where(x => x.EventType == PlayEvent), _ => Play(_settingsProvider.Get(Settings.Radio.Station)));
        SubscribeToSetting(Settings.Radio.Station, name =>
        {
            if (IsPlaying(_entities.MediaPlayer.Woonkamer) || IsPlaying(_entities.MediaPlayer.Keuken))
            {
                Play(name);
            }
        });
    }

    private static bool IsPlaying(MediaPlayerEntity player) => player.State is "playing" or "buffering";

    private void Play(string name)
    {
        var station = RadioStations.Find(name);
        _logger.LogInformation("Radio: {Station}", station.Name);
        _entities.MediaPlayer.Speakers.PlayRadio(station);
    }
}
