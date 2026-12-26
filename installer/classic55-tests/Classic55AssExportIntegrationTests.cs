using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.BluRaySup;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Forms;
using Nikse.SubtitleEdit.Core.Interfaces;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Logic.CommandLineConvert;
using SkiaSharp;

namespace Classic54Tests
{
    public sealed class Classic55AssExportIntegrationTests : IDisposable
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ass-export55-" + Guid.NewGuid().ToString("N"));
        private readonly Language _language = LanguageSettings.Current;
        private readonly string _languageCode = Configuration.Settings.General.Language;
        private readonly string _bluRayResolution = Configuration.Settings.Tools.ExportBluRayVideoResolution;
        private readonly string _vobSubResolution = Configuration.Settings.Tools.ExportVobSubVideoResolution;
        private readonly string _fcpResolution = Configuration.Settings.Tools.ExportFcpVideoResolution;

        public Classic55AssExportIntegrationTests()
        {
            Directory.CreateDirectory(_folder);
            LanguageSettings.Current = new Language();
            Configuration.Settings.General.Language = "en-US";
        }

        public void Dispose()
        {
            LanguageSettings.Current = _language;
            Configuration.Settings.General.Language = _languageCode;
            Configuration.Settings.Tools.ExportBluRayVideoResolution = _bluRayResolution;
            Configuration.Settings.Tools.ExportVobSubVideoResolution = _vobSubResolution;
            Configuration.Settings.Tools.ExportFcpVideoResolution = _fcpResolution;
            Directory.Delete(_folder, true);
        }

        [Theory]
        [InlineData("64:45", 1.422222222222222)]
        [InlineData("16:15", 1.066666666666667)]
        [InlineData("32:27", 1.185185185185185)]
        [InlineData("8:9", 0.888888888888889)]
        [InlineData("NaN", 1)]
        [InlineData("0:0", 1)]
        [InlineData("", 1)]
        public void PixelAspect_IsParsedAtTheInputBoundary(string value, double ratio)
        {
            Assert.Equal(ratio, ExportPixelAspect.Parse(value), 0.000000001);
        }

        [Theory]
        [InlineData("64:45", 450)]
        [InlineData("16:15", 600)]
        [InlineData("32:27", 540)]
        [InlineData("8:9", 720)]
        public void PixelAspect_PrecompensatesGlyphWidthBeforePlayerStretch(string value, int expectedWidth)
        {
            using var bitmap = new SKBitmap(640, 32);
            bitmap.Erase(SKColors.White);
            using var scaled = ExportPixelAspect.Apply(bitmap, ExportPixelAspect.Parse(value));
            Assert.Equal(expectedWidth, scaled.Width);
            Assert.Equal(32, scaled.Height);
            Assert.Equal(SKColors.White, scaled.GetPixel(expectedWidth / 2, 16));
        }

        [Theory]
        [InlineData("BLURAYSUP")]
        [InlineData("VOBSUB")]
        [InlineData("BDNXML")]
        [InlineData("DOSTIMAGE")]
        [InlineData("FCP")]
        public void NativeExportPresets_RestoreAspectAndPassAllLayoutOptions(string format)
        {
            Configuration.Settings.Tools.ExportBluRayVideoResolution = "PAL 16:9 (720x576)";
            Configuration.Settings.Tools.ExportVobSubVideoResolution = "PAL 16:9 (720x576)";
            Configuration.Settings.Tools.ExportFcpVideoResolution = "PAL 16:9 (720x576)";
            using var form = NewForm(new Subtitle { Paragraphs = { new Paragraph("Hi there", 1000, 2000) } }, format);
            var combo = (NikseComboBox)form.Controls.Find("comboBoxResolution", true).Single();
            Assert.Equal("PAL 16:9 (720x576)", combo.Text);
            var dimensions = new object[] { 0, 0 };
            typeof(ExportPngXml).GetMethod("GetResolution", Private).Invoke(form, dimensions);
            Assert.Equal(720, (int)dimensions[0]); Assert.Equal(576, (int)dimensions[1]);
            Assert.True(form.Controls.Find("ClassicTextLayout", true).Any());
            typeof(ExportPngXml).GetField("_imageProfile", Private).SetValue(form, new ClassicImageLayout
            {
                IsRightToLeft = true, UseAssStyles = false, OverrideAlignment = true, Alignment = ExportAlignment.TopRight,
                OverrideBox = true, BoxType = ExportBoxType.BoxPerLine, BoxColor = "#804080C0",
                BoxPaddingLeft = 11, BoxPaddingRight = 12, BoxPaddingTop = 13, BoxPaddingBottom = 14
            });
            var parameter = MakeParameter(form, 0, 720, 576);
            Assert.Equal("64:45", Read<string>(parameter, "PixelAspect"));
            Assert.True(Read<bool>(parameter, "IsRightToLeft")); Assert.False(Read<bool>(parameter, "UseAssStyles"));
            Assert.Equal(ContentAlignment.TopRight, Read<ContentAlignment>(parameter, "Alignment"));
            Assert.Equal(Color.FromArgb(128, 64, 128, 192), Read<Color>(parameter, "BackgroundColor"));
            Assert.True(Read<bool>(parameter, "BoxSingleLine"));
            Assert.Equal(new[] { 11, 12, 13, 14 }, new[] { Read<int>(parameter, "BoxPaddingLeft"), Read<int>(parameter, "BoxPaddingRight"), Read<int>(parameter, "BoxPaddingTop"), Read<int>(parameter, "BoxPaddingBottom") });
        }

