using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.Ocr;

namespace Classic54Tests
{
    public class Classic55FormatsBeta8Tests : IDisposable
    {
        private readonly string _root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta8-format-fixture-" + Guid.NewGuid().ToString("N"));

        [Fact]
        public void LayoutResolutionPreservesUnrelatedHeaderAndPlayRes()
        {
            var header = AdvancedSubStationAlpha.DefaultHeader.Replace("[Script Info]", "[Script Info]\r\nCustom Field: keep\r\nYCbCr Matrix: custom.matrix");
            var updated = AdvancedSubStationAlpha.SetLayoutResolution(header, 1920, 1080);
            Assert.True(AdvancedSubStationAlpha.TryGetLayoutResolution(updated, out var width, out var height));
            Assert.Equal(1920, width);
            Assert.Equal(1080, height);
            Assert.Equal(AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", header), AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", updated));
            Assert.Contains("Custom Field: keep", updated);
            Assert.Contains("YCbCr Matrix: custom.matrix", updated);
        }

        [Fact]
        public void LayoutResolutionDoesNotReplaceAValidStylesSection()
        {
            var header = "[Script Info]\r\nTitle: retain\r\nPlayResX: 640\r\nPlayResY: 480\r\n[v4+ styles]\r\nCustom: retain too";
            var updated = AdvancedSubStationAlpha.SetLayoutResolution(header, 720, 576);
            Assert.Contains("Title: retain", updated);
            Assert.Contains("Custom: retain too", updated);
            Assert.True(AdvancedSubStationAlpha.TryGetLayoutResolution(updated, out _, out _));
        }

        [Theory]
        [InlineData(0, 1080)]
        [InlineData(1920, -1)]
        [InlineData(0, 0)]
        public void InvalidLayoutPairRemovesBothTags(int width, int height)
        {
            var header = AdvancedSubStationAlpha.SetLayoutResolution(AdvancedSubStationAlpha.DefaultHeader, 1920, 1080);
            var updated = AdvancedSubStationAlpha.SetLayoutResolution(header, width, height);
            Assert.False(AdvancedSubStationAlpha.TryGetLayoutResolution(updated, out _, out _));
            Assert.DoesNotContain("LayoutResX:", updated);
            Assert.DoesNotContain("LayoutResY:", updated);
        }

        [Fact]
        public void LayoutAspectResamplingKeepsVerticalUnits()
        {
            Assert.Equal((1920, 1080), AdvancedSubStationAlpha.GetLayoutResolutionAfterResample(1920, 1080, 1280, 720, 1920, 1080));
            Assert.Equal((960, 480), AdvancedSubStationAlpha.GetLayoutResolutionAfterResample(720, 480, 640, 480, 1920, 1080));
            Assert.Equal((1024, 576), AdvancedSubStationAlpha.GetDisplayResolution(720, 576, 16.0 / 9));
            Assert.Equal((720, 576), AdvancedSubStationAlpha.GetDisplayResolution(720, 576, double.NaN));
        }

        [Fact]
        public void PropertiesCancelDoesNotCreateAHeader()
        {
            var subtitle = new Subtitle();
            var original = subtitle.Header;
            using (var form = new AssaProperties(subtitle, null, null, null))
                Invoke(form, "buttonCancel_Click");
            Assert.Equal(original, subtitle.Header);
        }

