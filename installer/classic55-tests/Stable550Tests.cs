using System.Drawing;
using Nikse.SubtitleEdit.Core.VobSub;
using Nikse.SubtitleEdit.Logic.ClassicExport;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public class Stable550Tests
{
    [Fact]
    public void TrackCacheSurvivesInvalidLinesAndEdits()
    {
        var video = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mkv");
        var data = new byte[150000];
        new Random(Guid.NewGuid().GetHashCode()).NextBytes(data);
        File.WriteAllBytes(video, data);
        try
        {
            ShotChangeHelper.SaveShotChanges(video, new List<double> { 1 });
            var file = Directory.GetFiles(Configuration.ShotChangesDirectory, "*_" + Path.GetFileNameWithoutExtension(video).Substring(0, 25) + ".shotchanges").Single();
            var other = Path.Combine(Path.GetDirectoryName(file), Path.GetFileName(file).Replace("_", "_2_"));
            File.WriteAllText(other, "2.1\nbad\nNaN\n0.7\nInfinity");
            Assert.True(ShotChangeHelper.FromDisk(video, 2).SequenceEqual(new[] { 0.7, 2.1 }));
            ShotChangeHelper.SaveShotChanges(video, new List<double> { 3 }, 2);
            Assert.Equal(3d, ShotChangeHelper.FromDisk(video, 2).Single());
            ShotChangeHelper.DeleteShotChanges(video);
            Assert.Empty(ShotChangeHelper.FromDisk(video, 2));
        }
        finally
        {
            ShotChangeHelper.DeleteShotChanges(video);
            File.Delete(video);
        }
    }

    [Fact]
    public void ZoomCentersPausedPlayheadOnlyWhenEnabled()
    {
        using var v = new AudioVisualizer { Width = 300, WavePeaks = new WavePeakData(30, new WavePeak[6000]), Locked = true };
        typeof(AudioVisualizer).GetField("_currentVideoPositionSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(v, 40d);
        v.CenterZoomWhenPaused = true;
        v.ZoomFactor = 2;
        Assert.Equal(37.5, v.StartPositionSeconds, 2);
        v.CenterZoomWhenPaused = false;
        v.ZoomFactor = 3;
        Assert.Equal(37.5, v.StartPositionSeconds, 2);
    }

    [Fact]
    public void TimingColumnOnlyScrollsOnOverflow()
    {
        using var host = new Form { Left = -25000, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual };
        var layer = new NumericUpDown { Top = 115, Width = 75 };
        using var viewport = (Panel)Activator.CreateInstance(typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.TimingViewport"), 184, 90, new Control[] { layer });
        host.Controls.Add(viewport);
        host.Show();
        host.PerformLayout();
        Assert.True(viewport.VerticalScroll.Visible);
        viewport.Height = 180;
        Assert.False(viewport.VerticalScroll.Visible);
        Assert.Equal(115, layer.Top);
    }

    [Fact]
    public void HelpOnlyHandlesKnownDialogs()
    {
        var method = typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.ClassicDialogHelp").GetMethod("Topic", BindingFlags.Static | BindingFlags.NonPublic);
        string Topic(string name) => (string)method.Invoke(null, new object[] { name });
        Assert.Equal("edit.html#go-to-line-number", Topic("GoToLine"));
        Assert.Null(Topic("Main"));
    }

    [Fact]
    public void UnoutlinedPattern_WithDetachedMark_DoesNotDisappear()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var bitmap = new Bitmap(80, 48))
            using (var canvas = Graphics.FromImage(bitmap))
            using (var paint = new SolidBrush(Color.White))
            using (var writer = new DvdSupWriter(path, 720, 576, 10, 10, Color.White, Color.Black, false))
            {
                canvas.Clear(Color.Transparent);
                canvas.FillRectangle(paint, 20, 8, 40, 32);
                paint.Color = Color.Black;
                canvas.FillRectangle(paint, 64, 10, 2, 2);
                writer.WriteParagraph(new Paragraph("", 1000, 3000), bitmap, ContentAlignment.BottomCenter);
            }

            var header = Assert.Single(SpHeader.ReadFile(path));
            using var image = header.Picture.GetDvdSupBitmap();
            Assert.Equal(Color.White.ToArgb(), image.GetPixel(image.Width / 2, image.Height / 2).ToArgb());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingleCue_DetectsStreamAndReadsEnclosedFill(bool swapped)
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var bitmap = new Bitmap(80, 48))
            using (var canvas = Graphics.FromImage(bitmap))
            using (var paint = new SolidBrush(Color.Black))
            using (var writer = new DvdSupWriter(path, 720, 576, 10, 10,
                       swapped ? Color.Black : Color.White, swapped ? Color.White : Color.Black, false))
            {
                canvas.Clear(Color.Transparent);
                canvas.FillRectangle(paint, 20, 8, 40, 32);
                paint.Color = Color.White;
                canvas.FillRectangle(paint, 24, 12, 32, 24);
                writer.WriteParagraph(new Paragraph("", 1000, 3000), bitmap, ContentAlignment.BottomCenter);
            }

            Assert.True(FileUtil.IsSpDvdSup(path));
            var header = Assert.Single(SpHeader.ReadFile(path));
            using var image = header.Picture.GetDvdSupBitmap();
            var center = image.Width / 2;
            Assert.Equal(Color.White.ToArgb(), image.GetPixel(center, image.Height / 2).ToArgb());
            Assert.Equal(Color.Black.ToArgb(), image.GetPixel(center + 18, image.Height / 2).ToArgb());

            using (var stream = File.OpenWrite(path))
            {
                stream.SetLength(stream.Length - 1);
            }

            Assert.False(FileUtil.IsSpDvdSup(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
    [Theory]
    [InlineData("ll arrive. lls partent.", "Il arrive. Ils partent.")]
    [InlineData("-ll arrive.", "-Il arrive.")]
    [InlineData("<i>-ll arrive.</i>", "<i>-Il arrive.</i>")]
    [InlineData("qu'il arrive", "qu'il arrive")]
    [InlineData("lmpossible en lnde et en l'ltalie", "Impossible en Inde et en l'Italie")]
    [InlineData("I'université, ce jour-Ià", "l'université, ce jour-là")]
    [InlineData("I'll look at l'Italie", "I'll look at l'Italie")]
    [InlineData("Ou'est-ce que tu fais ?", "Qu'est-ce que tu fais ?")]
    [InlineData("d’oû il vient", "d’où il vient")]
    [InlineData("à 15h3O.", "à 15h30.")]
    [InlineData("Ou alors, le coût à 15h30.", "Ou alors, le coût à 15h30.")]
    public void FixesFrenchLookalikes(string input, string expected)
    {
        using var rules = new Nikse.SubtitleEdit.Logic.VideoOcr.ClassicVideoOcrRules("fra");
        var subtitle = new Subtitle();
        subtitle.Paragraphs.Add(new Paragraph(input, 0, 1000));
        Assert.Equal(expected, rules.ReplaceList.FixOcrErrorViaLineReplaceList(input, subtitle, 0));
    }
}
