using System;
using System.Threading.Tasks;

namespace NetDaemonInterface
{
    public interface IThinginoClient : IDisposable
    {
        void Connect(string host);
        void SetPrivacyMode(string host, bool enabled);
        void SetLight(string host, bool enabled);
        void Tell(string host, string message);        
        void Deurbel(string host);
        void StopAndReset(string host);
        Task AnswerDeurbelAsync(string host);

        /// <summary>
        /// Switches the camera to day, night, day (2 seconds each) and back to auto.
        /// Returns false when the camera did not accept every step. Never throws.
        /// </summary>
        Task<bool> ResetDayNightAsync(string host);

        /// <summary>
        /// Puts the lens filter, colour and IR light again in the position of the current mode, without changing the mode.
        /// Repairs a filter that got stuck at a switch. Does nothing when the camera is not on auto.
        /// Returns false when the camera is offline or its state does not match the mode afterwards. Never throws.
        /// </summary>
        Task<bool> RefreshDayNightAsync(string host);

        /// <summary>
        /// Reboots the camera and waits until it is back.
        /// Returns false when the reboot command failed or the camera did not come back in time. Never throws.
        /// </summary>
        Task<bool> RebootAsync(string host);
    }
}
