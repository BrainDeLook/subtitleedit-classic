using System;
using System.Collections.Generic;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Classic54Tests;

public class Stable550Format50Tests
{
    [Theory]
    [InlineData("MacCaption10")]
    [InlineData("AdobeEncoreLineTabs")]
    [InlineData("AudacityLabels")]
    public void RegisteredOnce(string name)
    {
        Assert.Equal(1, SubtitleFormat.AllSubtitleFormats.Count(x => x.GetType().Name == name));
    }

    [Fact]
    public void PercentageRespectsGap()
    {
        var settings = Configuration.Settings.General;
        var gap = settings.MinimumMillisecondsBetweenLines;
        try
        {
            settings.MinimumMillisecondsBetweenLines = 40;
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("A", 1000, 1800));
            sub.Paragraphs.Add(new Paragraph("B", 1900, 3000));
            sub.AdjustDisplayTimeUsingPercent(110, new List<int> { 0 }, null, false);
            Assert.Equal(1860.0, sub.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.Equal(3000.0, sub.Paragraphs[1].EndTime.TotalMilliseconds);
        }
        finally
        {
            settings.MinimumMillisecondsBetweenLines = gap;
        }
    }

    [Fact]
    public void DcinemaUsesExportRateForLastFrame()
    {
        var settings = Configuration.Settings.General;
        var rate = settings.CurrentFrameRate;
        try
        {
            settings.CurrentFrameRate = 24;
            Assert.Equal(25, DCinemaSmpte2014.MsToFramesMaxFrameRate(840, 30));
            settings.CurrentFrameRate = 30;
            Assert.Equal(23, DCinemaSmpte2010.MsToFramesMaxFrameRate(999, 24));
        }
        finally
        {
            settings.CurrentFrameRate = rate;
        }
    }

    [Fact]
    public void WebVttHours()
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("A", 1234, 2500));
        Assert.True(new WebVTTFileWithLineNumber().ToText(sub, "test").Contains("00:00:01.234 --> 00:00:02.500"));
    }

    [Fact]
    public void FrameStorageUsesSamePropertyThroughBaseFormat()
    {
        SubtitleFormat format = SubtitleFormat.AllSubtitleFormats.First(x => x.GetType().Name == "FinalCutProXml15");
        Assert.True(format.StoresFrameNumbers);
    }

    [Fact]
    public void MacCaptionReadsGeneratedCaptions()
    {
        var rate = Configuration.Settings.General.CurrentFrameRate;
        try
        {
            Configuration.Settings.General.CurrentFrameRate = 25;
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("Hello!", 1234, 2567));
            sub.Paragraphs.Add(new Paragraph("Tom & Jerry", 3100, 4840));
            var fmt = new MacCaption10();
            var output = new Subtitle();
            fmt.LoadSubtitle(output, fmt.ToText(sub, "test").Split(new[] { Environment.NewLine }, StringSplitOptions.None).ToList(), "sample.mcc");
            Assert.Equal(2, output.Paragraphs.Count);
            Assert.Equal("Hello!", output.Paragraphs[0].Text.Trim());
            Assert.Equal("Tom & Jerry", output.Paragraphs[1].Text.Trim());
        }
        finally
        {
            Configuration.Settings.General.CurrentFrameRate = rate;
        }
    }

    [Fact]
    public void PreserveInlineItalic()
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("Hello " + Environment.NewLine + "<i>Мир!</i>", 1234, 2567));
        var fmt = new FinalCutProXml110();
        var output = new Subtitle();
        fmt.LoadSubtitle(output, fmt.ToText(sub, "test").Split(new[] { Environment.NewLine }, StringSplitOptions.None).ToList(), "test.fcpxml");
        Assert.Equal(sub.Paragraphs[0].Text, output.Paragraphs.Single().Text);
    }
}
