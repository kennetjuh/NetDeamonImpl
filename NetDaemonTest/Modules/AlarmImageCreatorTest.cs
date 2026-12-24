using Microsoft.Extensions.Logging;
using Moq;
using NetDaemonImpl.Modules;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using SkiaSharp;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace NetDaemonTest.Modules;

public class AlarmImageCreatorTest : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("alarm-image-test").FullName;
    private readonly Mock<IFrigateClient> frigate = new(MockBehavior.Strict);

    public void Dispose() => Directory.Delete(folder, true);

    private static byte[] Jpeg(int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    private AlarmImageCreator Create() =>
        new(frigate.Object, NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler(), new Mock<ILogger<AlarmImageCreator>>().Object, folder);

    [Fact]
    public void Combine_SideBySideScaledToHeight()
    {
        // Act - a 16:9 and a 4:3 image
        var result = AlarmImageCreator.Combine([Jpeg(1920, 1080, SKColors.Red), Jpeg(640, 480, SKColors.Blue)]);

        // Assert - each scaled to 540 high, with a gap between them; red left, blue right
        using var bitmap = SKBitmap.Decode(result);
        Assert.Equal(AlarmImageCreator.Height, bitmap.Height);
        Assert.Equal(960 + 8 + 720, bitmap.Width);
        Assert.True(bitmap.GetPixel(100, 270).Red > 200);
        Assert.True(bitmap.GetPixel(1600, 270).Blue > 200);
    }

    [Fact]
    public void Combine_NoValidImage_ReturnsNull()
    {
        Assert.Null(AlarmImageCreator.Combine([]));
        Assert.Null(AlarmImageCreator.Combine([[1, 2, 3]]));
    }

    [Fact]
    public async Task Create_SavesPictureOfBothCameras()
    {
        // Arrange
        frigate.Setup(x => x.GetLatestImageAsync("woonkamer")).ReturnsAsync(Jpeg(1280, 720, SKColors.Red));
        frigate.Setup(x => x.GetLatestImageAsync("inkom")).ReturnsAsync(Jpeg(1280, 720, SKColors.Blue));

        // Act
        var path = await Create().CreateAsync();

        // Assert
        Assert.StartsWith("/local/alarm.jpg?t=", path);
        using var bitmap = SKBitmap.Decode(File.ReadAllBytes(Path.Combine(folder, "alarm.jpg")));
        Assert.Equal(960 * 2 + 8, bitmap.Width);
    }

    [Fact]
    public async Task Create_OneCameraFails_OtherCameraOnly()
    {
        // Arrange
        frigate.Setup(x => x.GetLatestImageAsync("woonkamer")).ThrowsAsync(new InvalidOperationException("offline"));
        frigate.Setup(x => x.GetLatestImageAsync("inkom")).ReturnsAsync(Jpeg(1280, 720, SKColors.Blue));

        // Act
        var path = await Create().CreateAsync();

        // Assert
        Assert.NotNull(path);
        using var bitmap = SKBitmap.Decode(File.ReadAllBytes(Path.Combine(folder, "alarm.jpg")));
        Assert.Equal(960, bitmap.Width);
    }

    [Fact]
    public async Task Create_AllCamerasFail_NullAndNoFile()
    {
        // Arrange
        frigate.Setup(x => x.GetLatestImageAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("offline"));

        // Act
        var path = await Create().CreateAsync();

        // Assert
        Assert.Null(path);
        Assert.False(File.Exists(Path.Combine(folder, "alarm.jpg")));
    }

    [Fact]
    public void Combine_GapBetweenTheImagesIsBlack()
    {
        // Act
        using var bitmap = SKBitmap.Decode(AlarmImageCreator.Combine([Jpeg(1280, 720, SKColors.White), Jpeg(1280, 720, SKColors.White)]));

        // Assert - images from 0 to 960 and from 968 to 1928
        Assert.InRange(bitmap.GetPixel(964, 270).Green, 0, 60);
        Assert.InRange(bitmap.GetPixel(950, 270).Green, 200, 255);
        Assert.InRange(bitmap.GetPixel(978, 270).Green, 200, 255);
        Assert.InRange(bitmap.GetPixel(1920, 270).Green, 200, 255);
    }
}
