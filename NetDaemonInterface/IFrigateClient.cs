using System.Threading.Tasks;

namespace NetDaemonInterface
{
    public interface IFrigateClient
    {
        Task MarkReviewedAsync(string? id);
        Task MarkReviewedWithLoginAsync(string? id);
        Task SaveLatestImageAsync(string fileName);
        /// <summary>The latest picture of a Frigate camera (for example inkom), as JPEG bytes.</summary>
        Task<byte[]> GetLatestImageAsync(string camera);
    }
}