        [Fact]
        public void PropertiesWriteLayoutAndCustomMatrixWithoutLosingStyles()
        {
            var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader };
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(subtitle.Header);
            using (var form = new AssaProperties(subtitle, null, null, null))
            {
                Field<NumericUpDown>(form, "_layoutWidth").Value = 1920;
                Field<NumericUpDown>(form, "_layoutHeight").Value = 1080;
                Field<ComboBox>(form, "_matrix").Text = "custom.matrix";
                Invoke(form, "buttonOK_Click");
                Assert.Equal(DialogResult.OK, form.DialogResult);
            }
            Assert.True(AdvancedSubStationAlpha.TryGetLayoutResolution(subtitle.Header, out var width, out var height));
            Assert.Equal((1920, 1080), (width, height));
            Assert.Equal("custom.matrix", AdvancedSubStationAlpha.GetTagValueFromHeader("YCbCr Matrix", "[Script Info]", subtitle.Header));
            Assert.Equal(styles.Count, AdvancedSubStationAlpha.GetSsaStylesFromHeader(subtitle.Header).Count);
        }

        [Fact]
        public void PropertiesLayoutLeavesButtonsAndAllNewControlsVisible()
        {
            using (var form = new AssaProperties(new Subtitle { Header = AdvancedSubStationAlpha.DefaultHeader }, null, null, null))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-10000, -10000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                var options = Field<GroupBox>(form, "groupBoxOptions");
                var resolution = Field<GroupBox>(form, "groupBoxResolution");
                var ok = Field<Button>(form, "buttonOK");
                Assert.True(options.Bottom <= ok.Top, "options overlap OK");
                Assert.True(resolution.Bottom <= options.Top, "resolution overlaps options");
                foreach (var control in new Control[] { Field<NumericUpDown>(form, "_layoutWidth"), Field<NumericUpDown>(form, "_layoutHeight"), Field<ComboBox>(form, "_matrix") })
                    Assert.True(control.Parent.ClientRectangle.Contains(control.Bounds), control.Name + " clipped");
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                    bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assa-properties-beta8.png"));
                }
                form.Close();
            }
        }

        [Fact]
        public void ResamplerUpdatesPlayResLayoutAndOverridePositionsTogether()
        {
            var subtitle = new Subtitle { Header = AdvancedSubStationAlpha.SetLayoutResolution(AdvancedSubStationAlpha.DefaultHeader, 640, 480) };
            subtitle.Header = AdvancedSubStationAlpha.AddTagToHeader("PlayResX", "PlayResX: 640", "[Script Info]", subtitle.Header);
            subtitle.Header = AdvancedSubStationAlpha.AddTagToHeader("PlayResY", "PlayResY: 480", "[Script Info]", subtitle.Header);
            subtitle.Paragraphs.Add(new Paragraph("{\\pos(320,240)}Test", 1000, 2000));
            using (var form = new ResolutionResampler(subtitle, null, new VideoInfo { Width = 1920, Height = 1080 }, false))
            {
                Field<CheckBox>(form, "checkBoxPosition").Checked = true;
                Invoke(form, "buttonOK_Click");
                Assert.Equal(DialogResult.OK, form.DialogResult);
            }
            Assert.Equal("1920", AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResX", "[Script Info]", subtitle.Header));
            Assert.Equal("1080", AdvancedSubStationAlpha.GetTagValueFromHeader("PlayResY", "[Script Info]", subtitle.Header));
            Assert.True(AdvancedSubStationAlpha.TryGetLayoutResolution(subtitle.Header, out var width, out var height));
            Assert.Equal((853, 480), (width, height));
            Assert.Contains("\\pos(960,540)", subtitle.Paragraphs[0].Text);
        }

        [Fact]
        public void TesseractUpgradeRetainsExistingDictionaryAndStampsVersion()
        {
            Directory.CreateDirectory(Path.Combine(_root, "tessdata"));
            File.WriteAllText(Path.Combine(_root, "tesseract.exe"), "old runtime");
            File.WriteAllText(Path.Combine(_root, "tessdata", "rus.traineddata"), "user dictionary");
            File.WriteAllText(Path.Combine(_root, "version.txt"), "5.5.4");
            Assert.True(DownloadTesseract5.IsOutdated(_root));
            using (var archive = Archive("tesseract.exe", "new runtime", "tessdata/rus.traineddata", "replacement", "tessdata/eng.traineddata", "new dictionary"))
                Install(archive, Hash(archive));
            Assert.Equal("new runtime", File.ReadAllText(Path.Combine(_root, "tesseract.exe")));
            Assert.Equal("user dictionary", File.ReadAllText(Path.Combine(_root, "tessdata", "rus.traineddata")));
            Assert.Equal("new dictionary", File.ReadAllText(Path.Combine(_root, "tessdata", "eng.traineddata")));
            Assert.Equal("5.5.5", File.ReadAllText(Path.Combine(_root, "version.txt")));
            Assert.False(DownloadTesseract5.IsOutdated(_root));
        }

        [Fact]
        public void TesseractRejectsBadDigestBeforeChangingInstalledFiles()
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(Path.Combine(_root, "tesseract.exe"), "old runtime");
            using (var archive = Archive("tesseract.exe", "new runtime"))
            {
                var failure = Assert.Throws<TargetInvocationException>(() => Install(archive, new string('0', 64)));
                Assert.True(failure.InnerException is InvalidDataException);
            }
            Assert.Equal("old runtime", File.ReadAllText(Path.Combine(_root, "tesseract.exe")));
            Assert.False(File.Exists(Path.Combine(_root, "version.txt")));
        }

        [Theory]
        [InlineData("../escaped-beta8.txt")]
        [InlineData("..\\escaped-beta8.txt")]
        public void TesseractRejectsTraversalBeforeCreatingInstallation(string entry)
        {
            using (var archive = Archive("tesseract.exe", "runtime", entry, "escape"))
            {
                var hash = Hash(archive);
                var failure = Assert.Throws<TargetInvocationException>(() => Install(archive, hash));
                Assert.True(failure.InnerException is InvalidDataException);
            }
            Assert.False(Directory.Exists(_root));
        }

        private void Install(MemoryStream archive, string hash) => typeof(DownloadTesseract5).GetMethod("InstallArchive", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { archive, _root, hash });
        private static T Field<T>(object instance, string name) => (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
        private static void Invoke(object instance, string name) => instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, new object[] { null, EventArgs.Empty });
        private static MemoryStream Archive(params string[] entries)
        {
            var result = new MemoryStream();
            using (var zip = new ZipArchive(result, ZipArchiveMode.Create, true))
                for (var index = 0; index < entries.Length; index += 2)
                    using (var writer = new StreamWriter(zip.CreateEntry(entries[index]).Open())) writer.Write(entries[index + 1]);
            result.Position = 0;
            return result;
        }
        private static string Hash(MemoryStream archive)
        {
            archive.Position = 0;
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", "");
        }
        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }
    }
}
