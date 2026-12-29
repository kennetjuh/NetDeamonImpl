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
            sut.Status(Icon, "Home", () => true);
            sut.Status(Icon, "Night", () => night);
            sut.Status(Icon, "Alarm on", () => true, highlight: true);

            Assert.Equal(["Home", "Alarm on"], Texts(sut)[..^1]);
            night = true;
            Assert.Equal(["Home", "Night", "Alarm on"], Texts(sut)[..^1]);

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
        public void Value_WithValueIcon_IconInsteadOfText_AtTheSameRightEdge()
        {
            var sut = Create();
            byte[]? valueIcon = null;
            sut.Value(ImageSide.Right, Icon, () => "8.5°");
            sut.Value(ImageSide.Right, Icon, () => "0d", valueIcon: () => valueIcon);
            Assert.Equal(["8.5°", "0d"], Texts(sut)[..2]);
            var rightEdge = sut.Layout().First(i => i.Kind == ImageItemKind.Text).Rect.Left;

            valueIcon = Icon;

            Assert.Equal("8.5°", Assert.Single(Texts(sut)[..^1]));
            var icon = sut.Layout().Where(i => i.Kind == ImageItemKind.Icon).ElementAt(2);
            Assert.Same(valueIcon, icon.Icon);
            AssertClose(rightEdge, icon.Rect.Right);
            Assert.Equal(HouseNotificationImageCreator.Dim, icon.Alpha);
        }

        [Fact]
        public void Value_OnlyValueIcons_ColumnIsWideEnough()
        {
            var sut = Create();
            sut.Value(ImageSide.Right, Icon, () => "", valueIcon: () => Icon);

            var icons = sut.Layout().Where(i => i.Kind == ImageItemKind.Icon).ToList();

            Assert.True(icons[1].Rect.Left > icons[0].Rect.Right, "The icons do not overlap");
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

        private const float PictureMargin = 44;
        private const float BaselineFactor = 0.36f;

        private static float Measure(string text, float size)
        {
            using var typeface = SKTypeface.FromFile("../../../../NetDaemonImpl/Resources/arial.ttf");
            using var font = new SKFont(typeface, size);
            return font.MeasureText(text);
        }

        private static void AssertClose(float expected, float actual) => Assert.Equal(expected, actual, 0.01f);

        [Fact]
        public void Status_IconAndLabelInsideTheChip()
        {
            // Arrange
            var sut = Create();
            sut.Status(Icon, "Home", () => true);

            // Act
            var items = sut.Layout();

            // Assert - padding 20, icon 42, gap 12, label, padding 20; icon and label on the middle line
            var (chip, icon, label) = (items[0], items[1], items[2]);
            Assert.Equal([ImageItemKind.Chip, ImageItemKind.Icon, ImageItemKind.Text], items.Take(3).Select(i => i.Kind));
            AssertClose(chip.Rect.Left + 20, icon.Rect.Left);
            AssertClose(chip.Rect.MidY, icon.Rect.MidY);
            AssertClose(icon.Rect.Right + 12, label.Rect.Left);
            AssertClose(chip.Rect.MidY + label.TextSize * BaselineFactor, label.Rect.Top);
            AssertClose(label.Rect.Left + Measure("Home", label.TextSize) + 20, chip.Rect.Right);
        }

        [Fact]
        public void Status_ManyLabelLengths_NeverOverTheRightMargin()
        {
            for (var length = 1; length <= 30; length++)
            {
                var sut = Create();
                for (var i = 0; i < 12; i++)
                {
                    sut.Status(Icon, new string('x', length), () => true);
                }

                var last = sut.Layout().Last(i => i.Kind == ImageItemKind.Chip);

                Assert.True(last.Rect.Right <= HouseNotificationImageCreator.Width - PictureMargin, $"{length} characters: {last.Rect.Right}");
            }
        }

        [Fact]
        public void Clock_IconLeftOfTheTimeOnTheSameLine()
        {
            var items = Create().Layout();

            var (icon, time) = (items[0], items[1]);
            AssertClose(HouseNotificationImageCreator.Width - PictureMargin, time.Rect.Left);
            AssertClose(time.Rect.Left - Measure(time.Text!, time.TextSize) - 8, icon.Rect.Right);
            AssertClose(time.Rect.Top - time.TextSize * BaselineFactor, icon.Rect.MidY);
        }

        [Theory]
        [InlineData(ImageSide.Left, false)]
        [InlineData(ImageSide.Left, true)]
        [InlineData(ImageSide.Right, false)]
        [InlineData(ImageSide.Right, true)]
        public void Value_ColumnFitsTheWidestValueAndNote(ImageSide side, bool withNote)
        {
            // Arrange - the widest value is not in the first row
            var sut = Create();
            sut.Value(side, Icon, () => "5°", () => withNote ? "Kids week" : "");
            sut.Value(side, Icon, () => "-12.5°");

            // Act
            var items = sut.Layout();

            // Assert
            var icon = items.First(i => i.Kind == ImageItemKind.Icon);
            var texts = items.Where(i => i.Kind == ImageItemKind.Text).ToList();
            var value = texts[0];
            AssertClose(icon.Rect.Right + 16 + Measure("-12.5°", value.TextSize), value.Rect.Left);
            AssertClose(icon.Rect.MidY + value.TextSize * BaselineFactor, value.Rect.Top);
            var right = value.Rect.Left;
            if (withNote)
            {
                AssertClose(value.Rect.Left + 24, texts[1].Rect.Left);
                right = texts[1].Rect.Left + Measure("Kids week", value.TextSize);
            }
            if (side == ImageSide.Left)
            {
                AssertClose(PictureMargin, icon.Rect.Left);
            }
            else
            {
                AssertClose(HouseNotificationImageCreator.Width - PictureMargin - 20, right);
            }
        }

        /// <summary>First and last column with something bright in this part of the picture.</summary>
        private static (int First, int Last) BrightColumns(SKBitmap bitmap, int left, int top, int right, int bottom)
        {
            var columns = Enumerable.Range(left, right - left)
                .Where(x => Enumerable.Range(top, bottom - top).Any(y => bitmap.GetPixel(x, y).Green > 80)).ToList();
            Assert.NotEmpty(columns);
            return (columns[0], columns[^1]);
        }

        [Fact]
        public void Render_BackgroundGradientFromTopLeftToBottomRight()
        {
            using var bitmap = SKBitmap.Decode(Create().Render());

            var top = bitmap.GetPixel(0, 0);
            var bottom = bitmap.GetPixel(HouseNotificationImageCreator.Width - 1, HouseNotificationImageCreator.Height - 1);
            Assert.InRange(top.Blue, 0x31, 0x34);
            Assert.InRange(bottom.Blue, 0x16, 0x18);
            Assert.Equal(255, top.Alpha);
        }

        [Fact]
        public void Render_TextsAtTheirPlaceInTheRegularFont()
        {
            // Arrange
            var sut = Create();
            sut.Footer(() => new string('l', 40)); // much wider in bold
            var items = sut.Layout();
            var footer = items.First(i => i.Text?.StartsWith('l') == true);
            var time = items.Last();

            // Act
            using var bitmap = SKBitmap.Decode(sut.Render());

            // Assert - the footer runs from the left margin to the right, the time ends at the right margin
            var top = (int)footer.Rect.Top - 22;
            var bottom = (int)footer.Rect.Top;
            var (footerFirst, footerLast) = BrightColumns(bitmap, 0, top, 600, bottom);
            Assert.InRange(footerFirst, 44, 50);
            Assert.InRange(footerLast, 44 + Measure(footer.Text!, footer.TextSize) - 6, 44 + Measure(footer.Text!, footer.TextSize));
            var timeWidth = Measure(time.Text!, time.TextSize);
            var (timeFirst, timeLast) = BrightColumns(bitmap, (int)(980 - timeWidth - 4), top, HouseNotificationImageCreator.Width, bottom);
            Assert.InRange(timeFirst, 980 - timeWidth - 1, 980 - timeWidth + 6);
            Assert.InRange(timeLast, 970, 980);
        }

        [Fact]
        public void Render_IconDrawnInItsPlace()
        {
            // Arrange
            var sut = Create();
            sut.Value(ImageSide.Left, Icon, () => "", live: true);
            var icon = sut.Layout()[0].Rect;

            // Act
            using var bitmap = SKBitmap.Decode(sut.Render());

            // Assert
            var (first, last) = BrightColumns(bitmap, 0, (int)icon.Top, 200, (int)icon.Bottom);
            Assert.True(first >= icon.Left && last <= icon.Right && last - first > 20, $"{first}-{last}");
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Render_ChipColourAndRoundedCorners(bool highlight)
        {
            // Arrange
            var sut = Create();
            sut.Status(Icon, "Long label for a wide chip", () => true, highlight);
            var chip = sut.Layout()[0].Rect;

            // Act
            using var bitmap = SKBitmap.Decode(sut.Render());
            SKColor At(int x, int y) => bitmap.GetPixel((int)chip.Left + x, (int)chip.Top + y);

            // Assert - red only when highlighted
            var background = bitmap.GetPixel(10, 10);
            var inside = At(60, 5);
            Assert.Equal(highlight, inside.Red > inside.Blue + 40);
            Assert.True(inside.Red > background.Red + 10, $"{inside} on {background}");

            // Corner radius about 20: these are inside the chip, the corner itself is not
            Assert.InRange(At(2, 16).Red, inside.Red - 3, inside.Red + 3);
            Assert.InRange(At(16, 2).Red, inside.Red - 3, inside.Red + 3);
            Assert.InRange(At(3, 3).Red, background.Red - 3, background.Red + 3);
            // Smooth edge: some pixels between the chip and the background
            var corner = Enumerable.Range(0, 20).SelectMany(x => Enumerable.Range(0, 20).Select(y => At(x, y).Red)).ToList();
            Assert.Contains(corner, red => red > background.Red + 4 && red < inside.Red - 4);
        }
    }
}
