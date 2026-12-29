using Microsoft.Extensions.DependencyInjection;
using NetDaemonImpl.Extensions;
using NetDaemonInterface;
using SkiaSharp;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NetDaemonImpl.Modules
{
    /// <summary>What is drawn where. Layout() makes the list, Draw paints it.</summary>
    public enum ImageItemKind { Chip, Icon, Text }

    public sealed record ImageItem(ImageItemKind Kind, SKRect Rect, string? Text = null, byte[]? Icon = null, float TextSize = 0, byte Alpha = 255, bool Highlight = false, bool AlignRight = false);

    /// <inheritdoc cref="IHouseNotificationImageCreator"/>
    public class HouseNotificationImageCreator : IHouseNotificationImageCreator
    {
        public const int Width = 1024;
        public const int Height = 512;
        public const string Dash = "–";

        private const float Margin = 44;
        private const float ChipTop = 36, ChipHeight = 70, ChipIcon = 42, ChipPadding = 20, ChipIconGap = 12, ChipGap = 16, ChipText = 31;
        private const float RowTop = 150, RowIcon = 52, RowPitch = 74, RowText = 31, RowIconGap = 16, RowNoteGap = 24, RightInset = 20;
        private const float FooterBaseline = Height - 30, FooterText = 30, ClockIcon = 30, ClockGap = 8;
        public const byte Bright = 255, Dim = 115;

        private static readonly SKColor BackgroundTop = new(0x1c, 0x24, 0x33);
        private static readonly SKColor BackgroundBottom = new(0x0d, 0x11, 0x17);
        private static readonly SKColor ChipColor = new(255, 255, 255, 20);
        private static readonly SKColor HighlightColor = new(229, 57, 53, 150);

        private const string imageName = "HouseImage.jpg";
        private readonly string path;
        private readonly IScheduler scheduler;
        private readonly SKTypeface regular = SKTypeface.FromStream(new MemoryStream(Resource.arial));

        private readonly List<(byte[] Icon, string Label, Func<bool> Condition, bool Highlight)> statuses = [];
        private readonly List<Func<string?>> footers = [];
        private readonly List<(ImageSide Side, byte[] Icon, Func<string?> Value, Func<string?>? Note, bool Live, Func<byte[]?>? ValueIcon)> values = [];

        public HouseNotificationImageCreator([FromKeyedServices(SharedScheduler.Key)] IScheduler scheduler)
        {
            this.scheduler = scheduler;
            var destfolder = Path.GetFullPath("../www");
            if (!Directory.Exists(destfolder))
            {
                destfolder = Path.GetFullPath(@".\");
            }
            path = Path.Combine(destfolder, imageName);
        }

        public string GetImagePath() => $"/local/{imageName}?t={scheduler.Now.ToUnixTimeSeconds()}";

        public void Clear()
        {
            statuses.Clear();
            values.Clear();
            footers.Clear();
        }

        public void Status(byte[] icon, string label, Func<bool> condition, bool highlight = false) => statuses.Add((icon, label, condition, highlight));

        public void Value(ImageSide side, byte[] icon, Func<string?> value, Func<string?>? note = null, bool live = false, Func<byte[]?>? valueIcon = null) => values.Add((side, icon, value, note, live, valueIcon));

        public void Footer(Func<string?> text) => footers.Add(text);

        /// <summary>Everything to draw, with its place, for the current state.</summary>
        public IReadOnlyList<ImageItem> Layout()
        {
            var items = new List<ImageItem>();
            using var chipFont = new SKFont(regular, ChipText);

            var x = Margin;
            foreach (var status in statuses.Where(s => s.Condition()))
            {
                var width = ChipPadding + ChipIcon + ChipIconGap + chipFont.MeasureText(status.Label) + ChipPadding;
                if (x + width > Width - Margin)
                {
                    break;
                }
                items.Add(new ImageItem(ImageItemKind.Chip, SKRect.Create(x, ChipTop, width, ChipHeight), Highlight: status.Highlight));
                items.Add(new ImageItem(ImageItemKind.Icon, SKRect.Create(x + ChipPadding, ChipTop + (ChipHeight - ChipIcon) / 2, ChipIcon, ChipIcon), Icon: status.Icon));
                items.Add(new ImageItem(ImageItemKind.Text, SKRect.Create(x + ChipPadding + ChipIcon + ChipIconGap, ChipTop + ChipHeight / 2 + ChipText * 0.36f, 0, 0), status.Label, TextSize: ChipText));
                x += width + ChipGap;
            }

            using var rowFont = new SKFont(regular, RowText);
            AddColumn(items, rowFont, ImageSide.Left);
            AddColumn(items, rowFont, ImageSide.Right);

            if (footers.Count > 0)
            {
                var text = string.Join("  ·  ", footers.Select(f => f() ?? Dash).Where(t => t.Length > 0));
                items.Add(new ImageItem(ImageItemKind.Text, SKRect.Create(Margin, FooterBaseline, 0, 0), text, TextSize: FooterText, Alpha: Dim));
            }

            using var footerFont = new SKFont(regular, FooterText);
            var time = $"{TimeZoneInfo.ConvertTime(scheduler.Now, TimeZoneInfo.Local):HH:mm}";
            var clockX = Width - Margin - footerFont.MeasureText(time) - ClockGap - ClockIcon;
            items.Add(new ImageItem(ImageItemKind.Icon, SKRect.Create(clockX, FooterBaseline - FooterText * 0.36f - ClockIcon / 2, ClockIcon, ClockIcon), Icon: Resource.Clock, Alpha: Dim));
            items.Add(new ImageItem(ImageItemKind.Text, SKRect.Create(Width - Margin, FooterBaseline, 0, 0), time, TextSize: FooterText, Alpha: Dim, AlignRight: true));
            return items;
        }

        /// <summary>The rows of one column: icons in one column, values right-aligned in the next, notes after them.</summary>
        private void AddColumn(List<ImageItem> items, SKFont font, ImageSide side)
        {
            var rows = values.Where(v => v.Side == side)
                .Select(v => (v.Icon, Value: v.Value() ?? Dash, Note: v.Note?.Invoke() ?? "", Alpha: v.Live ? Bright : Dim, ValueIcon: v.ValueIcon?.Invoke()))
                .ToList();
            if (rows.Count == 0)
            {
                return;
            }

            var valueWidth = rows.Max(r => r.ValueIcon is null ? font.MeasureText(r.Value) : RowIcon);
            var noteWidth = rows.Max(r => r.Note.Length > 0 ? RowNoteGap + font.MeasureText(r.Note) : 0);
            var left = side == ImageSide.Left ? Margin : Width - Margin - RightInset - (RowIcon + RowIconGap + valueWidth + noteWidth);
            var valueRight = left + RowIcon + RowIconGap + valueWidth;

            var top = RowTop;
            foreach (var row in rows)
            {
                var baseline = top + RowIcon / 2 + RowText * 0.36f;
                items.Add(new ImageItem(ImageItemKind.Icon, SKRect.Create(left, top, RowIcon, RowIcon), Icon: row.Icon, Alpha: row.Alpha));
                items.Add(row.ValueIcon is { } valueIcon
                    ? new ImageItem(ImageItemKind.Icon, SKRect.Create(valueRight - RowIcon, top, RowIcon, RowIcon), Icon: valueIcon, Alpha: row.Alpha)
                    : new ImageItem(ImageItemKind.Text, SKRect.Create(valueRight, baseline, 0, 0), row.Value, TextSize: RowText, Alpha: row.Alpha, AlignRight: true));
                if (row.Note.Length > 0)
                {
                    items.Add(new ImageItem(ImageItemKind.Text, SKRect.Create(valueRight + RowNoteGap, baseline, 0, 0), row.Note, TextSize: RowText, Alpha: row.Alpha));
                }
                top += RowPitch;
            }
        }

        /// <summary>The picture as PNG bytes.</summary>
        public byte[] Render()
        {
            using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
            var canvas = surface.Canvas;
            using (var background = new SKPaint())
            {
                background.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(Width * 0.4f, Height), [BackgroundTop, BackgroundBottom], SKShaderTileMode.Clamp);
                canvas.DrawRect(0, 0, Width, Height, background);
            }

            foreach (var item in Layout())
            {
                Draw(canvas, item);
            }

            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        public void CreateImage() => File.WriteAllBytes(path, Render());

        private void Draw(SKCanvas canvas, ImageItem item)
        {
            using var paint = new SKPaint { IsAntialias = true };
            switch (item.Kind)
            {
                case ImageItemKind.Chip:
                    paint.Color = item.Highlight ? HighlightColor : ChipColor;
                    canvas.DrawRoundRect(item.Rect, ChipHeight * 0.29f, ChipHeight * 0.29f, paint);
                    break;
                case ImageItemKind.Icon:
                    paint.Color = SKColors.White.WithAlpha(item.Alpha);
                    using (var bitmap = SKBitmap.Decode(item.Icon))
                    using (var icon = SKImage.FromBitmap(bitmap))
                    {
                        canvas.DrawImage(icon, item.Rect, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
                    }
                    break;
                case ImageItemKind.Text:
                    paint.Color = SKColors.White.WithAlpha(item.Alpha);
                    using (var font = new SKFont(regular, item.TextSize))
                    {
                        canvas.DrawText(item.Text, item.Rect.Left, item.Rect.Top, item.AlignRight ? SKTextAlign.Right : SKTextAlign.Left, font, paint);
                    }
                    break;
            }
        }
    }
}
