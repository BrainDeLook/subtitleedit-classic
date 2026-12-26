using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests;

public sealed class Classic55Rc1EditorTests
{
    [Fact]
    public void OriginalFollowsAnOffsetAndDoesNotReuseARowForADrawing()
    {
        var working = Enumerable.Range(0, 10).Select(i => new Paragraph("Localized", 3000 * i, 3000 * i + 1200)).ToList();
        var original = Enumerable.Range(0, 10).Select(i => new Paragraph("Original", 3000 * i + 900, 3000 * i + 2100)).ToList();
        working.Insert(6, new Paragraph(@"{\p1}m 0 0 l 10 5{\p0}", 18000, 19200));
        var matches = ClassicOriginalAligner.Align(working, original);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, -1, 6, 7, 8, 9 }, matches);
    }

    [Fact]
    public void ExactTextAndDrawingsAtTheSameTimeKeepTheirOwnOriginal()
    {
        var text = new Paragraph("Text", 500, 3000);
        var drawing = new Paragraph(@"{\p1}m 0 0 l 10 5{\p0}", 500, 3000);
        Assert.Equal(new[] { 1, 0 }, ClassicOriginalAligner.Align(new[] { text, drawing }, new[] { drawing, text }.ToList()));
    }

    [Fact]
    public void QualityReportFindsZeroDurationAndTwoTyposWithoutTreatingEllipsisAsATypo()
    {
        var subtitle = new Subtitle();
        subtitle.Paragraphs.Add(new Paragraph("<i>Is  this??</i>", 500, 500));
        subtitle.Paragraphs.Add(new Paragraph("Wait...", 1500, 2500));
        var errors = ClassicErrorReport.Analyze(subtitle, new SubRip());
        Assert.Contains(errors, x => x.Number == 1 && x.Type == ClassicLineErrorType.ZeroDuration);
        Assert.Contains(errors, x => x.Number == 1 && x.Type == ClassicLineErrorType.DoubleSpace);
        Assert.Contains(errors, x => x.Number == 1 && x.Type == ClassicLineErrorType.DoublePunctuation);
        Assert.DoesNotContain(errors, x => x.Number == 2 && x.Type == ClassicLineErrorType.DoublePunctuation);
    }

    [Fact]
    public void AssFontOverridesAffectTheMeasuredWidthAcrossHardBreaks()
    {
        var text = "Four broad words";
        var unstyled = TextWidth.WidestLine(text, null, null);
        var scaled = TextWidth.WidestLine(@"{\fscx50}" + text + @"\N" + text, null, null);
        Assert.Equal((double)unstyled / 2, scaled, 1);
        Assert.Equal(unstyled, TextWidth.WidestLine(@"{\fscx50}" + text + @"\N{\r}" + text, null, null));
    }

    [Fact]
    public void BookmarkColorsMigrateAndTheLastColorSurvivesPersistence()
    {
        var settings = ClassicEditor55Settings.FileName;
        var previous = File.Exists(settings) ? File.ReadAllBytes(settings) : null;
        try
        {
            File.WriteAllText(settings, "{\"BookmarkColors\":[10,20,30]}");
            var colors = ClassicEditor55Settings.Load().BookmarkColors;
            Assert.Equal(Paragraph.BookmarkColorCount, colors.Length);
            Assert.Equal(new[] { 10, 20, 30 }, colors.Take(3));
            var subtitle = new Subtitle();
            var cue = new Paragraph("Line", 100, 1000) { Bookmark = "Purple", BookmarkColor = 5 };
            subtitle.Paragraphs.Add(cue);
            var document = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"bookmark-{Guid.NewGuid():N}.srt");
            var store = new BookmarkPersistence(subtitle, document);
            store.Save();
            try
            {
                cue.Bookmark = null;
                cue.BookmarkColor = 0;
                store.Load();
                Assert.Equal(5, cue.BookmarkColor);
                using var dialog = new BookmarkAdd(cue);
                Assert.Equal(5, dialog.BookmarkColor);
            }
            finally
            {
                File.Delete(document + ".SE.bookmarks");
            }
        }
        finally
        {
            if (previous == null) File.Delete(settings); else File.WriteAllBytes(settings, previous);
        }
    }

    [Fact]
    public void BackingUpAnUntitledOriginalDoesNotReplaceTheWorkingSubtitle()
    {
        var local = new Subtitle();
        local.Paragraphs.Add(new Paragraph("Working text", 0, 1000));
        var original = new Subtitle();
        original.Paragraphs.Add(new Paragraph("Original text", 0, 1000));
        var format = new SubRip();
        var now = new DateTime(2060, 1, 1, 3, 4, 5, DateTimeKind.Local);
        var mainFile = Path.Combine(Configuration.AutoBackupDirectory, "2060-01-01_03-04-05_Untitled.srt");
        var originalFile = Path.Combine(Configuration.AutoBackupDirectory, "2060-01-01_03-04-05_Untitled_original.srt");
        try
        {
            Assert.True(RestoreAutoBackup.SaveAutoBackup(local, format, local.ToText(format), now));
            Assert.True(RestoreAutoBackup.SaveAutoBackup(original, format, original.ToText(format), now, original: true));
            Assert.Contains("Working text", File.ReadAllText(mainFile));
            Assert.Contains("Original text", File.ReadAllText(originalFile));
        }
        finally
        {
            File.Delete(mainFile);
            File.Delete(originalFile);
        }
    }

    [Fact]
    public void EmbeddedLatinOcrContainsBothRaisedRingCharacters()
    {
        using var stream = typeof(NOcrDb).Assembly.GetManifestResourceStream("ClassicNOcrBase.Latin.nocr");
        Assert.NotNull(stream);
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"ring-{Guid.NewGuid():N}.nocr");
        try
        {
            using (var file = File.Create(path)) stream.CopyTo(file);
            var database = new NOcrDb(path);
            Assert.Contains(database.OcrCharacters, entry => entry.Text == "°");
            Assert.Contains(database.OcrCharacters, entry => entry.Text == "º");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
