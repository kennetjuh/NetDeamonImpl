using NetDaemonImpl.Modules;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using SkiaSharp;
using System.IO;
using System.Linq;
using Xunit;

namespace NetDaemonTest
{
    public class HouseNotificationImageCreatorTest
    {
        private static readonly byte[] Icon = File.ReadAllBytes("../../../../NetDaemonImpl/Resources/Home.png");
        private readonly Microsoft.Reactive.Testing.TestScheduler scheduler = NetDaemonTest.Apps.Helpers.TestContext.CreateScheduler();

        private HouseNotificationImageCreator Create() => new(scheduler);

        private static string[] Texts(HouseNotificationImageCreator sut) =>
            sut.Layout().Where(i => i.Kind == ImageItemKind.Text).Select(i => i.Text!).ToArray();

        [Fact]
        public void GetImagePath_ChangesWithTime()
        {
            var sut = Create();
            var first = sut.GetImagePath();
            scheduler.AdvanceBy(TimeSpan.FromSeconds(5).Ticks);

            Assert.StartsWith("/local/HouseImage.jpg?t=", first);
            Assert.NotEqual(first, sut.GetImagePath());
        }

        [Fact]
        public void Empty_OnlyClockWithTime_InLocalTime_Dim()
        {
            var sut = Create();

            var items = sut.Layout();

            Assert.Equal([ImageItemKind.Icon, ImageItemKind.Text], items.Select(i => i.Kind));
            var local = TimeZoneInfo.ConvertTime(scheduler.Now, TimeZoneInfo.Local);
            Assert.Equal($"{local:HH:mm}", items[1].Text);
            Assert.True(items[1].AlignRight);
            // A right-aligned text is placed at its right edge: the icon ends before the time starts
            Assert.InRange(items[0].Rect.Right, items[1].Rect.Left - 120, items[1].Rect.Left - 40);
            Assert.All(items, i => Assert.Equal(HouseNotificationImageCreator.Dim, i.Alpha));
        }

        [Fact]
        public void Status_OnlyWhileConditionTrue_InOrder()
        {
            var sut = Create();
            var night = false;
            sut.Status(Icon, "Awake", () => true);
            sut.Status(Icon, "Night", () => night);
            sut.Status(Icon, "Alarm on", () => true, highlight: true);

            Assert.Equal(["Awake", "Alarm on"], Texts(sut)[..^1]);
            night = true;
            Assert.Equal(["Awake", "Night", "Alarm on"], Texts(sut)[..^1]);

            var chips = sut.Layout().Where(i => i.Kind == ImageItemKind.Chip).ToList();
            Assert.Equal([false, false, true], chips.Select(c => c.Highlight));
            // Left to right, without overlap, inside the picture
            for (var i = 1; i < chips.Count; i++)
            {
                Assert.True(chips[i].Rect.Left > chips[i - 1].Rect.Right);
            }
            Assert.True(chips[^1].Rect.Right <= HouseNotificationImageCreator.Width);
        }

        [Fact]
        public void Status_TooManyForOneRow_RestLeftOut()
        {
            var sut = Create();
            for (var i = 0; i < 10; i++)
            {
                sut.Status(Icon, $"Label {i}", () => true);
            }

            var chips = sut.Layout().Where(i => i.Kind == ImageItemKind.Chip).ToList();

            Assert.InRange(chips.Count, 1, 9);
            Assert.True(chips[^1].Rect.Right <= HouseNotificationImageCreator.Width);
        }