        [Fact]
        public void NativeExport_SortsWorkingCopyAndPreservesSourceCueIdentity()
        {
            var late = new Paragraph("Late", 3000, 4000) { Forced = true };
            var early = new Paragraph("Early", 1000, 2000);
            var subtitle = new Subtitle { Paragraphs = { late, early } };
            using var form = NewForm(subtitle, "BLURAYSUP");
            Assert.Equal("Early", Read<Paragraph>(MakeParameter(form, 0, 1920, 1080), "P").Text);
            Assert.Equal("Late", Read<Paragraph>(MakeParameter(form, 1, 1920, 1080), "P").Text);
            Assert.Same(late, subtitle.Paragraphs[0]); Assert.Same(early, subtitle.Paragraphs[1]);
            Assert.True(late.Forced);
        }

        [Fact]
        public void LegacySup_SortsUnorderedCuesAndComposesOverlapsWithPairedBitmaps()
        {
            var subtitle = new Subtitle { Paragraphs = { new Paragraph("red later", 3000, 6000), new Paragraph("blue first", 1000, 4500) } };
            using var form = NewForm(subtitle, "BLURAYSUP");
            var output = Path.Combine(_folder, "overlap.sup");
            using (var stream = File.Create(output))
                BdSupSaver.SaveBdSup("fixture.srt", subtitle, new IBinaryParagraph[] { new BinaryColor(Color.Red, true), new BinaryColor(Color.Blue, false) }, form, 720, 576, false, stream, new SubRip(), CancellationToken.None);
            var pictures = BluRaySupParser.ParseBluRaySup(output, new StringBuilder());
            Assert.Equal(3, pictures.Count);
            Assert.Equal(new long[] { 90000, 270000, 405000 }, pictures.Select(p => p.StartTime));
            Assert.Equal(new long[] { 270000, 405000, 540000 }, pictures.Select(p => p.EndTime));
            using var first = pictures[0].GetBitmap(); using var overlap = pictures[1].GetBitmap();
            Assert.True(first.GetPixel(10, 10).B > 250); Assert.True(overlap.GetPixel(10, 10).R > 250);
            Assert.False(pictures[0].IsForced); Assert.True(pictures[1].IsForced); Assert.True(pictures[2].IsForced);
            Assert.Equal("red later", subtitle.Paragraphs[0].Text);
        }

