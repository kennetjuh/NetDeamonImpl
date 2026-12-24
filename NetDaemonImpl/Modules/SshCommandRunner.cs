using Microsoft.Extensions.Options;
using NetDaemonInterface.Models;
using Renci.SshNet;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace NetDaemonImpl.Modules
{
    public record SshResult(int ExitStatus, string Error);

    /// <summary>
    /// Runs shell commands over SSH. Separate from ThinginoClient so the commands can be tested without a camera.
    /// </summary>
    public interface ISshCommandRunner
    {
        /// <summary>Opens the connection to the host, if it is not open yet.</summary>
        void Connect(string host);

        /// <summary>Runs a command. Throws when the connection fails.</summary>
        SshResult Run(string host, string command);

        /// <summary>Closes the connection, so the next command reconnects.</summary>
        void Reset(string host);
    }

    /// <summary>
    /// Keeps one SSH connection per host open and reconnects when it was lost.
    /// </summary>
    /// <remarks>
    /// Excluded from code coverage: a thin layer around SSH.NET without own logic, it can only run against a real camera.
    /// The commands are built and tested in ThinginoClient.
    /// </remarks>
    [ExcludeFromCodeCoverage]
    public class SshCommandRunner : ISshCommandRunner, IDisposable
    {
        private readonly ThinginoSettings _settings;
        private readonly ILogger<SshCommandRunner> _logger;
        private readonly ConcurrentDictionary<string, SshClient> _connections = new();
        // One lock per host: connecting to an offline camera must not delay the others, for example the doorbell
        private readonly ConcurrentDictionary<string, object> _locks = new();

        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(60);
        private bool _disposed;

        public SshCommandRunner(IOptions<ThinginoSettings> options, ILogger<SshCommandRunner> logger)
        {
            _settings = options?.Value ?? new ThinginoSettings();
            _logger = logger;
        }

        public void Connect(string host)
        {
            GetOrCreateConnection(host);
        }

        public SshResult Run(string host, string command)
        {
            using var sshCommand = GetOrCreateConnection(host).CreateCommand(command);
            // Without a timeout a camera that hangs would block forever
            sshCommand.CommandTimeout = CommandTimeout;
            sshCommand.Execute();
            return new SshResult(sshCommand.ExitStatus ?? -1, sshCommand.Error);
        }

        public void Reset(string host)
        {
            lock (_locks.GetOrAdd(host, _ => new object()))
            {
                if (_connections.TryRemove(host, out var client))
                {
                    try { client.Dispose(); } catch { /* best effort */ }
                }
            }
        }

        private SshClient GetOrCreateConnection(string host)
        {
            lock (_locks.GetOrAdd(host, _ => new object()))
            {
                if (_connections.TryGetValue(host, out var existing) && existing.IsConnected)
                {
                    return existing;
                }

                existing?.Dispose();
                var client = new SshClient(host, _settings.Username ?? "root", _settings.Password ?? string.Empty);
                client.ConnectionInfo.Timeout = ConnectTimeout;
                client.KeepAliveInterval = TimeSpan.FromSeconds(30);
                client.Connect();
                _connections[host] = client;
                _logger.LogInformation("SSH connection established to {Host}", host);
                return client;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            foreach (var kvp in _connections)
            {
                try { kvp.Value.Dispose(); } catch { /* best effort */ }
            }
            _connections.Clear();
        }
    }
}
