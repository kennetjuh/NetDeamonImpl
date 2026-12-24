using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using System.Reactive.Disposables;
using System.Threading.Tasks;

namespace NetDaemonImpl.Modules
{
    public class ThinginoClient : IThinginoClient, IDisposable
    {
        private readonly ISshCommandRunner _ssh;
        private readonly ILogger<ThinginoClient> _logger;
        private readonly IScheduler _scheduler;
        private readonly IScheduler _cameraScheduler;
        private readonly SerialDisposable _ringing = new();

        // Ring is ~4 sec; keep replaying for up to 30 seconds or until stopped
        private static readonly TimeSpan RingInterval = TimeSpan.FromSeconds(4);
        private const int RingCount = 8;

        private static readonly TimeSpan DayNightStep = TimeSpan.FromSeconds(2);

        // The camera itself gives the lens filter a pulse of 10 ms, too short for a filter that sticks.
        // Not on auto (set by hand, or a reset is running): change nothing.
        // The mode can switch during the command: then the state belongs to the new mode, so do not check it.
        // The states are filter, colour and IR light: 110 by day, 001 at night.
        public const string RefreshCommand =
            "a=$(prudyntctl json '{\"daynight\":{\"enabled\":null}}'); " +
            "case \"$a\" in *'\"daynight\":{\"enabled\":false'*) exit 0;; *'\"daynight\":{\"enabled\":true'*) ;; *) exit 1;; esac; " +
            "m=$(daynight read); " +
            "IRCUT_PULSE_US=100000 daynight \"$m\" >/dev/null 2>&1; " +
            "sleep 1; " +
            "[ \"$(daynight read)\" = \"$m\" ] || exit 0; " +
            "case \"$m\" in day) e=110;; night) e=001;; *) exit 1;; esac; " +
            "[ \"$(ircut read)$(color read)$(light ir850 read)\" = \"$e\" ]";

        private static readonly TimeSpan RebootFirstCheck = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan RebootCheckInterval = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RebootTimeout = TimeSpan.FromMinutes(3);

