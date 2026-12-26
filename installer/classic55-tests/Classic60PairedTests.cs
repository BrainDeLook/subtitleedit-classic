using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System.IO;
using System;
using System.Linq;
using System.Windows.Forms;
using System.Reflection;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using static Nikse.SubtitleEdit.Logic.ClassicTiming.SubtitleRetimer;

namespace Classic54Tests;

public class Classic60PairedTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static T Field<T>(Form form, string name) => (T)form.GetType().GetField(name, Flags).GetValue(form);
    static void Invoke(Form form, string name, params object[] args) => form.GetType().GetMethod(name, Flags).Invoke(form, args);

    [Fact]
    public void PointWithoutVideo()
    {
        using var form = new SetSyncPoint();
        var time = Field<NikseTimeUpDown>(form, "timeUpDownLine");
        time.TimeCode = TimeCode.FromSeconds(.25);
        foreach (var spec in new[] { ("HalfASecondBack",0d), ("ThreeSecondsAhead",1d), ("HalfASecondAhead",1.5), ("ThreeSecondsBack",.5) })
        {
            Invoke(form, "buttonStart" + spec.Item1 + "_Click", form, EventArgs.Empty);
            Assert.Equal(spec.Item2, time.TimeCode.TotalSeconds);
        }
    }

    [Fact]
    public void CheckAndChangeNavigationAndUndo()
    {
        var sub = new Subtitle();
        var states = new[] { LineStatus.NoSpeech, LineStatus.Failed, LineStatus.Retimed, LineStatus.LargeMoveUnconfirmed, LineStatus.DisputedBySpeech };
        for (var i = 0; i < states.Length; i++) sub.Paragraphs.Add(new Paragraph("Text", i * 3000, i * 3000 + 1000));
        using var form = new ClassicImproveTimeCodes(sub, "", 30, 25);
        var grid = Field<DataGridView>(form, "_grid");
        _ = grid.Handle;
        var proposals = states.Select(s => new LineResult(1,2,s)).ToArray();
        form.GetType().GetField("_results", Flags).SetValue(form, proposals.ToArray());
        form.GetType().GetField("_proposals", Flags).SetValue(form, proposals);
        for (var i = 0; i < states.Length; i++) Invoke(form, "DisplayResult", i);
        grid.CurrentCell = grid.Rows[0].Cells[3];
        foreach (var spec in new[] { (1,false,2), (1,true,3), (1,true,4), (-1,true,3), (-1,false,2) })
        {
            Invoke(form, "NavigateResult", spec.Item1, spec.Item2);
            Assert.Equal(spec.Item3, grid.CurrentRow.Index);
        }
        Assert.True(form.ApplyWaveformEdit(3, 3d, 4d));
        Invoke(form, "NavigateResult", 1, true);
        Invoke(form, "NavigateResult", -1, true);
        Assert.Equal(3, grid.CurrentRow.Index);
        Assert.Equal(true, grid.CurrentRow.Cells[0].Value);
        typeof(Control).GetMethod("OnClick", Flags).Invoke(Field<Button>(form,"_undoEdit"), new object[] { EventArgs.Empty });
        Assert.Equal(false, grid.CurrentRow.Cells[0].Value);
        Assert.Equal("00:00:01,000", grid.CurrentRow.Cells[3].Value);
        Assert.Equal("00:00:02,000", grid.CurrentRow.Cells[4].Value);
        Assert.Equal(9000d, sub.Paragraphs[3].StartTime.TotalMilliseconds);
    }

    [Fact]
    public void OcrFilter()
    {
        var file = Path.GetFullPath(Guid.NewGuid()+"_OCRFixReplaceList.xml");
        File.WriteAllText(file,"<ReplaceList/>");
        var list = new Nikse.SubtitleEdit.Core.Dictionaries.OcrFixReplaceList(file);
        foreach (var word in new[]{"Al","Bl","Cl"})
            list.AddRegexRule(word,"AI",word=="Cl"?"":"DictTerm");
        using var form = new Nikse.SubtitleEdit.Forms.Options.ClassicOcrRegexRulesForm(list);
        form.Show();
        var filter = Field<ComboBox>(form,"_filter");
        var search = Field<TextBox>(form,"_search");
        var grid = Field<DataGridView>(form,"_grid");
        filter.SelectedIndex=4;
        search.Text=" dictterm ";
        Assert.Equal(2,grid.Rows.Count);
        Invoke(form,"SetEnabled",false,true);
        search.Clear();
        filter.SelectedIndex=1;
        Assert.Equal(1,grid.Rows.Count);
        filter.SelectedIndex=2;
        search.Text="none";
        Invoke(form,"Save",(Func<bool>)(()=>list.AddRegexRule("Dl","DI","")),"Dl",false);
        Assert.Equal(0,filter.SelectedIndex);
        Assert.Equal(4,grid.Rows.Count);
        Assert.Equal("Dl",grid.CurrentRow.Cells[1].Value.ToString());
    }

    [Fact]
    public void ReportFormats()
    {
        var report = new SpeechToTextQualityReport();
        report.Removed.Add(new SpeechToTextQualityIssue{Number=1, Text="gone",Type=SpeechToTextQualityIssueType.Repeated});
        report.Issues.Add(new SpeechToTextQualityIssue{Number=2, Text="<script>unsafe</script>",Type=SpeechToTextQualityIssueType.Overlap});
        using var form = new Nikse.SubtitleEdit.Forms.AudioToText.ClassicSpeechQualityForm(report);
        var filter=(ComboBox)form.Controls.Find("qualityFilter",true).Single();
        Assert.Equal(3,filter.Items.Count);
        var data=Field<ReportExportData>(form,"_report");
        Assert.True(ReportExport.ToHtml(data).Contains("&lt;script&gt;unsafe&lt;/script&gt;"));
        Assert.True(ReportExport.ToTabSeparated(data).Contains("gone"));
        Assert.True(ReportExport.ToPlainText(data).Contains("unsafe"));
        var bytes=ReportExport.ToXlsx(data);
        Assert.True(bytes.Length>500 && bytes[0]==80 && bytes[1]==75);
        filter.SelectedIndex=1;
        Assert.Equal(1,Field<ReportExportData>(form,"_report").Rows.Count());
    }

    [Fact]
    public void ErrorsReportOnlyVisibleErrors()
    {
        var settings = Configuration.Settings.General;
        var min = settings.SubtitleMinimumDisplayMilliseconds;
        var max = settings.SubtitleMaximumDisplayMilliseconds;
        var gap = settings.MinimumMillisecondsBetweenLines;
        try
        {
            settings.SubtitleMinimumDisplayMilliseconds = 500;
            settings.SubtitleMaximumDisplayMilliseconds = 6000;
            settings.MinimumMillisecondsBetweenLines = 100;
            var sub = new Subtitle();
            sub.Paragraphs.Add(new Paragraph("Good.",1000,3000));
            sub.Paragraphs.Add(new Paragraph("Bad.",5000,5001));
            sub.Renumber();
            using var form = new ErrorsGoTo(sub);
            var report = (ReportExportData)typeof(ErrorsGoTo).GetMethod("BuildReport", Flags).Invoke(form,null);
            Assert.Equal("Bad.",string.Join(",", report.Rows.Select(row=>row.Text)));
            Assert.Equal(2,report.Rows.Single().Number);
            Assert.True(!ReportExport.ToHtml(report).Contains("Good."));
        }
        finally
        {
            settings.SubtitleMinimumDisplayMilliseconds = min;
            settings.SubtitleMaximumDisplayMilliseconds = max;
            settings.MinimumMillisecondsBetweenLines = gap;
        }
    }
}
