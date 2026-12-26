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

public class Merge52Tests : IDisposable
{
    private readonly int _previous = Configuration.Settings.General.MaxNumberOfLines;
    public Merge52Tests() => Configuration.Settings.General.MaxNumberOfLines = 2;
    public void Dispose() => Configuration.Settings.General.MaxNumberOfLines = _previous;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RollUpPreview(bool enabled)
    {
        using var form = new MergeDoubleLines();
        var input = new Subtitle();
        foreach (var line in new[]{"A","A\r\nB","B\r\nC","C\r\nD","D\r\nE","E\r\nF"})
        {
            var start = input.Paragraphs.Count*1000;
            input.Paragraphs.Add(new Paragraph(line,start,start+900));
        }
        input.Renumber(17);
        form.Initialize(input);
        var roll = (CheckBox)form.Controls.Find("checkBoxRollUp",true).Single();
        var inc = (CheckBox)form.Controls.Find("checkBoxIncludeIncrementing",true).Single();
        inc.Checked=false;
        roll.Checked=enabled;
        typeof(MergeDoubleLines).GetMethod("MergeDoubleLines_Shown",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{form,EventArgs.Empty});
        Assert.False(roll.Bounds.IntersectsWith(inc.Bounds));
        Assert.True(roll.Right<=form.ClientSize.Width);
        Assert.Equal(17,input.Paragraphs[0].Number);
        Assert.Equal(enabled?3:6,form.MergedSubtitle.Paragraphs.Count);
        if (!enabled) return;
        Assert.Equal("A\r\nB",form.MergedSubtitle.Paragraphs[0].Text);
        var list=(ListView)form.Controls.Find("listViewFixes",true).Single();
        list.CreateControl();
        var handle=list.Handle;
        Assert.Equal(1,list.Items.Count);
        list.Items[0].Checked=false;
        Assert.Equal(6,form.MergedSubtitle.Paragraphs.Count);
        list.Items[0].Checked=true;
        Assert.Equal(3,form.MergedSubtitle.Paragraphs.Count);
    }

    [Fact]
    public void InterruptedAndEmpty()
    {
        using var form=new MergeDoubleLines();
        var s=new Subtitle();
        Assert.Equal(0,form.MergeLinesWithSameTextInSubtitle(s,out _,true,false,true,250).Paragraphs.Count);
        s.Paragraphs.Add(new Paragraph("A",0,1000));
        s.Paragraphs.Add(new Paragraph("B",1000,1100));
        s.Paragraphs.Add(new Paragraph("A",1100,2000));
        s.Renumber();
        Assert.Equal(3,form.MergeLinesWithSameTextInSubtitle(s,out _,true,false,true,250).Paragraphs.Count);
    }

    [Theory]
    [InlineData(23.976)]
    [InlineData(25)]
    [InlineData(50)]
    public void FrameBoundary(double fps)
    {
        var g=Configuration.Settings.General;
        var old=g.CurrentFrameRate;
        var mode=g.UseTimeFormatHHMMSSFF;
        var roll=Configuration.Settings.Tools.MergeLinesWithSameTextRollUp;
        try
        {
            g.CurrentFrameRate=fps;
            g.UseTimeFormatHHMMSSFF=true;
            int edge=Nikse.SubtitleEdit.Logic.MsOrFrames.ToMaxGapMilliseconds(2,true);
            Assert.Equal(2,Nikse.SubtitleEdit.Core.SubtitleFormats.SubtitleFormat.MillisecondsToFrames(edge));
            Assert.Equal(3,Nikse.SubtitleEdit.Core.SubtitleFormats.SubtitleFormat.MillisecondsToFrames(edge+1));
            foreach(var delta in new[]{edge,edge+1})
            {
                var s=new Subtitle();
                s.Paragraphs.Add(new Paragraph("A",0,1000));
                s.Paragraphs.Add(new Paragraph("A",1000+delta,2000));
                s.Renumber();
                using var same=new MergeDoubleLines();
                same.Initialize(s);
                ((NikseUpDown)same.Controls.Find("numericUpDownMaxMillisecondsBetweenLines",true).Single()).Value=2;
                typeof(MergeDoubleLines).GetMethod("ButtonOkClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(same,new object[]{same,EventArgs.Empty});
                Assert.Equal(delta==edge?1:2,same.MergedSubtitle.Paragraphs.Count);
                s.Paragraphs[1]=new Paragraph("B",delta,1000+delta){Number=2};
                using var times=new MergeTextWithSameTimeCodes();
                times.Initialize(s);
                ((NikseUpDown)times.Controls.Find("numericUpDownMaxMillisecondsBetweenLines",true).Single()).Value=2;
                Assert.Equal(delta==edge?1:2,times.MergedSubtitle.Paragraphs.Count);
            }
        }
        finally
        {
            g.CurrentFrameRate=old;
            g.UseTimeFormatHHMMSSFF=mode;
            Configuration.Settings.Tools.MergeLinesWithSameTextRollUp=roll;
        }
    }
    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(false, 2)]
    public void BatchRollUp(bool enabled, int lines)
    {
        Configuration.Settings.General.MaxNumberOfLines = lines;
        using var form = new BatchConvert(System.Drawing.SystemIcons.Application);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var items = (IEnumerable<ListViewItem>)typeof(BatchConvert).GetProperty("ClassicBatchActionItems", flags).GetValue(form);
        foreach (var item in items)
        {
            item.Checked = item.Tag is BatchConvert.FixActionItem action && action.Action.ToString() == "MergeSameTexts";
        }
        ((CheckBox)form.Controls.Find("sameTextRollUp", true).Single()).Checked = enabled;
        ((CheckBox)form.Controls.Find("sameTextIncrement", true).Single()).Checked = false;
        ((NikseUpDown)form.Controls.Find("sameTextGap", true).Single()).Value = 250;
        var s = new Subtitle();
        foreach (var line in new[]{"A","A\r\nB","B\r\nC","C\r\nD"})
        {
            var start = s.Paragraphs.Count*1000;
            s.Paragraphs.Add(new Paragraph(line,start,start+900));
        }
        s.Renumber();
        var result = (Subtitle)typeof(BatchConvert).GetMethod("ApplyFixesStep1", flags).Invoke(form, new object[]{s,null});
        Assert.Equal(enabled && lines == 2 ? 2 : 4, result.Paragraphs.Count);
        Assert.Equal(!enabled ? "A\r\nB" : lines == 1 ? "B" : "C\r\nD", result.Paragraphs[1].Text);
    }
}
