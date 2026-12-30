using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Text.Json;

namespace NetDaemonImpl.apps;

/// <summary>
/// Messages of the 3D printer H3C on the phone of Ken: finished, paused, failed, and errors or a lost connection during a print.
/// It only reads the sensors (integration BamBuddy, duration and weight from Bambu Lab) and never sends anything to the printer.
/// Outside a print nothing is reported, so the printer can be turned off.
/// </summary>
[NetDaemonApp]
public class PrinterApp : MyNetDaemonBaseApp
{
    private record PrinterError(string Code, string Text);

    /// <summary>The errors of a failed print can come just after the status.</summary>
    private static readonly TimeSpan FailedDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SameErrorAgain = TimeSpan.FromHours(1);

    /// <summary>
    /// Known and harmless, they come back at almost every print: the filament buffer of AMS A, AMS HT A or AMS HT B is not
    /// connected yet (remove these when it is), and the USB drive is slow.
    /// </summary>
    private static readonly HashSet<string> IgnoredErrors = ["0700_4000_0002_0001", "1800_4000_0002_0001", "1801_4000_0002_0001", "0500_0300_0002_0056"];

    private static readonly Dictionary<string, string> PauseReasons = new()
    {
        ["paused_ams_offline"] = "Geen verbinding met de AMS",
        ["paused_bed_temperature"] = "Probleem met de temperatuur van het bed",
        ["paused_by_gcode"] = "Pauze uit het printbestand",
        ["m400_pause"] = "Pauze uit het printbestand",
        ["paused_by_user"] = "Met de hand gepauzeerd",
        ["paused_chamber_temperature"] = "Probleem met de temperatuur van de kamer",
        ["paused_cutter"] = "Probleem met het mesje",
        ["paused_filament_runout"] = "Het filament is op",
        ["paused_first_layer"] = "Probleem met de eerste laag",
        ["paused_front_cover"] = "De voorkant van de printkop is los",
        ["paused_hotend_fan"] = "Probleem met de ventilator van de hotend",
        ["paused_nozzle_clog"] = "De nozzle is verstopt",
        ["paused_nozzle_clumping"] = "Er zit filament rond de nozzle",
        ["paused_nozzle_temperature"] = "Probleem met de temperatuur van de nozzle",
        ["paused_step_loss"] = "De printkop is van zijn plaats geraakt",
    };

    private readonly INotify notify;
    private readonly SensorEntity status;
    private readonly SensorEntity errors;
    private readonly SerialDisposable pausing = new();
    private readonly SerialDisposable failing = new();
    private readonly SerialDisposable offline = new();
    /// <summary>The errors that are there now, each with the timer of its message.</summary>
    private readonly Dictionary<string, IDisposable> currentErrors = [];
    private readonly Dictionary<string, DateTimeOffset> reportedErrors = [];

    private bool printing;
    private bool paused;
    private bool pauseReported;
    private bool errorReported;
    private bool disconnected;
    private bool offlineReported;

    public PrinterApp(IHaContext haContext, IScheduler scheduler, ILogger<PrinterApp> logger, ISettingsProvider settingsProvider, INotify notify)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;
        status = _entities.Sensor.H3cH3c00x00a000000000000PrintStatus;
        errors = _entities.Sensor.H3cH3c00x00a000000000000HmsErrors;
        _disposables.Add(pausing);
        _disposables.Add(failing);
        _disposables.Add(offline);

        // What was there before a restart is already reported
        paused = pauseReported = status.State == "paused";
        printing = paused || status.State is "preparing" or "slicing" or "printing";
        errorReported = Errors().Count > 0;
        foreach (var error in printing ? Errors() : [])
        {
            currentErrors[error.Code] = Disposable.Empty;
        }

