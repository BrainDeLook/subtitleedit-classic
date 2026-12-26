using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Logic.ClassicImageExport
{
    public sealed class ClassicImageOptions
    {
        public int Width { get; set; } = 1920;
        public int Height { get; set; } = 1080;
        public float FontSize { get; set; } = 48;
        public string FontName { get; set; } = "Arial";
        public double FrameRate { get; set; } = 23.976;
        public int Margin { get; set; } = 30;
        public bool FullFrame { get; set; }
        public bool UseAssStyles { get; set; } = true;
        public TextEffectPreset Effect { get; set; }
        public Export3DMode Stereo { get; set; }
        public int Depth { get; set; }
        public string PixelAspect { get; set; } = "";
        public bool IsRightToLeft { get; set; }
        public ExportAlignment Alignment { get; set; } = ExportAlignment.BottomCenter;
        public ExportContentAlignment ContentAlignment { get; set; } = ExportContentAlignment.FromAlignment;
        public ExportBoxType BoxType { get; set; }
        private string _boxColor = "#80000000";
        internal SKColor BackgroundColor { get; private set; } = new SKColor(0, 0, 0, 128);
        public string BoxColor { get => _boxColor; set { BackgroundColor = ParseColor(value); _boxColor = value; } }
        public static SKColor ParseColor(string value)
        {
            if (SKColor.TryParse(value, out var color)) return color;
            var named = typeof(SKColors).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .FirstOrDefault(field => field.FieldType == typeof(SKColor) && field.Name.Equals(value, StringComparison.OrdinalIgnoreCase));
            if (named != null) return (SKColor)named.GetValue(null);
            throw new ArgumentException("Invalid image box color: " + value);
        }
        public int BoxPaddingLeft { get; set; }
        public int BoxPaddingRight { get; set; }
        public int BoxPaddingTop { get; set; }
        public int BoxPaddingBottom { get; set; }
        internal System.Collections.Generic.List<ClassicFontFile> Fonts;

        public void Validate()
        {
            if (Width < 1 || Width > 16384 || Height < 1 || Height > 16384 ||
                FontSize <= 0 || FontSize > 1000 || float.IsNaN(FontSize) ||
                FrameRate <= 0 || FrameRate > 1000 || double.IsNaN(FrameRate) ||
                BoxPaddingLeft < 0 || BoxPaddingRight < 0 || BoxPaddingTop < 0 || BoxPaddingBottom < 0 ||
                BoxPaddingLeft > 1000 || BoxPaddingRight > 1000 || BoxPaddingTop > 1000 || BoxPaddingBottom > 1000 ||
                !Enum.IsDefined(typeof(ExportAlignment), Alignment) ||
                !Enum.IsDefined(typeof(ExportContentAlignment), ContentAlignment) || !Enum.IsDefined(typeof(ExportBoxType), BoxType))
                throw new ArgumentException("Invalid image export dimensions, style or padding.");
        }
    }

    public static class ClassicImageJob
    {
        public static ImageParameter Render(Subtitle subtitle, Paragraph cue, ClassicImageOptions options, ImageParameter defaults = null)
        {
            options.Fonts = options.Fonts ?? ClassicFontCollection.Scan(subtitle, CancellationToken.None);
            using (FontFaces.UseFonts(options.Fonts))
            {
            var ip = defaults ?? new ImageParameter { Text = ExportTextTags.ToRenderableText(cue.Text), StartTime = cue.StartTime.TimeSpan,
                EndTime = cue.EndTime.TimeSpan, ScreenWidth = options.Width, ScreenHeight = options.Height,
                FontName = options.FontName, FontSize = options.FontSize, FontColor = SKColors.White,
                OutlineColor = SKColors.Black, OutlineWidth = 2, ShadowColor = SKColors.Black, ShadowWidth = 1,
                BackgroundColor = options.BackgroundColor, BoxType = options.BoxType,
                BoxPaddingLeft = options.BoxPaddingLeft, BoxPaddingRight = options.BoxPaddingRight,
                BoxPaddingTop = options.BoxPaddingTop, BoxPaddingBottom = options.BoxPaddingBottom,
                IsRightToLeft = options.IsRightToLeft, PixelAspectRatio = ExportPixelAspect.Parse(options.PixelAspect),
                LineSpacingPercent = 0, Alignment = options.Alignment,
                ContentAlignment = options.ContentAlignment, BottomTopMargin = options.Margin,
                LeftRightMargin = options.Margin, FramesPerSecond = options.FrameRate,
                Mode3D = options.Stereo, Depth3D = options.Depth, IsForced = cue.Forced };
            var resolution = ExportTextTags.GetScriptResolution(subtitle.Header);
            var styles = options.UseAssStyles ? ExportAssaStyles.FromHeader(subtitle.Header) : null;
            if (styles != null)
            {
                styles.Apply(ip, cue.Extra, cue.Text, cue.MarginL, cue.MarginR, cue.MarginV);
                resolution = styles.ScriptResolution;
            }
            ip.Text = ExportTextTags.ToRenderableText(cue.Text, styles, cue.Extra);
            ip.Alignment = ExportTextTags.GetAlignment(cue.Text, ip.Alignment);
            ExportTextTags.ApplyStyleOverrideTags(ip, cue.Text, resolution.Height);
            ExportTextTags.ApplyTransparencyTags(ip, cue.Text);
            ip.TextEffects = TextEffectPresetFactory.Create(options.Effect, ip.FontSize, ip.FontColor, ip.OutlineColor, ip.ShadowColor, new TextEffectAdjustments());
            ip.Bitmap.Dispose(); ip.Bitmap = ImageRenderer.GenerateBitmap(ip);
            ExportTextTags.ApplyPositionTag(ip, cue.Text, resolution.Width, resolution.Height);
            if (options.Stereo != Export3DMode.None) { Stereo3DImage.Apply(ip); }
            if (options.FullFrame) { var rendered = FullFrameImage.Create(ip); ip.Bitmap.Dispose(); ip.Bitmap = rendered; ip.OverridePosition = new SKPointI(0, 0); ip.BottomTopMargin = 0; }
            return ip;
            }
        }
        private static SKColor Color(System.Drawing.Color c) => new SKColor(c.R, c.G, c.B, c.A);

        // Export to a fresh directory: the complete set becomes visible through one directory rename.
        public static Task Export(Subtitle subtitle, ClassicImageOptions options, int format, string destination, CancellationToken token, IProgress<int> progress)
        {
            options.Validate();
            return Task.Run(() =>
            {
                if (subtitle.Paragraphs.Count == 0) throw new InvalidOperationException("No subtitles to export.");
                destination = Path.GetFullPath(destination);
                if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Choose a new output folder.");
                var parent = Path.GetDirectoryName(destination); Directory.CreateDirectory(parent);
                var stage = Path.Combine(parent, ".se-images-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage);
                try
                {
                    if (format == 3 && (options.Width != 720 || (options.Height != 576 && options.Height != 480)))
                        throw new InvalidOperationException("DVD SUP requires 720 x 576 (PAL) or 720 x 480 (NTSC).");
                    IExportHandler handler = format == 0 ? (IExportHandler)new ExportHandlerImscImage() : format == 4 ? new ExportHandlerDCinemaSmpte2014Mxf() : format == 5 ? new ExportHandlerDCinemaSmpte2014Png() : new ExportHandlerBdnXml(format == 2);
                    using (var dvd = format == 3 ? new ClassicExport.DvdSupWriter(Path.Combine(stage, "subtitles.sup"), options.Width, options.Height, options.Margin, options.Margin, System.Drawing.Color.White, System.Drawing.Color.Black, true) : null)
                    {
                        if (dvd == null) handler.WriteHeader(format == 0 ? Path.Combine(stage, "subtitles.ttml") : format == 4 ? Path.Combine(stage, "subtitles.mxf") : stage, new ImageParameter { ScreenWidth = options.Width, ScreenHeight = options.Height, FramesPerSecond = options.FrameRate });
                        var count = 0;
                        foreach (var cue in subtitle.Paragraphs.OrderBy(p => p.StartTime.TotalMilliseconds).ThenBy(p => p.EndTime.TotalMilliseconds))
                        {
                            token.ThrowIfCancellationRequested();
                            if (cue.EndTime.TotalMilliseconds <= cue.StartTime.TotalMilliseconds) throw new InvalidOperationException("Invalid subtitle duration: " + cue.Number);
                            var ip = Render(subtitle, cue, options);
                            using (ip.Bitmap)
                            {
                                if (dvd == null) handler.WriteParagraph(ip);
                                else using (var stream = new MemoryStream(ip.Bitmap.ToPngArray())) using (var bitmap = new System.Drawing.Bitmap(stream))
                                {
                                    var position = FullFrameImage.GetPosition(ip, bitmap.Width, bitmap.Height);
                                    dvd.WriteParagraph(cue, bitmap, System.Drawing.ContentAlignment.TopLeft, new System.Drawing.Point(position.X, position.Y));
                                }
                            }
                            progress?.Report(++count * 100 / subtitle.Paragraphs.Count);
                        }
                        if (dvd == null) handler.WriteFooter();
                    }
                    token.ThrowIfCancellationRequested(); Directory.Move(stage, destination);
                }
                finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
            }, token);
        }
    }
}
