using System;
using System.Drawing;
using System.IO;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ExportPngXml
    {
        internal static void AddBluRayComposition(ClassicSupCompositionWriter writer, MakeBitmapParameter parameter)
        {
            using (var memory = new MemoryStream())
            {
                parameter.Bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                using (var bitmap = SKBitmap.Decode(memory.ToArray()))
                {
                    var alignment = (ExportAlignment)Array.IndexOf(new[] { ContentAlignment.TopLeft, ContentAlignment.TopCenter, ContentAlignment.TopRight,
                        ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight,
                        ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight }, parameter.Alignment);
                    var image = new ImageParameter { ScreenWidth = parameter.ScreenWidth, ScreenHeight = parameter.ScreenHeight,
                        Alignment = alignment, BottomTopMargin = parameter.BottomMargin,
                        LeftRightMargin = alignment == ExportAlignment.TopRight || alignment == ExportAlignment.MiddleRight || alignment == ExportAlignment.BottomRight ? parameter.RightMargin : parameter.LeftMargin,
                        OverridePosition = parameter.OverridePosition.HasValue ? new SKPointI(parameter.OverridePosition.Value.X, parameter.OverridePosition.Value.Y) : (SKPointI?)null };
                    // Only the positioning fields are used; avoid retaining the default empty bitmap.
                    image.Bitmap.Dispose();
                    var position = FullFrameImage.GetPosition(image, bitmap.Width, bitmap.Height);
                    var color = ToSkia(parameter.SubtitleColor);
                    var start = (long)Math.Round(parameter.P.StartTime.TotalMilliseconds);
                    var end = (long)Math.Round(parameter.P.EndTime.TotalMilliseconds);
                    if (parameter.FullFrame)
                    {
                        using (var full = new SKBitmap(parameter.ScreenWidth, parameter.ScreenHeight))
                        {
                            using (var canvas = new SKCanvas(full))
                            {
                                canvas.Clear(ToSkia(parameter.FullFrameBackgroundColor)); canvas.DrawBitmap(bitmap, position.X, position.Y);
                            }
                            writer.Add(start, end, full, 0, 0, color, parameter.Forced);
                        }
                    }
                    else writer.Add(start, end, bitmap, position.X, position.Y, color, parameter.Forced);
                }
            }
        }

        private static Bitmap RenderClassicImage(MakeBitmapParameter parameter)
        {
            var alignment = parameter.Alignment;
            if (alignment == 0) alignment = ContentAlignment.BottomCenter;
            var exportAlignment = (ExportAlignment)Array.IndexOf(new[] {
                ContentAlignment.TopLeft, ContentAlignment.TopCenter, ContentAlignment.TopRight,
                ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight,
                ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight }, alignment);
            var options = new ClassicImageOptions { Width = parameter.ScreenWidth, Height = parameter.ScreenHeight,
                FontName = parameter.SubtitleFontName, FontSize = parameter.SubtitleFontSize,
                FrameRate = parameter.FramesPerSeconds, Margin = parameter.BottomMargin,
                UseAssStyles = parameter.UseAssStyles, PixelAspect = parameter.PixelAspect, IsRightToLeft = parameter.IsRightToLeft,
                Stereo = (Export3DMode)parameter.Type3D, Depth = parameter.Depth3D, Fonts = parameter.Fonts };
            var defaults = new ImageParameter { Text = parameter.P.Text, StartTime = parameter.P.StartTime.TimeSpan,
                EndTime = parameter.P.EndTime.TimeSpan, ScreenWidth = parameter.ScreenWidth, ScreenHeight = parameter.ScreenHeight,
                FontName = parameter.SubtitleFontName, FontSize = parameter.SubtitleFontSize, FontColor = ToSkia(parameter.SubtitleColor),
                IsBold = parameter.SubtitleFontBold, OutlineColor = ToSkia(parameter.BorderColor), OutlineWidth = parameter.BorderWidth,
                ShadowColor = new SKColor(parameter.ShadowColor.R, parameter.ShadowColor.G, parameter.ShadowColor.B, (byte)parameter.ShadowAlpha),
                ShadowWidth = parameter.ShadowWidth, BackgroundColor = ToSkia(parameter.BackgroundColor),
                IsRightToLeft = parameter.IsRightToLeft, PixelAspectRatio = ExportPixelAspect.Parse(parameter.PixelAspect),
                BoxPaddingLeft = parameter.BoxPaddingLeft, BoxPaddingRight = parameter.BoxPaddingRight,
                BoxPaddingTop = parameter.BoxPaddingTop, BoxPaddingBottom = parameter.BoxPaddingBottom,
                BoxType = parameter.BackgroundColor.A == 0 ? ExportBoxType.None : parameter.BoxSingleLine ? ExportBoxType.BoxPerLine : ExportBoxType.OneBox,
                Alignment = exportAlignment, ContentAlignment = parameter.AlignLeft || parameter.JustifyLeft ? ExportContentAlignment.Left :
                    parameter.AlignRight || parameter.JustifyRight ? ExportContentAlignment.Right : ExportContentAlignment.FromAlignment,
                BottomTopMargin = parameter.BottomMargin, LeftRightMargin = parameter.RightMargin > 0 &&
                    (alignment == ContentAlignment.BottomRight || alignment == ContentAlignment.MiddleRight || alignment == ContentAlignment.TopRight) ? parameter.RightMargin : parameter.LeftMargin,
                LineSpacingPercent = 0, FramesPerSecond = parameter.FramesPerSeconds,
                Mode3D = (Export3DMode)parameter.Type3D, Depth3D = parameter.Depth3D, IsForced = parameter.Forced };
            if (parameter.LineHeight != null && parameter.LineHeight.TryGetValue(GetStyleName(parameter.P), out var advance))
            {
                var scriptHeight = ExportTextTags.GetScriptResolution(parameter.SourceSubtitle.Header).Height;
                defaults.LineAdvancePixels = (float)(Math.Max(1, advance) * parameter.ScreenHeight / (double)(scriptHeight > 0 ? scriptHeight : 288));
            }
            var image = ClassicImageJob.Render(parameter.SourceSubtitle, parameter.P, options, defaults);
            using (image.Bitmap)
            using (var bytes = new MemoryStream(image.Bitmap.ToPngArray()))
            using (var decoded = new Bitmap(bytes))
            {
                parameter.OverridePosition = image.OverridePosition.HasValue ? new Point(image.OverridePosition.Value.X, image.OverridePosition.Value.Y) : (Point?)null;
                parameter.Alignment = new[] { ContentAlignment.TopLeft, ContentAlignment.TopCenter, ContentAlignment.TopRight,
                    ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight,
                    ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight }[(int)image.Alignment];
                parameter.SubtitleColor = Color.FromArgb(image.FontColor.Alpha, image.FontColor.Red, image.FontColor.Green, image.FontColor.Blue);
                parameter.BottomMargin = image.BottomTopMargin;
                parameter.LeftMargin = parameter.RightMargin = image.LeftRightMargin;
                return new Bitmap(decoded);
            }
        }
        private static SKColor ToSkia(Color color) => new SKColor(color.R, color.G, color.B, color.A);

        private Bitmap CreateClassicExportPreviewFrame(int index)
        {
            GetResolution(out var width, out var height);
            var bitmap = new Bitmap(width, height);
            try
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    FillPreviewBackground(bitmap, graphics, _subtitle.Paragraphs[index]);
                    var parameter = MakeMakeBitmapParameter(index, width, height);
                    using (var text = GenerateImageFromTextWithStyle(parameter))
                    {
                        var x = parameter.Alignment == ContentAlignment.TopLeft || parameter.Alignment == ContentAlignment.MiddleLeft || parameter.Alignment == ContentAlignment.BottomLeft
                            ? parameter.LeftMargin : parameter.Alignment == ContentAlignment.TopRight || parameter.Alignment == ContentAlignment.MiddleRight || parameter.Alignment == ContentAlignment.BottomRight
                            ? width - text.Width - parameter.RightMargin : (width - text.Width) / 2;
                        var y = parameter.Alignment == ContentAlignment.TopLeft || parameter.Alignment == ContentAlignment.TopCenter || parameter.Alignment == ContentAlignment.TopRight
                            ? parameter.BottomMargin : parameter.Alignment == ContentAlignment.MiddleLeft || parameter.Alignment == ContentAlignment.MiddleCenter || parameter.Alignment == ContentAlignment.MiddleRight
                            ? (height - text.Height) / 2 : height - text.Height - parameter.BottomMargin;
                        var point = parameter.OverridePosition ?? new Point(x, y);
                        graphics.DrawImageUnscaled(text, point);
                    }
                }
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }
    }
}

