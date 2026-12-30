using NetDaemon.Extensions.Scheduler;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NetDaemonImpl.apps;

/// <summary>
/// The camera buttons on the dashboard (dashboard-homecontrol/camera).
/// Each button is a dropdown helper that also shows the result: the dashboard sets it to Running,
/// this app runs the action on the camera and sets Success or Failed. The dashboard shows Failed in red.
/// Every 15 minutes the app also puts the day/night position of each camera again, because a lens filter can get stuck at a switch.
/// </summary>
[NetDaemonApp]
public class CameraControlApp : MyNetDaemonBaseApp
{
    public const string Idle = "Idle";
    public const string Running = "Running";
    public const string Success = "Success";
    public const string Failed = "Failed";

    public CameraControlApp(IHaContext haContext, IScheduler scheduler, ILogger<CameraControlApp> logger, ISettingsProvider settingsProvider,
        IThinginoClient thinginoClient)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        var selects = _entities.InputSelect;
        var cameras = new List<(string Host, InputSelectEntity DayNightReset, InputSelectEntity Reboot)>
        {
            ("192.168.1.50", selects.CameraWoonkamerDayNightReset, selects.CameraWoonkamerReboot),
            ("192.168.1.51", selects.CameraGaragerechtsDayNightReset, selects.CameraGaragerechtsReboot),
            ("192.168.1.52", selects.CameraVerandaDayNightReset, selects.CameraVerandaReboot),
            ("192.168.1.53", selects.CameraTuinDayNightReset, selects.CameraTuinReboot),
            ("192.168.1.54", selects.CameraGaragelinksDayNightReset, selects.CameraGaragelinksReboot),
            ("192.168.1.55", selects.CameraInkomDayNightReset, selects.CameraInkomReboot),
            ("192.168.1.56", selects.CameraVoordeurDayNightReset, selects.CameraVoordeurReboot),
        };

        foreach (var camera in cameras)
        {
            RunOnRequest(camera.DayNightReset, () => thinginoClient.ResetDayNightAsync(camera.Host));
            RunOnRequest(camera.Reboot, () => thinginoClient.RebootAsync(camera.Host));
        }

        _scheduler.ScheduleCron("*/15 * * * *", () =>
        {
            foreach (var camera in cameras)
            {
                _ = RefreshAsync(camera.DayNightReset, camera.Reboot, () => thinginoClient.RefreshDayNightAsync(camera.Host));
            }
        });
    }

    /// <summary>Shows only a change on the button: Failed when the refresh fails, Success when it works again.</summary>
    private async Task RefreshAsync(InputSelectEntity status, InputSelectEntity reboot, Func<Task<bool>> refresh)
    {
        // A button is busy with this camera
        if (status.State == Running || reboot.State == Running)
        {
            return;
        }

        bool success;
        try
        {
            success = await refresh();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Refresh of {Status} failed", status.EntityId);
            success = false;
        }

        // Pressed during the refresh: the button sets its own result
        var busy = status.State == Running || reboot.State == Running;
        if (!busy && success == (status.State == Failed))
        {
            SetResult(status, success);
        }
    }

    private void RunOnRequest(InputSelectEntity status, Func<Task<bool>> action)
    {
        // Still running at start: a restart interrupted the action, so the result is unknown
        if (status.State == Running)
        {
            _logger.LogWarning("{Status} was interrupted by a restart", status.EntityId);
            status.SelectOption(Failed);
        }

        _disposables.Add(status.StateChanges()
            // Only from a known status: when Home Assistant restores Running after a restart, nobody pressed the button
            .Where(x => x.New?.State == Running && x.Old?.State is (Idle or Success or Failed))
            .Subscribe(async _ => SetResult(status, await RunAsync(status, action))));
    }

    private async Task<bool> RunAsync(InputSelectEntity status, Func<Task<bool>> action)
    {
        try
        {
            _logger.LogInformation("{Status} started", status.EntityId);
            return await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Status} failed", status.EntityId);
            return false;
        }
    }

    /// <summary>Never throws: an exception here would stop the whole program, because nothing awaits the action.</summary>
    private void SetResult(InputSelectEntity status, bool success)
    {
        // Unloaded during the action, for example because the connection was lost: the new instance sets Failed at start
        if (_disposables.IsDisposed)
        {
            return;
        }

        try
        {
            _logger.LogInformation("{Status} finished, success: {Success}", status.EntityId, success);
            status.SelectOption(success ? Success : Failed);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not set the result of {Status}", status.EntityId);
        }
    }
}
