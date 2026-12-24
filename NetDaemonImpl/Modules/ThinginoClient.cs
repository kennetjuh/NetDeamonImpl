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
        private readonly SerialDisposable _ringing = new();

        // Ring is ~4 sec; keep replaying for up to 30 seconds or until stopped
        private static readonly TimeSpan RingInterval = TimeSpan.FromSeconds(4);
        private const int RingCount = 8;

        public ThinginoClient(ISshCommandRunner ssh, ILogger<ThinginoClient> logger, [FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler)
        {
            _ssh = ssh;
            _logger = logger;
            _scheduler = scheduler;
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

        private void RunCommand(string host, string command)
        {
            try
            {
                var result = _ssh.Run(host, command);
                if (result.ExitStatus != 0)
                {
                    _logger.LogWarning("SSH command '{Command}' on {Host} failed with exit code {ExitCode}: {Error}", command, host, result.ExitStatus, result.Error);
                }
            }
            catch (Exception ex)
            {
                // Connection may have gone stale; reset so next call reconnects
                _ssh.Reset(host);
                _logger.LogError(ex, "SSH command '{Command}' on {Host} threw an exception", command, host);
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
