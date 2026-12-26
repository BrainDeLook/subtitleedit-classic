using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Classic54Tests;

public sealed class Classic55Beta17OcrTests
{
    [Theory]
    [InlineData(12)]
    [InlineData(54)]
    [InlineData(61)]
    public void LargeAccentStaysWithItsGlyph(int minLineHeight)
    {
        var bitmap = new NikseBitmap(700, 137);
        Draw(bitmap, 26, 0, 20, 14);
        Draw(bitmap, 0, 21, 78, 79);
        Draw(bitmap, 112, 25, 30, 75);
        Draw(bitmap, 148, 43, 34, 57);
        Draw(bitmap, 186, 43, 56, 57);

        var glyphs = ClassicNOcrBitmap.Split(bitmap, 12, false, true, minLineHeight, true);
        var first = glyphs.First(glyph => glyph.NikseBitmap != null);
        Assert.Equal(0, first.Y);
        Assert.Equal(100, first.NikseBitmap.Height);
        Assert.Equal(1, GlyphLineCount(glyphs));
    }

    [Fact]
    public void LargeIDotStaysWithItsStem()
    {
        var bitmap = new NikseBitmap(700, 157);
        Draw(bitmap, 0, 22, 54, 64);
        Draw(bitmap, 60, 22, 56, 64);
        Draw(bitmap, 222, 0, 12, 16);
        Draw(bitmap, 222, 19, 12, 67);
        Draw(bitmap, 246, 22, 58, 64);

        var glyphs = ClassicNOcrBitmap.Split(bitmap, 12, false, true, 54, true);
        var letter = Assert.Single(glyphs.Where(glyph => glyph.NikseBitmap != null && glyph.X >= 221 && glyph.X <= 223));
        Assert.Equal(86, letter.NikseBitmap.Height);
        Assert.Equal(1, GlyphLineCount(glyphs));
    }

    [Fact]
    public void DistantPunctuationStillFormsASeparateLine()
    {
        var bitmap = new NikseBitmap(700, 220);
        Draw(bitmap, 0, 0, 12, 12);
        Draw(bitmap, 20, 0, 12, 12);
        Draw(bitmap, 40, 0, 12, 12);
        Draw(bitmap, 0, 50, 60, 86);
        Draw(bitmap, 80, 72, 56, 64);

        Assert.Equal(2, GlyphLineCount(ClassicNOcrBitmap.Split(bitmap, 12, false, true, 25, true)));
    }

