using Microsoft.Extensions.Options;
using NetDaemonImpl.Modules;
using NetDaemonInterface.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Modules;

public class FrigateClientTest : IDisposable
{
    /// <summary>
    /// Records every request and answers with a fixed response per URL.
    /// </summary>
    private class FakeHandler : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = new();
        public Dictionary<string, Func<HttpResponseMessage>> Responses { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request, body));
            return Responses.TryGetValue(request.RequestUri!.ToString(), out var response)
                ? response()
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private readonly FakeHandler handler = new();
    private readonly FakeHandler insecureHandler = new();
    private readonly string imageFolder = Directory.CreateTempSubdirectory("frigate-test").FullName;

    public void Dispose() => Directory.Delete(imageFolder, true);

    private FrigateClient CreateClient(FrigateSettings settings)
    {
        return new FrigateClient(Options.Create(settings), new HttpClient(handler), new HttpClient(insecureHandler), imageFolder);
    }

    private static FrigateSettings Settings(string? api = "http://api:5000", string? local = "http://local:5000", string? login = "https://login:8971")
    {
        return new FrigateSettings
        {
            Api = new FrigateApi { BaseUrl = api },
            Local = new FrigateLocal { BaseUrl = local },
            LocalLogin = new FrigateLocalLogin { BaseUrl = login, Username = "user", Password = "pw" }
        };
    }

    private static string[] ReviewIds(string? body)
    {
        return JsonDocument.Parse(body!).RootElement.GetProperty("ids").EnumerateArray().Select(x => x.GetString()!).ToArray();
    }

    [Fact]
    public async Task MarkReviewed_PostsIdToApi()
    {
        // Arrange
        handler.Responses["http://api:5000/api/reviews/viewed"] = () => new HttpResponseMessage(HttpStatusCode.OK);
        var sut = CreateClient(Settings());

        // Act
        await sut.MarkReviewedAsync("review-1");

        // Assert
        var (request, body) = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://api:5000/api/reviews/viewed", request.RequestUri!.ToString());
        Assert.Equal(["review-1"], ReviewIds(body));
    }

    [Fact]
    public async Task MarkReviewed_NoApiUrl_UsesLocalUrl()
    {
        // Arrange
        var sut = CreateClient(Settings(api: null));

        // Act
        await sut.MarkReviewedAsync("review-1");

        // Assert
        Assert.Equal("http://local:5000/api/reviews/viewed", Assert.Single(handler.Requests).Request.RequestUri!.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task MarkReviewed_NoId_NoRequest(string? id)
    {
        // Arrange
        var sut = CreateClient(Settings());

        // Act
        await sut.MarkReviewedAsync(id);

        // Assert
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task MarkReviewedWithLogin_LogsInAndSendsSessionCookie()
    {
        // Arrange
        insecureHandler.Responses["https://login:8971/api/login"] = () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Headers.Add("Set-Cookie", "frigate_token=abc; Path=/; HttpOnly");
            return response;
        };
        var sut = CreateClient(Settings());

        // Act
        await sut.MarkReviewedWithLoginAsync("review-1");

        // Assert - login with the credentials, then the review with only the cookie value
        Assert.Equal(2, insecureHandler.Requests.Count);
        var login = insecureHandler.Requests[0];
        Assert.Equal("https://login:8971/api/login", login.Request.RequestUri!.ToString());
        var credentials = JsonDocument.Parse(login.Body!).RootElement;
        Assert.Equal("user", credentials.GetProperty("user").GetString());
        Assert.Equal("pw", credentials.GetProperty("password").GetString());

        var review = insecureHandler.Requests[1];
        Assert.Equal("https://login:8971/api/reviews/viewed", review.Request.RequestUri!.ToString());
        Assert.Equal("frigate_token=abc", review.Request.Headers.GetValues("Cookie").Single());
        Assert.Equal(["review-1"], ReviewIds(review.Body));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task MarkReviewedWithLogin_LoginFails_NoReview()
    {
        // Arrange - no response configured: login answers 404
        var sut = CreateClient(Settings());

        // Act
        await sut.MarkReviewedWithLoginAsync("review-1");

        // Assert
        Assert.Equal("https://login:8971/api/login", Assert.Single(insecureHandler.Requests).Request.RequestUri!.ToString());
    }

    [Fact]
    public async Task SaveLatestImage_WritesImageToFolder()
    {
        // Arrange
        var image = new byte[] { 1, 2, 3, 4 };
        handler.Responses["http://local:5000/api/voordeur/latest.png"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(image) };
        var sut = CreateClient(Settings());

        // Act
        await sut.SaveLatestImageAsync("deurbel.png");

        // Assert
        Assert.Equal(image, File.ReadAllBytes(Path.Combine(imageFolder, "deurbel.png")));
    }

    [Fact]
    public async Task SaveLatestImage_FrigateError_Throws_OldImageUntouched()
    {
        // Arrange - an old image from a previous ring; Frigate answers 404
        var oldImage = new byte[] { 9, 9 };
        File.WriteAllBytes(Path.Combine(imageFolder, "deurbel.png"), oldImage);
        var sut = CreateClient(Settings());

        // Act / Assert - the caller (DoorbellApp) gets the error and sends no image
        await Assert.ThrowsAsync<HttpRequestException>(() => sut.SaveLatestImageAsync("deurbel.png"));
        Assert.Equal(oldImage, File.ReadAllBytes(Path.Combine(imageFolder, "deurbel.png")));
    }

    [Fact]
    public async Task SaveLatestImage_NoLocalUrl_Throws_NoRequest()
    {
        // Arrange - an old image from a previous ring
        var oldImage = new byte[] { 9, 9 };
        File.WriteAllBytes(Path.Combine(imageFolder, "deurbel.png"), oldImage);
        var sut = CreateClient(Settings(local: null));

        // Act / Assert - the caller (DoorbellApp) gets the error, logs it and sends no image
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SaveLatestImageAsync("deurbel.png"));
        Assert.Empty(handler.Requests);
        Assert.Equal(oldImage, File.ReadAllBytes(Path.Combine(imageFolder, "deurbel.png")));
    }

    [Fact]
    public async Task GetLatestImage_ReadsJpegOfCamera()
    {
        // Arrange
        var image = new byte[] { 5, 6 };
        handler.Responses["http://local:5000/api/inkom/latest.jpg"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(image) };
        var sut = CreateClient(Settings());

        // Act
        var result = await sut.GetLatestImageAsync("inkom");

        // Assert
        Assert.Equal(image, result);
    }

    [Fact]
    public async Task GetLatestImage_NoLocalUrl_Throws_NoRequest()
    {
        // Arrange
        var sut = CreateClient(Settings(local: null));

        // Act / Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetLatestImageAsync("inkom"));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Constructor_ForDependencyInjection_UsesSettings()
    {
        // Arrange - the constructor NetDaemon uses, with no Frigate URLs configured
        var sut = new FrigateClient(Options.Create(new FrigateSettings()));

        // Act / Assert - without URLs nothing is sent; only the doorbell image reports the missing URL
        await sut.MarkReviewedAsync("review-1");
        await sut.MarkReviewedWithLoginAsync("review-1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SaveLatestImageAsync("deurbel.png"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task SaveLatestImage_NoFileName_NoRequest(string fileName)
    {
        // Act
        await CreateClient(Settings()).SaveLatestImageAsync(fileName);

        // Assert
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetLatestImage_NoLocalUrl_ErrorNamesTheMissingSetting()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateClient(Settings(local: null)).GetLatestImageAsync("inkom"));

        Assert.Contains("Local BaseUrl", error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task MarkReviewedWithLogin_NoId_NoLogin(string? id)
    {
        // Act
        await CreateClient(Settings()).MarkReviewedWithLoginAsync(id);

        // Assert
        Assert.Empty(insecureHandler.Requests);
    }

    [Fact]
    public async Task MarkReviewedWithLogin_TwoCookies_BothSent()
    {
        // Arrange
        insecureHandler.Responses["https://login:8971/api/login"] = () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Headers.Add("Set-Cookie", ["frigate_token=abc; Path=/", "session=1; Path=/"]);
            return response;
        };

        // Act
        await CreateClient(Settings()).MarkReviewedWithLoginAsync("review-1");

        // Assert
        Assert.Equal("frigate_token=abc; session=1", insecureHandler.Requests[1].Request.Headers.GetValues("Cookie").Single());
    }
}
