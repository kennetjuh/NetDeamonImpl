using Microsoft.Extensions.DependencyInjection;
using NetDaemonInterface;
using SkiaSharp;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NetDaemonImpl.Modules
{
    /// <inheritdoc cref="IAlarmImageCreator"/>
    public class AlarmImageCreator : IAlarmImageCreator
    {
        /// <summary>The Frigate cameras on the picture, from left to right.</summary>
        public static readonly IReadOnlyList<string> Cameras = ["woonkamer", "inkom"];

        /// <summary>Height of the picture; each camera image is scaled to it.</summary>
        public const int Height = 540;
        private const int Gap = 8;
        private const string ImageName = "alarm.jpg";

        private readonly IFrigateClient frigateClient;
        private readonly IScheduler scheduler;
        private readonly ILogger<AlarmImageCreator> logger;
        private readonly string path;

        public AlarmImageCreator(IFrigateClient frigateClient, [FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler, ILogger<AlarmImageCreator> logger)
            : this(frigateClient, scheduler, logger, GetRootPath())
        {
        }

        /// <summary>Constructor for tests: the folder for the picture can be replaced.</summary>
        public AlarmImageCreator(IFrigateClient frigateClient, IScheduler scheduler, ILogger<AlarmImageCreator> logger, string folder)
        {
            this.frigateClient = frigateClient;
            this.scheduler = scheduler;
            this.logger = logger;
            path = Path.Combine(folder, ImageName);
        }

        private static string GetRootPath()
        {
            var destfolder = Path.GetFullPath("../www");
            return Directory.Exists(destfolder) ? destfolder : Path.GetFullPath(@".\");
        }

        public async Task<string?> CreateAsync()
        {
            var images = new List<byte[]>();
            foreach (var camera in Cameras)
            {
                try
                {
                    images.Add(await frigateClient.GetLatestImageAsync(camera).ConfigureAwait(false));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "No latest image of camera {Camera} for the alarm notification", camera);
                }
            }

            var picture = Combine(images);
            if (picture == null)
            {
                return null;
            }
            await File.WriteAllBytesAsync(path, picture).ConfigureAwait(false);
            return $"/local/{ImageName}?t={scheduler.Now.ToUnixTimeSeconds()}";
        }

        private static SKBitmap? Decode(byte[] bytes)
        {
            using var codec = SKCodec.Create(new MemoryStream(bytes));
            return codec == null ? null : SKBitmap.Decode(codec);
        }

        /// <summary>Puts the images side by side, each scaled to <see cref="Height"/>, as one JPEG. Images that cannot be decoded are left out.</summary>
        public static byte[]? Combine(IEnumerable<byte[]> images)
        {
            var bitmaps = images.Select(Decode).OfType<SKBitmap>().Where(b => b.Height > 0).ToList();
            try
            {
                if (bitmaps.Count == 0)
                {
                    return null;
                }
                var widths = bitmaps.Select(b => (int)Math.Round(b.Width * (double)Height / b.Height)).ToList();
                var info = new SKImageInfo(widths.Sum() + Gap * (bitmaps.Count - 1), Height);
                using var surface = SKSurface.Create(info);
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.Black);
                var x = 0;
                for (var i = 0; i < bitmaps.Count; i++)
                {
                    using var image = SKImage.FromBitmap(bitmaps[i]);
                    canvas.DrawImage(image, new SKRect(x, 0, x + widths[i], Height), new SKSamplingOptions(SKFilterMode.Linear));
                    x += widths[i] + Gap;
                }
                using var snapshot = surface.Snapshot();
                using var data = snapshot.Encode(SKEncodedImageFormat.Jpeg, 85);
                return data.ToArray();
            }
            finally
            {
                bitmaps.ForEach(b => b.Dispose());
            }
        }
    }
}