        public ThinginoClient(ISshCommandRunner ssh, ILogger<ThinginoClient> logger, [FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler,
            [FromKeyedServices(SharedScheduler.CameraKey)] IScheduler cameraScheduler)
        {
            _ssh = ssh;
            _logger = logger;
            _scheduler = scheduler;
            _cameraScheduler = cameraScheduler;
        }

        public void Deurbel(string host)
        {
            // Runs on the scheduler, so the SSH commands do not block the caller.
            // A new ring, AnswerDeurbelAsync or StopAndReset replaces this sequence.
            _ringing.Disposable = _scheduler.Schedule(0, TimeSpan.Zero, (int ring, Action<int, TimeSpan> next) =>
            {
                try
                {
                    if (ring == 0)
                    {
                        EnsureRingExists(host);
                        SetLight(host, true);
                    }

                    if (ring < RingCount)
                    {
                        PlayRingSound(host);
                        next(ring + 1, RingInterval);
                    }
                    else
                    {
                        SetLight(host, false);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error while ringing the doorbell on {Host}", host);
                }
            });
        }

        public void SetPrivacyMode(string host, bool enabled)
        {
            var enabledValue = enabled ? "true" : "false";
            RunCommand(host, $"prudyntctl json '{{\"privacy\":{{\"enabled\":{enabledValue}}}}}'");
        }

        public void SetLight(string host, bool enabled)
        {
            var value = enabled ? "1" : "0";
            RunCommand(host, $"light white {value}");
        }

        public void Tell(string host, string message)
        {
            RunCommand(host, $"tell {QuoteForShell(message)}");
        }

        /// <summary>
        /// Puts text between single quotes for the shell, so a quote in the text cannot break the command.
        /// </summary>
        public static string QuoteForShell(string text)
        {
            return "'" + text.Replace("'", "'\\''") + "'";
        }

        private void EnsureRingExists(string host)
        {
            RunCommand(host, "[ -f /tmp/ring.opus ] || curl --output-dir /tmp --output ring.opus \"http://192.168.1.3:8123/local/ring.opus\"");
        }

        private void EnsureRingAnsweredExists(string host)
        {
            RunCommand(host, "[ -f /tmp/ringanswered.opus ] || curl --output-dir /tmp --output ringanswered.opus \"http://192.168.1.3:8123/local/ringanswered.opus\"");
        }

        private void PlayRingSound(string host)
        {
            RunCommand(host, "play /tmp/ring.opus");
        }

        private void PlayRingAnsweredSound(string host)
        {
            RunCommand(host, "play /tmp/ringanswered.opus");
        }

        public async Task AnswerDeurbelAsync(string host)
        {
            _ringing.Disposable = Disposable.Empty;
            EnsureRingAnsweredExists(host);
            PlayRingAnsweredSound(host);
            await Observable.Timer(TimeSpan.FromSeconds(2), _scheduler);
            SetLight(host, false);
        }

        public async Task<bool> ResetDayNightAsync(string host)
        {
            // Continue on a camera thread, so the SSH commands do not block other apps
            await Observable.Timer(TimeSpan.Zero, _cameraScheduler);

            var success = true;
            foreach (var mode in new[] { "day", "night", "day" })
            {
                success &= RunPrudynt(host, $"{{\"daynight\":{{\"enabled\":false,\"force_mode\":\"{mode}\"}}}}", $"\"force_mode\":\"{mode}\"");
                await Observable.Timer(DayNightStep, _cameraScheduler);
            }

            // Also after a failed step: never leave the camera in a fixed mode
            success &= RunPrudynt(host, "{\"daynight\":{\"enabled\":true}}", "\"daynight\":{\"enabled\":true");
            return success;
        }

        /// <summary>
        /// Sends JSON to the streamer. prudyntctl also exits with 0 on an error, so check that the answer holds the new value.
        /// </summary>
        private bool RunPrudynt(string host, string json, string expectedAnswer)
        {
            return RunCommand(host, $"prudyntctl json '{json}' | grep -qF '{expectedAnswer}'");
        }

        public async Task<bool> RefreshDayNightAsync(string host)
        {
            // Continue on a camera thread, so the SSH command does not block other apps
            await Observable.Timer(TimeSpan.Zero, _cameraScheduler);
            return RunCommand(host, RefreshCommand);
        }

        public async Task<bool> RebootAsync(string host)
        {
            // Continue on a camera thread, so the SSH commands do not block other apps
            await Observable.Timer(TimeSpan.Zero, _cameraScheduler);

            var start = _cameraScheduler.Now;
            // In the background, so the command returns before the connection is lost
            if (!RunCommand(host, "(sleep 1; reboot) </dev/null >/dev/null 2>&1 &"))
            {
                return false;
            }
            _ssh.Reset(host);

            await Observable.Timer(RebootFirstCheck, _cameraScheduler);
            while (!HasRebootedSince(host, start))
            {
                if (_cameraScheduler.Now - start >= RebootTimeout)
                {
                    _logger.LogError("Camera {Host} did not come back after a reboot", host);
                    return false;
                }
                await Observable.Timer(RebootCheckInterval, _cameraScheduler);
            }
            return true;
        }

        /// <summary>True when the camera answers and runs shorter than the time since the reboot command.</summary>
        private bool HasRebootedSince(string host, DateTimeOffset start)
        {
            var seconds = (int)(_cameraScheduler.Now - start).TotalSeconds;
            try
            {
                return _ssh.Run(host, $"[ \"$(cut -d. -f1 /proc/uptime)\" -lt {seconds} ]").ExitStatus == 0;
            }
            catch (Exception ex)
            {
                // Expected while the camera is starting
                _ssh.Reset(host);
                _logger.LogDebug(ex, "Camera {Host} is not back yet", host);
                return false;
            }
        }

        /// <summary>Runs a command and logs a failure. Returns true when it succeeded.</summary>
        private bool RunCommand(string host, string command)
        {
            try
            {
                var result = _ssh.Run(host, command);
                if (result.ExitStatus != 0)
                {
                    _logger.LogWarning("SSH command '{Command}' on {Host} failed with exit code {ExitCode}: {Error}", command, host, result.ExitStatus, result.Error);
                }
                return result.ExitStatus == 0;
            }
            catch (Exception ex)
            {
                // Connection may have gone stale; reset so next call reconnects
                _ssh.Reset(host);
                _logger.LogError(ex, "SSH command '{Command}' on {Host} threw an exception", command, host);
                return false;
            }
        }

        public void Connect(string host)
        {
            _ssh.Connect(host);
        }

        public void Dispose()
        {
            _ringing.Dispose();
        }

        public void StopAndReset(string host)
        {
            _ringing.Disposable = Disposable.Empty;
            SetLight(host, false);
        }
    }
}
