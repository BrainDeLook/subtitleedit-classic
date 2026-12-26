using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;

namespace Classic54Tests;

public sealed class Classic55Rc5Tests
{
    [Fact]
    public void FilenameKeepsTitleFormatAndAccessibilityLabels()
    {
        Assert.Equal("This.Is.It-fr-HI.commentary", SubtitleFileNameLanguage.Parse("This.Is.It-EN-HI.commentary", true, 10).ForTranslation("fr"));
        Assert.Equal("Film.ru-HI.sdh", SubtitleFileNameLanguage.Parse("Film.German-HI.sdh", true).ForTranslation("ru"));
        Assert.Equal("This.Is.It-fr", SubtitleFileNameLanguage.Parse("This.Is.It-en", true).ForTranslation("fr"));
    }

    [Fact]
    public void TranslationNeverAllocatesAnInputOrEarlierOutput()
    {
        var input = Path.GetFullPath("edition.ru.srt");
        var outputs = new BatchOutputNames(new[] { input, Path.GetFullPath("movie.idx") });
        Assert.Equal(Path.GetFullPath("edition.ru.2.srt"), outputs.Reserve(input, true));
        Assert.Equal(Path.GetFullPath("edition.ru.3.srt"), outputs.Reserve(input, true));
        Assert.Equal(Path.GetFullPath("movie.2.sub"), outputs.Reserve("movie.sub", true));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void WebVttMergeIsOptInAndRespectsVerticalPosition(bool merge, int cueCount)
    {
        var settings = Configuration.Settings.SubtitleSettings;
        var previous = settings.WebVttMergeCuesWithIdenticalTimeCodes;
        try
        {
            settings.WebVttMergeCuesWithIdenticalTimeCodes = merge;
            var rows = new List<string> { "WEBVTT", "", "00:00:01.000 --> 00:00:02.000 line:85%", "one", "",
                "00:00:01.000 --> 00:00:02.000 line:85%", "two", "", "00:00:01.000 --> 00:00:02.000 line:10%", "top", "" };
            var subtitle = new Subtitle();
            new WebVTT().LoadSubtitle(subtitle, rows, "sample.vtt");
            Assert.Equal(cueCount, subtitle.Paragraphs.Count);
            Assert.EndsWith("top", subtitle.Paragraphs.Last().Text);
            if (merge) Assert.True(subtitle.Paragraphs[0].Text.Contains("one") && subtitle.Paragraphs[0].Text.Contains("two"));
        }
        finally { settings.WebVttMergeCuesWithIdenticalTimeCodes = previous; }
    }

    [Fact]
    public void CsvPreservesHeaderlessFindRuleAndQuotedMultilineFields()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rc5-rules.csv");
        var import = typeof(MultipleReplace).GetMethod("ImportCsvGroups", BindingFlags.Static | BindingFlags.NonPublic);
        File.WriteAllText(path, "General,Find,\"one,two\",\"first\r\nsecond\",true,RegularExpression\r\n");
        var groups = (List<Nikse.SubtitleEdit.Core.Settings.MultipleSearchAndReplaceGroup>)import.Invoke(null, new object[] { path });
        var rule = Assert.Single(Assert.Single(groups).Rules);
        Assert.Equal("Find", rule.FindWhat);
        Assert.Equal("one,two", rule.ReplaceWith);
        Assert.Equal("first" + Environment.NewLine + "second", rule.Description);
        Assert.Equal("RegularExpression", rule.SearchType);
    }

    [Fact]
    public void ReadAheadPreservesBytesAcrossPagesAndRandomSeeks()
    {
        var type = typeof(Subtitle).Assembly.GetType("Nikse.SubtitleEdit.Core.ContainerFormats.Matroska.MatroskaReadAheadStream", true);
        var data = new byte[3 * 1024 * 1024 + 17];
        new Random(12).NextBytes(data);
        using var stream = (Stream)Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { new MemoryStream(data) }, CultureInfo.InvariantCulture);
        var values = new byte[1024 * 1024 + 3];
        Assert.Equal(values.Length, stream.Read(values, 0, values.Length));
        Assert.True(values.SequenceEqual(data.Take(values.Length)));
        Assert.Equal(data[values.Length], (byte)stream.ReadByte());
        stream.Seek(-18, SeekOrigin.End);
        Assert.Equal(18, stream.Read(values, 0, values.Length));
        Assert.True(values.Take(18).SequenceEqual(data.Skip(data.Length - 18)));
        Assert.Equal(-1, stream.ReadByte());
        stream.Seek(300, SeekOrigin.Begin);
        Assert.Equal(data[300], (byte)stream.ReadByte());
    }

    [Fact]
    public void VobSubBinarizationKeepsFillAndRemovesColoredOutline()
    {
        using var input = new Bitmap(5, 1);
        input.SetPixel(0, 0, Color.Transparent);
        input.SetPixel(1, 0, Color.FromArgb(255, 180, 0, 0));
        input.SetPixel(2, 0, Color.White);
        input.SetPixel(3, 0, Color.FromArgb(255, 180, 0, 0));
        input.SetPixel(4, 0, Color.Transparent);
        var bitmap = new NikseBitmap(input);
        bitmap.MakeBlackAndWhiteForVobSubOcr();
        using var output = bitmap.GetBitmap();
        Assert.Equal(Color.White.ToArgb(), output.GetPixel(1, 0).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), output.GetPixel(2, 0).ToArgb());
        Assert.Equal(Color.White.ToArgb(), output.GetPixel(3, 0).ToArgb());
    }

    [Fact]
    public void VisionDefaultsToHttpsForHostedEndpoints()
    {
        var complete = typeof(ClassicBitmapSettings).GetMethod("CompleteVisionUrl", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.Equal("https://vision.example/v1", complete.Invoke(null, new object[] { "vision.example/v1" }));
        Assert.Equal("http://localhost:8080/v1", complete.Invoke(null, new object[] { "localhost:8080/v1" }));
        Assert.Throws<TargetInvocationException>(() => complete.Invoke(null, new object[] { "https://user:password@vision.example/v1" }));
    }

    [Fact]
    public void RC5RuntimeAndWaveformDefaultsArePinned()
    {
        Assert.True(new Nikse.SubtitleEdit.Core.Settings.VideoControlsSettings().UseSkiaWaveformRenderer);
        Assert.Equal("audiocpp-indextts25-2026-12-14", ClassicAudioCpp.RuntimeRelease);
        Assert.Equal(10878971L, ClassicAudioCpp.GetRuntimeArchive("cpu").Bytes);
    }
}