        [Fact]
        public void ExportProfile_RoundTripsCompleteLayoutAsValidJson()
        {
            var layout = new ClassicImageLayout { IsRightToLeft = true, UseAssStyles = false, OverrideAlignment = true,
                Alignment = ExportAlignment.MiddleLeft, OverrideBox = true, BoxType = ExportBoxType.BoxPerLine,
                BoxColor = "#C0112233", BoxPaddingLeft = 1, BoxPaddingRight = 2, BoxPaddingTop = 3, BoxPaddingBottom = 4 };
            var profile = new ExportImageSub { FontFamily = "Arial", VideoResolution = "NTSC 4:3 (720x480)",
                TextLayout = JsonConvert.SerializeObject(layout), LineHeight = "0", ImagePrefix = "日本語_", UseFullFrame = "True", FullFrameBackColor = "#000000" };
            foreach (var property in typeof(ExportImageSub).GetProperties().Where(p => p.PropertyType == typeof(string)))
                if (property.GetValue(profile) == null) property.SetValue(profile, "");
            var path = Path.Combine(_folder, "style.export-profile"); Assert.True(profile.Save(path), "profile save");
            JObject.Parse(File.ReadAllText(path));
            var loaded = new ExportImageSub(); Assert.True(loaded.Load(path), "profile load");
            Assert.Equal(profile.TextLayout, loaded.TextLayout);
            var restored = ClassicImageLayout.FromJson(loaded.TextLayout);
            Assert.True(restored.IsRightToLeft); Assert.False(restored.UseAssStyles);
            Assert.Equal(ExportAlignment.MiddleLeft, restored.Alignment); Assert.Equal(ExportBoxType.BoxPerLine, restored.BoxType);
            Assert.Equal(new[] { 1, 2, 3, 4 }, new[] { restored.BoxPaddingLeft, restored.BoxPaddingRight, restored.BoxPaddingTop, restored.BoxPaddingBottom });
            Assert.Equal("NTSC 4:3 (720x480)", loaded.VideoResolution);
            Assert.Throws<ArgumentException>(() => ClassicImageLayout.FromJson("{\"BoxPaddingLeft\":-1}"));
            profile.TextLayout = null; Assert.True(profile.Save(path), "legacy profile has no new layout");
            Assert.True(loaded.Load(path)); Assert.Equal("", loaded.TextLayout);
        }

