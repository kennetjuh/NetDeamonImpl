using System.Threading.Tasks;

namespace NetDaemonInterface
{
    /// <summary>The picture in the alarm notification: the latest Frigate images of the cameras, side by side.</summary>
    public interface IAlarmImageCreator
    {
        /// <summary>
        /// Saves a new picture and returns its path for the notification (/local/...).
        /// A camera that fails is left out; null when no camera gave an image.
        /// </summary>
        Task<string?> CreateAsync();
    }
}