        [Fact]
        public void Value_ColumnsAligned_LiveBright_NullShowsDash_EmptyNoteLeftOut()
        {
            var sut = Create();
            sut.Value(ImageSide.Left, Icon, () => "18.9°");
            sut.Value(ImageSide.Left, Icon, () => "5.0°", () => "Kids week", live: true);
            sut.Value(ImageSide.Left, Icon, () => null, () => "");
            sut.Value(ImageSide.Right, Icon, () => "8.5°");
            sut.Value(ImageSide.Right, Icon, () => "-12.5°", () => null);

            var items = sut.Layout();
            var texts = items.Where(i => i.Kind == ImageItemKind.Text).ToList();
            var icons = items.Where(i => i.Kind == ImageItemKind.Icon).ToList();

            Assert.Equal(["18.9°", "5.0°", "Kids week", HouseNotificationImageCreator.Dash, "8.5°", "-12.5°"], texts[..^1].Select(t => t.Text));
            // Icons in a column per side, values right-aligned on one line per side, rows below each other
            Assert.Single(icons.Take(3).Select(i => i.Rect.Left).Distinct());
            Assert.Single(icons.Skip(3).Take(2).Select(i => i.Rect.Left).Distinct());
            Assert.Single(new[] { texts[0], texts[1], texts[3] }.Select(t => t.Rect.Left).Distinct());
            Assert.All(new[] { texts[0], texts[1], texts[3], texts[4], texts[5] }, t => Assert.True(t.AlignRight));
            Assert.True(icons[1].Rect.Top > icons[0].Rect.Top && icons[2].Rect.Top > icons[1].Rect.Top);
            Assert.Equal(icons[0].Rect.Top, icons[3].Rect.Top);
            Assert.True(texts[2].Rect.Left > texts[1].Rect.Left, "Note after the value");
            // Right column inside the picture, right of the left one
            Assert.True(texts[2].Rect.Left < icons[3].Rect.Left);
            Assert.True(texts[4].Rect.Left <= HouseNotificationImageCreator.Width);
            // Only the live row is bright, icon included
            Assert.Equal([HouseNotificationImageCreator.Dim, HouseNotificationImageCreator.Bright, HouseNotificationImageCreator.Bright, HouseNotificationImageCreator.Dim],
                texts.Take(4).Select(t => t.Alpha));
            Assert.Equal(HouseNotificationImageCreator.Bright, icons[1].Alpha);
            Assert.Equal(HouseNotificationImageCreator.Dim, icons[3].Alpha);
        }

        [Fact]
        public void Value_RightColumnWithNote_EndsAtTheSameRightEdge()
        {
            var sut = Create();
            sut.Value(ImageSide.Right, Icon, () => "8.5°");
            var withoutNote = sut.Layout().First(i => i.Kind == ImageItemKind.Text).Rect.Left;

            sut.Value(ImageSide.Right, Icon, () => "8.5°", () => "Note");
            var texts = sut.Layout().Where(i => i.Kind == ImageItemKind.Text).ToList();

            Assert.True(texts[0].Rect.Left < withoutNote, "The column moves left to make room for the note");
        }

        [Fact]
        public void Footer_Joined_NullShowsDash_EmptyLeftOut()
        {
            var sut = Create();
            sut.Footer(() => "Lux 0 / 0");
            sut.Footer(() => "");
            sut.Footer(() => null);

            Assert.Equal($"Lux 0 / 0  ·  {HouseNotificationImageCreator.Dash}", Texts(sut)[0]);
        }

        [Fact]
        public void Render_PngOfPictureSize_HighlightIsRed()
        {
            var sut = Create();
            sut.Status(Icon, "Alarm on", () => true, highlight: true);
            sut.Value(ImageSide.Left, Icon, () => "18.9°");
            sut.Footer(() => "Lux 1 / 2");
            var chip = sut.Layout().First(i => i.Kind == ImageItemKind.Chip);

            using var bitmap = SKBitmap.Decode(sut.Render());

            Assert.Equal(HouseNotificationImageCreator.Width, bitmap.Width);
            Assert.Equal(HouseNotificationImageCreator.Height, bitmap.Height);
            var inChip = bitmap.GetPixel((int)chip.Rect.Right - 8, (int)chip.Rect.MidY);
            Assert.True(inChip.Red > inChip.Blue + 40, $"Highlighted chip should be red, was {inChip}");
        }

        [Fact]
        public void CreateImage_WritesThePicture()
        {
            var sut = Create();
            var file = Path.Combine(Path.GetTempPath(), $"HouseImage-{Guid.NewGuid()}.png");
            sut.SetPrivate("path", file);
            sut.Value(ImageSide.Right, Icon, () => "8.5°", () => "Note", live: true);

            sut.CreateImage();

            using var bitmap = SKBitmap.Decode(file);
            Assert.Equal(HouseNotificationImageCreator.Width, bitmap.Width);
            File.Delete(file);
        }
    }
}