        [Theory]
        [InlineData(SKColorType.Bgra8888)]
        [InlineData(SKColorType.Rgba8888)]
        public void PremultipliedSupRows_MatchSkiaAcrossAllAlphaValues(SKColorType type)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(256, 3, type, SKAlphaType.Premul));
            for (var a = 0; a < 256; a++)
            {
                bitmap.SetPixel(a, 0, new SKColor(183, 237, 41, (byte)a));
                bitmap.SetPixel(a, 1, new SKColor(7, 84, 253, (byte)a));
                bitmap.SetPixel(a, 2, new SKColor(255, 255, 255, (byte)a));
            }
            var readerType = typeof(BluRaySupPicture).GetNestedType("BitmapRowReader", BindingFlags.NonPublic);
            var reader = Activator.CreateInstance(readerType, bitmap);
            var method = readerType.GetMethod("ReadRow");
            var row = new SKColor[256];
            for (var y = 0; y < 3; y++)
            {
                method.Invoke(reader, new object[] { y, row });
                for (var x = 0; x < 256; x++) Assert.Equal(bitmap.GetPixel(x, y), row[x]);
            }
        }

        [Fact]
        public void HeadlessBdn_SortsAndAppliesStyleOptionsWithoutMutatingSource()
        {
            var subtitle = new Subtitle { Paragraphs = { new Paragraph("late", 3000, 4000), new Paragraph("שלום John", 1000, 2000) { Forced = true } } };
            var output = Path.Combine(_folder, "bdn");
            ClassicImageJob.Export(subtitle, new ClassicImageOptions { Width = 720, Height = 576, FrameRate = 25,
                FontSize = 32, UseAssStyles = false, IsRightToLeft = true, PixelAspect = "64:45",
                Alignment = ExportAlignment.TopLeft, ContentAlignment = ExportContentAlignment.Right, BoxType = ExportBoxType.OneBox,
                BoxColor = "#FF204080", BoxPaddingLeft = 11, BoxPaddingRight = 12, BoxPaddingTop = 13, BoxPaddingBottom = 14 },
                1, output, CancellationToken.None, null).GetAwaiter().GetResult();
            var xml = XDocument.Load(Directory.GetFiles(output, "*.xml").Single());
            var events = xml.Descendants("Event").ToList();
            Assert.Equal(new[] { "00:00:01:00", "00:00:03:00" }, events.Select(e => (string)e.Attribute("InTC")));
            Assert.Equal("true", (string)events[0].Attribute("Forced"));
            var graphic = events[0].Element("Graphic");
            Assert.Equal("30", (string)graphic.Attribute("X")); Assert.Equal("30", (string)graphic.Attribute("Y"));
            using var bitmap = SKBitmap.Decode(Path.Combine(output, graphic.Value));
            Assert.Equal(new SKColor(32, 64, 128, 255), bitmap.GetPixel(1, 1));
            Assert.Equal("late", subtitle.Paragraphs[0].Text);
        }

        [Fact]
        public void CliImageFlags_OverrideSettingsAndRejectInvalidPadding()
        {
            var source = Path.Combine(_folder, "source.srt"); File.WriteAllText(source, "1\n00:00:01,000 --> 00:00:02,000\nשלום John\n", new UTF8Encoding(false));
            var settings = Path.Combine(_folder, "options.json"); File.WriteAllText(settings, "{\"image\":{\"Alignment\":\"BottomRight\",\"BoxPaddingLeft\":0,\"Width\":720,\"Height\":576,\"FrameRate\":25}}", Encoding.UTF8);
            var output = Path.Combine(_folder, "cli-bdn");
            var executable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe");
            RunCli(executable, new[] { source, "bdn-image", "--settings:" + settings, "--output-filename:" + output,
                "--right-to-left", "--use-assa-styles:false", "--alignment:top-left", "--content-alignment:right",
                "--box-type:one-box", "--box-padding:11,12,13,14", "--background-color:#FF204080", "--pixel-aspect:64:45", "--json" }, true);
            var xml = XDocument.Load(Directory.GetFiles(output, "*.xml").Single());
            Assert.Equal("30", (string)xml.Descendants("Graphic").First().Attribute("Y"));
            var invalid = RunCli(executable, new[] { source, "bdn-image", "--output-filename:" + Path.Combine(_folder, "invalid"), "--box-padding:-1", "--json" }, false);
            Assert.Contains("padding", invalid.ToLowerInvariant());
            Assert.False(Directory.Exists(Path.Combine(_folder, "invalid")));
        }

        private static string RunCli(string executable, string[] args, bool success)
        {
            using var process = Process.Start(new ProcessStartInfo(executable, string.Join(" ", args.Select(a => "\"" + a + "\"")))
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
            var stdout = process.StandardOutput.ReadToEnd(); var stderr = process.StandardError.ReadToEnd();
            Assert.True(process.WaitForExit(30000), "CLI timed out");
            Assert.Equal(success, process.ExitCode == 0);
            Assert.True(stdout.Length + stderr.Length > 0);
            return stdout + stderr;
        }

        [Fact]
        public void CliAssLayoutResolution_PreservesIndependentPlayAndLayoutSizes()
        {
            var source = Path.Combine(_folder, "input.srt");
            File.WriteAllText(source, "1\n00:00:01,000 --> 00:00:02,000\nHello\n", new UTF8Encoding(false));
            var output = Path.Combine(_folder, "layout.ass");
            RunCli(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe"), new[] { source, "ass",
                "--output-filename:" + output, "--resolution:720x576", "--layout-resolution:1024x576", "--json" }, true);
            var saved = new Subtitle(); new AdvancedSubStationAlpha().LoadSubtitle(saved, File.ReadAllLines(output).ToList(), output);
            Assert.True(AdvancedSubStationAlpha.TryGetLayoutResolution(saved.Header, out var width, out var height));
            Assert.Equal(1024, width); Assert.Equal(576, height);
            Assert.Equal("720", AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", saved.Header));
            var invalid = RunCli(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seconv.exe"), new[] { source, "ass",
                "--output-filename:" + Path.Combine(_folder, "invalid.ass"), "--layout-resolution:0x576", "--json" }, false);
            Assert.Contains("layout resolution", invalid.ToLowerInvariant());
        }

        private static object MakeParameter(ExportPngXml form, int index, int width, int height) =>
            typeof(ExportPngXml).GetMethod("MakeMakeBitmapParameter", Private).Invoke(form, new object[] { index, width, height });

        private static T Read<T>(object value, string property) => (T)value.GetType().GetProperty(property).GetValue(value);

        private static ExportPngXml NewForm(Subtitle subtitle, string exportType)
        {
            var form = new ExportPngXml();
            typeof(ExportPngXml).GetMethod("Initialize", Private).Invoke(form, new object[] { subtitle, new SubRip(), exportType, "fixture.srt", null, null });
            return form;
        }

        private sealed class BinaryColor : IBinaryParagraph
        {
            private readonly Color _color;
            public bool IsForced { get; }
            public BinaryColor(Color color, bool forced) { _color = color; IsForced = forced; }
            public Bitmap GetBitmap() { var bitmap = new Bitmap(60, 30); using (var graphics = Graphics.FromImage(bitmap)) graphics.Clear(_color); return bitmap; }
        }
    }
}
