using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests
{
    public sealed class Classic55OcrNativeRegressionTests
    {
        [Fact]
        public void PngAndNocrMatchPointColorsKeepArgbChannelOrder()
        {
            var expected = new[] { Color.FromArgb(255, 245, 12, 65), Color.FromArgb(151, 5, 210, 33), Color.FromArgb(0, 0, 0, 0), Color.White, Color.Black };
            using var bitmap = new Bitmap(expected.Length, 1);
            for (var x = 0; x < expected.Length; x++) bitmap.SetPixel(x, 0, expected[x]);
            using var stream = new MemoryStream(); bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png); stream.Position = 0;
            using var decoded = new Bitmap(stream); var nocr = new NikseBitmap(decoded);
            for (var x = 0; x < expected.Length; x++) Assert.Equal(expected[x].ToArgb(), nocr.GetPixel(x, 0).ToArgb());
        }

        [Fact]
        public void AltGrZAndYDoNotConsumeInputOrChangeDrawingState()
        {
            using var form = new VobSubOcrNOcrCharacter(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var draw = typeof(VobSubOcrNOcrCharacter).GetField("_drawLineOn", flags); draw.SetValue(form, true);
            var handler = typeof(VobSubOcrNOcrCharacter).GetMethod("VobSubOcrNOcrCharacter_KeyDown", flags);
            foreach (var code in new[] { Keys.Z, Keys.Y })
            {
                var key = new KeyEventArgs(Keys.Control | Keys.Alt | code); handler.Invoke(form, new object[] { form, key });
                Assert.False(key.SuppressKeyPress); Assert.True((bool)draw.GetValue(form));
            }
            var italic = (CheckBox)typeof(VobSubOcrNOcrCharacter).GetField("checkBoxItalic", flags).GetValue(form); var before = italic.Checked;
            var shortcut = new KeyEventArgs(Keys.Control | Keys.I); handler.Invoke(form, new object[] { form, shortcut }); Assert.True(shortcut.SuppressKeyPress); Assert.NotEqual(before, italic.Checked);
        }

        [Fact]
        public void PgsPreviewUsesNativeZoomAndGrowsWithWindow()
        {
            using var form = new VobSubOcr(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var picture = (PictureBox)typeof(VobSubOcr).GetField("pictureBoxSubtitleImage", flags).GetValue(form);
            Assert.Equal(PictureBoxSizeMode.Zoom, picture.SizeMode); form.CreateControl(); form.PerformLayout();
            var width = picture.Width; var height = picture.Height; form.Size = new Size(form.Width + 240, form.Height + 180); form.PerformLayout();
            typeof(VobSubOcr).GetMethod("VobSubOcr_Resize", flags).Invoke(form, new object[] { form, EventArgs.Empty }); form.PerformLayout();
            Assert.True(picture.Width > width); Assert.True(picture.Height > height);
        }

        [Fact]
        public void ItalicNumberSpacesDoNotBreakGenuineWordSpaces()
        {
            NOcrChar Glyph(string text) => new NOcrChar(text) { Italic = true, ImageSplitterItem = new ImageSplitterItem(0, 0, new NikseBitmap(10, 30)) };
            NOcrChar Gap(int pixels) => new NOcrChar(" ") { ImageSplitterItem = new ImageSplitterItem(" ") { SpacePixels = pixels } };
            Assert.Equal("18", string.Concat(NOcrSpaceDetector.RemoveFalseSpacesInNumbers(new List<NOcrChar> { Glyph("1"), Gap(12), Glyph("8") }, 9).Select(c => c.Text)));
            Assert.Equal("1 в", string.Concat(NOcrSpaceDetector.RemoveFalseSpacesInNumbers(new List<NOcrChar> { Glyph("1"), Gap(14), Glyph("в") }, 12).Select(c => c.Text)));
        }
    }
}