    [Theory]
    [InlineData(ForcedCuesMode.All, true, "all")]
    [InlineData(ForcedCuesMode.Only, true, "forced")]
    [InlineData(ForcedCuesMode.Both, true, "all,forced")]
    [InlineData(ForcedCuesMode.All, false, "all")]
    [InlineData(ForcedCuesMode.Only, false, "")]
    [InlineData(ForcedCuesMode.Both, false, "all")]
    public void BatchWritesRequestedVariantsFromTheSameRecognition(ForcedCuesMode mode, bool hasForced, string expected)
    {
        var source = new Subtitle { Header = "header" };
        source.Paragraphs.Add(new Paragraph("First", 1000, 2000) { Number = 1 });
        source.Paragraphs.Add(new Paragraph("Second", 3000, 4000) { Number = 2, Forced = hasForced });
        var called = new List<string>();
        using var batch = new BatchConvert(SystemIcons.Application);
        using var cancellation = new CancellationTokenSource();
        typeof(BatchConvert).GetField("_cancellationTokenSource", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(batch, cancellation);
        var parameter = new BatchConvert.ThreadDoWorkParameter(false, false, false, false, false, false,
            default, null, source, null, null, null, null, null, null, null) { ForcedCues = mode };
        var write = new Func<Subtitle, bool, bool>((subtitle, forced) =>
        {
            called.Add(forced ? "forced" : "all");
            if (forced)
            {
                var cue = Assert.Single(subtitle.Paragraphs);
                Assert.Equal("header", subtitle.Header);
                Assert.Equal("Second", cue.Text);
                Assert.Equal(3000d, cue.StartTime.TotalMilliseconds);
                Assert.Equal(1, cue.Number);
                Assert.True(cue.Forced);
                cue.Text = "Saved copy";
            }

            return true;
        });

        var save = typeof(BatchConvert).GetMethod("SaveClassicForcedCuesOutputs", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.Equal(expected.Length > 0, (bool)save.Invoke(batch, new object[] { parameter, write }));
        Assert.Equal(expected, string.Join(",", called));
        Assert.Equal("Second", source.Paragraphs[1].Text);
    }

    [Fact]
    public void ForcedSuffixPreservesLanguageAndKeepsBothOutputsDistinct()
    {
        Assert.Equal("movie.en.forced.srt", ForcedCuesOutput.AddFileSuffix("movie.en.srt"));
        Assert.Equal("movie.en.forced.srt", ForcedCuesOutput.AddFileSuffix("movie.en.forced.srt"));
        Assert.Equal("movie.en.forced.forced.srt", ForcedCuesOutput.AddFileSuffix("movie.en.forced.srt", appendEvenIfPresent: true));
    }

    [Fact]
    public void BdnFlagsSurviveOcrAndTheBadgeCountsTheOriginalTrack()
    {
        var directory = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var image = Path.Combine(directory, "cue.png");
            using (var bitmap = new Bitmap(100, 50))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.FillRectangle(Brushes.White, 10, 10, 70, 30);
                bitmap.Save(image, ImageFormat.Png);
            }

            var source = new Subtitle { FileName = Path.Combine(directory, "source.xml") };
            source.Paragraphs.Add(new Paragraph("cue.png", 1000, 2000));
            source.Paragraphs.Add(new Paragraph("cue.png", 3000, 4000) { Forced = true });
            using var ocr = new VobSubOcr();
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(VobSubOcr).GetMethod("Initialize", privateInstance, null,
                new[] { typeof(Subtitle), typeof(Nikse.SubtitleEdit.Core.Settings.VobSubOcrSettings), typeof(bool) }, null)
                .Invoke(ocr, new object[] { source, Configuration.Settings.VobSubOcr, false });
            var shown = typeof(VobSubOcr).GetMethod("FormVobSubOcr_Shown", privateInstance);
            shown.Invoke(ocr, new object[] { ocr, EventArgs.Empty });
            Assert.False(ocr.GetIsForced(0));
            Assert.True(ocr.GetIsForced(1));
            Assert.True(ocr.SubtitleFromOcr.Paragraphs[1].Forced);

            var badge = (Label)Assert.Single(ocr.Controls.Find("forcedCueCount", true));
            Assert.Contains("1", badge.Text);
            var forcedOnly = (CheckBox)Assert.Single(ocr.Controls.Find("checkBoxShowOnlyForced", true));
            forcedOnly.Checked = true;
            Assert.True(Assert.Single(ocr.SubtitleFromOcr.Paragraphs).Forced);
            Assert.Contains("1", badge.Text);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static int GlyphLineCount(IReadOnlyList<ImageSplitterItem> glyphs)
    {
        var lines = 0;
        var hasLetters = false;
        foreach (var glyph in glyphs)
        {
            if (glyph.SpecialCharacter == Environment.NewLine)
            {
                lines += hasLetters ? 1 : 0;
                hasLetters = false;
            }
            else if (glyph.NikseBitmap != null)
            {
                hasLetters = true;
            }
        }

        return lines + (hasLetters ? 1 : 0);
    }

    private static void Draw(NikseBitmap bitmap, int x, int y, int width, int height)
    {
        for (var row = y; row < y + height; row++)
        for (var column = x; column < x + width; column++)
        {
            bitmap.SetPixel(column, row, Color.White);
        }
    }
}
