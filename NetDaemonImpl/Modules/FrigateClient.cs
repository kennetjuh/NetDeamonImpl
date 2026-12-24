using Microsoft.Extensions.Options;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace NetDaemonImpl.Modules
{
    public class FrigateClient : IFrigateClient
    {
        private readonly FrigateSettings _settings;
        private readonly HttpClient httpClient;
        private readonly HttpClient insecureClient;
        private readonly string imageFolder;

        // One shared client per kind, instead of a new HttpClient per call (that can run out of sockets)
        private static readonly HttpClient sharedClient = new();

        // Frigate on the local login port uses a self-signed certificate.
        // Cookies are off: the session cookie is passed per request.
        private static readonly HttpClient sharedInsecureClient = new(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            UseCookies = false
        });

        public FrigateClient(IOptions<FrigateSettings> options)
            : this(options, sharedClient, sharedInsecureClient, GetRootPath())
        {
        }

        /// <summary>
        /// Constructor for tests: the HTTP clients and the folder for images can be replaced.
        /// </summary>
        public FrigateClient(IOptions<FrigateSettings> options, HttpClient httpClient, HttpClient insecureClient, string imageFolder)
        {
            _settings = options?.Value ?? new FrigateSettings();
            this.httpClient = httpClient;
            this.insecureClient = insecureClient;
            this.imageFolder = imageFolder;
        }

        private static string GetRootPath()
        {
            var destfolder = Path.GetFullPath("../www");
            if (!Directory.Exists(destfolder))
            {
                destfolder = Path.GetFullPath(@".\");
            }
            return destfolder;
        }


        public async Task MarkReviewedAsync(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            var url = _settings.Api?.BaseUrl?.TrimEnd('/') ?? _settings.Local?.BaseUrl?.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(url)) return;
            var full = $"{url}/api/reviews/viewed";
            var body = new { ids = new[] { id } };
            var json = JsonSerializer.Serialize(body);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await httpClient.PostAsync(full, content).ConfigureAwait(false);
        }

        public async Task SaveLatestImageAsync(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return;
            var imageBytes = await GetLatestAsync("voordeur", "png").ConfigureAwait(false);
            var destPath = Path.Combine(imageFolder, fileName);
            await File.WriteAllBytesAsync(destPath, imageBytes).ConfigureAwait(false);
        }

        public Task<byte[]> GetLatestImageAsync(string camera) => GetLatestAsync(camera, "jpg");

        private Task<byte[]> GetLatestAsync(string camera, string extension)
        {
            var loginBase = _settings.Local?.BaseUrl?.TrimEnd('/');
            // Without a URL there is no new image: throw, so the caller logs an error and does not send an old image
            if (string.IsNullOrWhiteSpace(loginBase)) throw new InvalidOperationException("Frigate Local BaseUrl is not configured");
            return httpClient.GetByteArrayAsync($"{loginBase}/api/{camera}/latest.{extension}");
        }

        public async Task MarkReviewedWithLoginAsync(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            var loginBase = _settings.LocalLogin?.BaseUrl?.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(loginBase)) return;

            var loginUrl = loginBase + "/api/login";
            var loginBody = new { user = _settings?.LocalLogin?.Username, password = _settings?.LocalLogin?.Password };
            var loginJson = JsonSerializer.Serialize(loginBody);
            using var loginContent = new StringContent(loginJson, Encoding.UTF8, "application/json");

            using var loginReq = new HttpRequestMessage(HttpMethod.Post, loginUrl) { Content = loginContent };
            using var loginResp = await insecureClient.SendAsync(loginReq).ConfigureAwait(false);
            if (!loginResp.IsSuccessStatusCode) return;

            string? cookieHeader = null;
            if (loginResp.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                cookieHeader = string.Join("; ", cookies.Select(c => c.Split(';', 2)[0]));
            }

            var reviewUrl = loginBase + "/api/reviews/viewed";
            var reviewBody = new { ids = new[] { id } };
            var reviewJson = JsonSerializer.Serialize(reviewBody);
            using var reviewContent = new StringContent(reviewJson, Encoding.UTF8, "application/json");
            using var reviewReq = new HttpRequestMessage(HttpMethod.Post, reviewUrl) { Content = reviewContent };
            if (!string.IsNullOrWhiteSpace(cookieHeader))
                reviewReq.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

            using var reviewResp = await insecureClient.SendAsync(reviewReq).ConfigureAwait(false);
        }
    }
}
