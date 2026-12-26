using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Forms;
using AppSettings = Nikse.SubtitleEdit.Core.Settings.Settings;

namespace Classic54Tests;

public class Stable550Dialogs51Tests
{
    [Theory]
    [InlineData(-0.5, 4500)]
    [InlineData(0.5, 5000)]
    [InlineData(-10.0, 1100)]
    public void AdjustOverlap(double seconds, int end)
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("First", 1000, 5000));
        sub.Paragraphs.Add(new Paragraph("Second", 4000, 7000));
        sub.AdjustDisplayTimeUsingSeconds(seconds, new List<int> { 0 }, null, false);
        Assert.Equal((double)end, sub.Paragraphs[0].EndTime.TotalMilliseconds);
        Assert.Equal(7000d, sub.Paragraphs[1].EndTime.TotalMilliseconds);
    }

    [Fact]
    public void DiscontinuousSelection()
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("First", 1000, 2000));
        sub.Paragraphs.Add(new Paragraph("Second", 3000, 4000));
        sub.Paragraphs.Add(new Paragraph("Third", 20000, 21000));
        sub.AdjustDisplayTimeUsingSeconds(5, new List<int> { 0, 2 }, null, false);
        Assert.Equal(2990d, sub.Paragraphs[0].EndTime.TotalMilliseconds);
        Assert.Equal(4000d, sub.Paragraphs[1].EndTime.TotalMilliseconds);
        Assert.Equal(26000d, sub.Paragraphs[2].EndTime.TotalMilliseconds);
    }

    [Fact]
    public void RememberDialogValues()
    {
        var backup = Configuration.Settings.Tools;
        var file = Path.GetTempFileName();
        try
        {
            Configuration.Settings.Tools = new Nikse.SubtitleEdit.Core.Settings.ToolsSettings();
            using (var form = new AdjustDisplayDuration())
            {
                ((RadioButton)form.Controls.Find("radioButtonFixed",true).Single()).Checked=true;
                ((NikseUpDown)form.Controls.Find("numericUpDownFixedMilliseconds",true).Single()).Value=2450;
                typeof(AdjustDisplayDuration).GetMethod("ButtonOkClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form,new object[]{form,EventArgs.Empty});
            }
            using (var form = new AdjustDisplayDuration())
            {
                Assert.True(form.AdjustUsingFixed);
                Assert.Equal(2450,form.FixedMilliseconds);
                ((RadioButton)form.Controls.Find("radioButtonAutoRecalculate",true).Single()).Checked=true;
                ((NikseUpDown)form.Controls.Find("numericUpDownOptimalCharsSec",true).Single()).Value=14;
                ((NikseUpDown)form.Controls.Find("numericUpDownMaxCharsSec",true).Single()).Value=19;
                typeof(AdjustDisplayDuration).GetMethod("ButtonOkClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form,new object[]{form,EventArgs.Empty});
            }
            File.WriteAllText(file,AppSettings.CustomSerialize(Configuration.Settings));
            var saved=AppSettings.CustomDeserialize(file).Tools;
            Assert.Equal(2450,saved.AdjustDurationFixedMilliseconds);
            Assert.Equal(14m,saved.AdjustDurationOptimalCps.Value);
            Assert.Equal(19m,saved.AdjustDurationMaximumCps.Value);
        }
        finally
        {
            Configuration.Settings.Tools=backup;
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("27,333")]
    [InlineData("27.333")]
    public void CommitAndSwap(string typed)
    {
        using var form = new ChangeFrameRate();
        form.Initialize("25","sample.mkv",48.321);
        var from=(NikseComboBox)form.Controls.Find("comboBoxFrameRateFrom",true).Single();
        var to=(NikseComboBox)form.Controls.Find("comboBoxFrameRateTo",true).Single();
        from.Text=typed;
        var leave=typeof(Control).GetMethod("OnLeave",BindingFlags.Instance|BindingFlags.NonPublic);
        leave.Invoke(from,new object[]{EventArgs.Empty});
        leave.Invoke(from,new object[]{EventArgs.Empty});
        foreach(var box in new[]{from,to})
        {
            var values=box.Items.Cast<double>().ToArray();
            Assert.True(values.SequenceEqual(values.Distinct().OrderBy(x=>x)));
            Assert.True(values.Contains(27.333) && values.Contains(48.321));
        }
        typeof(ChangeFrameRate).GetMethod("buttonSwap_Click",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{form,EventArgs.Empty});
        Assert.Equal(27.333.ToString("0.###"),to.Text);
    }
    [Theory]
    [InlineData(0,2000,2024)]
    [InlineData(25,2019,2043)]
    [InlineData(50,2039,2063)]
    [InlineData(100,2077,2101)]
    public void GapShare(int share, int end, int start)
    {
        var sub = new Subtitle();
        sub.Paragraphs.Add(new Paragraph("First", 1000, 2000));
        sub.Paragraphs.Add(new Paragraph("Second", 2101, 4000));
        var count = Nikse.SubtitleEdit.Core.Forms.DurationsBridgeGaps.BridgeGaps(sub,24,share,101,null,null,false);
        Assert.Equal(1,count);
        Assert.Equal((double)end,sub.Paragraphs[0].EndTime.TotalMilliseconds);
        Assert.Equal((double)start,sub.Paragraphs[1].StartTime.TotalMilliseconds);
    }

    [Fact]
    public void FrameGapsAndImmediateOk()
    {
        var general = Configuration.Settings.General;
        var oldFrames = general.UseTimeFormatHHMMSSFF;
        var rate = general.CurrentFrameRate;
        var tools = Configuration.Settings.Tools;
        var file = Path.GetTempFileName();
        try
        {
            Configuration.Settings.Tools = new Nikse.SubtitleEdit.Core.Settings.ToolsSettings();
            general.UseTimeFormatHHMMSSFF = true;
            general.CurrentFrameRate = 25;
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("First", 1000, 2000));
            sub.Paragraphs.Add(new Paragraph("Second", 2400, 4000));
            var ok = typeof(DurationsBridgeGaps).GetMethod("buttonOK_Click", BindingFlags.Instance | BindingFlags.NonPublic);
            using (var form = new DurationsBridgeGaps(sub))
            {
                Assert.Equal(0, form.Controls.Find("calculateLimit",true).Length);
                ((NikseUpDown)form.Controls.Find("numericUpDownMaxMs",true).Single()).Value=12;
                ((NikseUpDown)form.Controls.Find("numericUpDownMinMsBetweenLines",true).Single()).Value=2;
                ((RadioButton)form.Controls.Find("customDistribution",true).Single()).Checked=true;
                ((NikseUpDown)form.Controls.Find("previousShare",true).Single()).Value=25;
                ok.Invoke(form,new object[]{form,EventArgs.Empty});
                Assert.Equal(2080d,form.FixedSubtitle.Paragraphs[0].EndTime.TotalMilliseconds);
                Assert.Equal(2160d,form.FixedSubtitle.Paragraphs[1].StartTime.TotalMilliseconds);
                Assert.Equal(2000d,sub.Paragraphs[0].EndTime.TotalMilliseconds);
            }
            Assert.Equal(480,Configuration.Settings.Tools.BridgeGapMilliseconds);
            Assert.Equal(80,Configuration.Settings.Tools.BridgeGapMillisecondsMinGap);
            general.UseTimeFormatHHMMSSFF = false;
            using (var form = new DurationsBridgeGaps(null))
            {
                form.InitializeSettingsOnly();
                Assert.Equal(1,form.Controls.Find("calculateLimit",true).Length);
                Assert.Equal(1,form.Controls.Find("calculateMinimum",true).Length);
                form.MinMsBetweenLines=31;
                ok.Invoke(form,new object[]{form,EventArgs.Empty});
            }
            File.WriteAllText(file, AppSettings.CustomSerialize(Configuration.Settings));
            Configuration.Settings.Tools=AppSettings.CustomDeserialize(file).Tools;
            Assert.Equal(31,Configuration.Settings.Tools.BridgeGapMillisecondsMinGap);
            general.UseTimeFormatHHMMSSFF = true;
            general.CurrentFrameRate = 50;
            using var again = new DurationsBridgeGaps(null);
            Assert.Equal(40,again.MinMsBetweenLines);
            Assert.Equal(240,again.MaxGapMs);
            Assert.Equal(25,again.PercentForPrevious);
        }
        finally
        {
            general.CurrentFrameRate = rate;
            general.UseTimeFormatHHMMSSFF = oldFrames;
            Configuration.Settings.Tools=tools;
            File.Delete(file);
        }
    }
}