        SubscribeToShared(status.StateChanges(), x => HandleStatus(x.New?.State));
        // Also when only the list changes and not the number of errors
        SubscribeToShared(errors.StateAllChanges(), _ => HandleErrors());
    }

    /// <summary>No sound at night.</summary>
    private NotifyPriorityEnum Priority =>
        Helper.GetHouseState(_entities) == HouseStateEnum.Sleeping ? NotifyPriorityEnum.low : NotifyPriorityEnum.high;

    private TimeSpan ErrorDelay => TimeSpan.FromSeconds(_settingsProvider.Get(Settings.Printer.ReportErrorsAfter));

    private void HandleStatus(string? state)
    {
        // Unavailable is BamBuddy or Bambuddy itself; the print can still go on
        if (state is null or "offline" or "unavailable" or "unknown")
        {
            Disconnected();
            return;
        }
        Connected();
        if (state == "paused")
        {
            Paused();
            return;
        }
        Resumed();
        switch (state)
        {
            case "preparing" or "slicing" or "printing":
                printing = true;
                HandleErrors();
                break;
            case "finished" when printing:
                Ended();
                ReportFinished();
                break;
            // Idle: stopped, and the printer was already ready for the next one
            case "failed" or "idle" when printing:
                var name = PrintName();
                Ended();
                failing.Disposable = _scheduler.Schedule(FailedDelay, () => ReportFailed(name));
                break;
        }
    }

    private void Disconnected()
    {
        if (!printing || disconnected)
        {
            return;
        }
        disconnected = true;
        offline.Disposable = _scheduler.Schedule(TimeSpan.FromMinutes(_settingsProvider.Get(Settings.Printer.ReportOfflineAfter)), () =>
        {
            offlineReported = true;
            _logger.LogWarning("Printer: no connection during a print");
            notify.NotifyGsmKen("H3C", "Geen verbinding tijdens de print", Priority, NotifyTagEnum.PrinterOffline);
        });
    }

    private void Connected()
    {
        disconnected = false;
        offline.Disposable = null;
        if (offlineReported)
        {
            offlineReported = false;
            notify.Clear(NotifyTagEnum.PrinterOffline);
        }
    }

    private void Paused()
    {
        printing = true;
        if (paused)
        {
            return;
        }
        paused = true;
        pausing.Disposable = _scheduler.Schedule(ErrorDelay, () =>
        {
            pauseReported = true;
            var reason = PauseReasons.GetValueOrDefault(_entities.Sensor.H3cH3c00x00a000000000000PrintStage.State ?? "");
            string[] lines = [PrintName(), .. reason is null ? [] : new[] { reason }, .. ReportedNow()];
            notify.NotifyGsmKen("H3C wacht op jou", Text(lines), Priority, NotifyTagEnum.Printer);
        });
    }

    private void Resumed()
    {
        paused = false;
        pausing.Disposable = null;
        if (pauseReported)
        {
            pauseReported = false;
            notify.Clear(NotifyTagEnum.Printer);
        }
    }

    private void Ended()
    {
        printing = false;
        ForgetErrors(currentErrors.Keys.ToList());
    }

    private void ReportFinished()
    {
        if (!_settingsProvider.Get(Settings.Printer.ReportFinished))
        {
            return;
        }
        List<string> result = [PrintName()];
        if (_entities.Sensor.H3c00x00a000000000000PrintElapsedTime.State is > 0 and { } hours)
        {
            var minutes = (int)Math.Round(hours * 60);
            result.Add(minutes < 60 ? $"{minutes} min" : $"{minutes / 60} u {minutes % 60} min");
        }
        if (_entities.Sensor.H3c00x00a000000000000PrintWeight.State is > 0 and { } weight)
        {
            result.Add($"{weight:0} g");
        }
        var due = List(_entities.Sensor.H3cH3c00x00a000000000000Maintenance, "tasks")
            .Where(x => x.TryGetProperty("due", out var isDue) && isDue.ValueKind == JsonValueKind.True)
            .Select(x => String(x, "name").Replace("(H3C)", "", StringComparison.Ordinal).Trim())
            .ToList();
        notify.NotifyGsmKen("H3C is klaar",
            Text(string.Join(", ", result.Where(x => x.Length > 0)), due.Count == 0 ? "" : $"Onderhoud nodig: {string.Join(", ", due)}"),
            NotifyPriorityEnum.low, NotifyTagEnum.Printer);
    }

    private void ReportFailed(string name)
    {
        var reasons = ReportedNow();
        _logger.LogWarning("Printer: print failed or stopped");
        // The printer gives the same status when a print is stopped by hand
        notify.NotifyGsmKen("H3C is gestopt", Text([name, .. reasons.Count == 0 ? ["Mislukt of met de hand gestopt"] : reasons]),
            Priority, NotifyTagEnum.Printer);
    }

    private void HandleErrors()
    {
        // No connection does not mean that the errors are solved
        if (errors.State is null or "unavailable" or "unknown")
        {
            return;
        }
        var now = Errors();
        ForgetErrors(currentErrors.Keys.Except(now.Select(x => x.Code)).ToList());
        if (now.Count == 0 && errorReported)
        {
            errorReported = false;
            notify.Clear(NotifyTagEnum.PrinterError);
        }
        if (!printing)
        {
            return;
        }
        foreach (var error in now.Where(x => !currentErrors.ContainsKey(x.Code)))
        {
            currentErrors[error.Code] = _scheduler.Schedule(ErrorDelay, () => ReportError(error));
        }
    }

    private void ForgetErrors(List<string> codes)
    {
        foreach (var code in codes)
        {
            currentErrors[code].Dispose();
            currentErrors.Remove(code);
        }
    }

    private void ReportError(PrinterError error)
    {
        // The message of the pause names it. The same error can come and go
        if ((paused && !pauseReported) || (reportedErrors.TryGetValue(error.Code, out var last) && _scheduler.Now - last < SameErrorAgain))
        {
            return;
        }
        reportedErrors[error.Code] = _scheduler.Now;
        errorReported = true;
        _logger.LogWarning("Printer: error {Code}", error.Code);
        notify.NotifyGsmKen("H3C", error.Text, Priority, NotifyTagEnum.PrinterError);
    }

    /// <summary>The errors for the message of a pause or a failed print, so they need no message of their own.</summary>
    private List<string> ReportedNow()
    {
        var now = Errors();
        foreach (var error in now)
        {
            reportedErrors[error.Code] = _scheduler.Now;
        }
        return now.Select(x => x.Text).ToList();
    }

    private List<PrinterError> Errors() => List(errors, "errors")
        .Select(x => (Code: String(x, "code"), Description: String(x, "description")))
        .Where(x => x.Code.Length > 0 && !IgnoredErrors.Contains(x.Code))
        .DistinctBy(x => x.Code)
        .Select(x => new PrinterError(x.Code, x.Description.Length > 0 ? x.Description : $"Fout {x.Code}"))
        .ToList();

    /// <summary>The file name without its separators.</summary>
    private string PrintName() => _entities.Sensor.H3cH3c00x00a000000000000CurrentPrint.State is { } name and not ("unavailable" or "unknown")
        ? string.Join(' ', name.Split(['+', '_', ' '], StringSplitOptions.RemoveEmptyEntries))
        : "";

    private static string Text(params string[] lines) => string.Join("\n", lines.Where(x => x.Length > 0));

    private static List<JsonElement> List(SensorEntity entity, string attribute) =>
        entity.EntityState?.AttributesJson is { ValueKind: JsonValueKind.Object } json
        && json.TryGetProperty(attribute, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).ToList()
            : [];

    private static string String(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
}
