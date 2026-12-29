using Microsoft.Extensions.Options;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using NetDaemonInterface.Observable;
using System.Threading;

namespace NetDaemonImpl.apps
{
    /// <summary>The doorbell: rings the camera at the front door and sends a notification with a new picture.</summary>
    [NetDaemonApp]
    public class DoorbellApp : MyNetDaemonBaseApp
    {
        private DateTime lastNotification;

        public DoorbellApp(IHaContext haContext, IScheduler scheduler, ILogger<DoorbellApp> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IDayNightEvents dayNightEvents, IHouseStateEvents houseStateEvents,
        IFrigateClient frigateClient, IThinginoClient thinginoClient, INotify notify, IOptions<ThinginoSettings> options)
            : base(haContext, scheduler, logger, settingsProvider)
        {
            lastNotification = DateTime.MinValue;
            var deurbel = _entities.Light.Deurbel;
            var settings = options?.Value ?? new ThinginoSettings();

            deurbel.StateChanges()
                .Where(e => e.New?.State?.ToString() == "on")
                .Subscribe(async e =>
                {
                    // Turn the doorbell light off again after a short delay, without blocking the event thread
                    _scheduler.Schedule(TimeSpan.FromMilliseconds(500), () => deurbel.TurnOff());

                    var now = _scheduler.Now.UtcDateTime;
                    if (now - lastNotification < TimeSpan.FromSeconds(1))
                    {
                        return;
                    }
                    lastNotification = now;

                    thinginoClient.Deurbel(settings?.Voordeur!);
                    var image = "/local/deurbel.png";
                    try
                    {
                        // Wait for the new image, otherwise the notification shows the previous one
                        await frigateClient.SaveLatestImageAsync("deurbel.png");
                    }
                    catch (Exception ex)
                    {
                        // Without a new image, send no image: the old file would show a previous visitor
                        logger.LogError(ex, "Error saving the latest doorbell image, notifying without image");
                        image = string.Empty;
                    }
                    if (_settingsProvider.Get(Settings.PhoneNotifications.Doorbell))
                    {
                        notify.NotifyGsmKenDeurbel(image);
                    }
                });

            thinginoClient.Connect(settings.Voordeur!);
            thinginoClient.StopAndReset(settings.Voordeur!);
        }
    }
}
