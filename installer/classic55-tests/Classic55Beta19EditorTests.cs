using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public sealed class Classic55Beta19EditorTests
{
    [Theory]
    [InlineData("- <i>Break a leg!</i>", "en", "- <i>Good luck!</i>")]
    [InlineData("You pulled my leg.", "en", "You joked with me.")]
    [InlineData("He pulled his leg out of the hole.", "en", "He pulled his leg out of the hole.")]
    [InlineData("Break a leg!", "fr", "Break a leg!")]
    public void TranslationRewritesOnlyRecognizedEnglishIdioms(string source, string language, string expected)
    {
        Assert.Equal(expected, TranslationHelper.PreTranslate(source, language));
    }

    [Fact]
    public void BatchCommonErrorsNormalizeLinebreaksOnTheWorkingCopy()
    {
        var savedRules = Configuration.Settings.CommonErrors;
        try
        {
            Configuration.Settings.CommonErrors = new FixCommonErrorsSettings();
            Configuration.Settings.CommonErrors.LoadUserDefaultFixes("AloneLowercaseIToUppercaseIEnglishTicked");
            var input = new Subtitle();
            input.Paragraphs.Add(new Paragraph("I think so.\ni agree.", 1000, 4000));
            using var form = new FixCommonErrors { BatchMode = true };
            form.RunBatch(input, new SubRip(), Encoding.UTF8, "en");
            Assert.Equal("I think so." + Environment.NewLine + "I agree.", form.FixedSubtitle.Paragraphs[0].Text);
            Assert.Equal("I think so.\ni agree.", input.Paragraphs[0].Text);
        }
        finally
        {
            Configuration.Settings.CommonErrors = savedRules;
        }
    }

    [Fact]
    public void ChosenGridRowCanBePlacedAtTopOrBelow()
    {
        using var form = new Form { Width = 620, Height = 410, Opacity = 0, ShowInTaskbar = false };
        var grid = new SubtitleListView { Dock = DockStyle.Fill, View = View.Details };
        grid.Columns.Add("Subtitle", 450);
        foreach (var cue in MakeManyCues().Paragraphs)
        {
            grid.Items.Add(cue.Text);
        }

        form.Controls.Add(grid);
        form.Show();
        grid.SelectedRowPositionPercent = 0;
        grid.SelectIndexAndEnsureVisibleFaster(100);
        Assert.Equal(100, grid.TopItem.Index);

        grid.SelectedRowPositionPercent = 75;
        grid.SelectIndexAndEnsureVisible(100);
        Assert.InRange(100 - grid.TopItem.Index, 5, 25);
        Assert.Equal(100, grid.SelectedItems[0].Index);
    }

    [Fact]
    public void SavingAnInlineComparisonKeepsTheRowAtItsPreviousOffset()
    {
        var source = MakeManyCues();
        using var form = new Compare { Opacity = 0, ShowInTaskbar = false };
        form.Initialize(source, "working.srt", source, "reference.srt");
        form.Show();
        var grids = new[] { "subtitleListView1", "subtitleListView2" }
            .Select(name => (SubtitleListView)form.Controls.Find(name, true).Single()).ToArray();
        grids[0].SelectIndexAndEnsureVisible(100, true);
        foreach (var grid in grids)
        {
            grid.TopItem = grid.Items[96];
        }

        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(Compare).GetMethod("BeginClassicInlineEdit", privateInstance).Invoke(form, null);
        ((TextBox)typeof(Compare).GetField("_classicInlineText", privateInstance).GetValue(form)).Text = "Updated line";
        typeof(Compare).GetMethod("SaveClassicInlineEdit", privateInstance).Invoke(form, null);
        foreach (var grid in grids)
        {
            Assert.Equal(96, grid.TopItem.Index);
            Assert.Equal(100, grid.SelectedItems[0].Index);
        }
    }

    [Fact]
    public void ApplyOffsetIsPrimaryPreviewWithoutApplyingTwiceOnOk()
    {
        using var form = new SetVideoOffset { Opacity = 0, ShowInTaskbar = false };
        form.VideoOffset = new TimeCode(10000);
        var apply = (Button)form.Controls.Find("buttonApply", true).Single();
        var ok = (Button)form.AcceptButton;
        var cancel = (Button)form.CancelButton;
        Assert.True(ok.Right < cancel.Left && cancel.Right < apply.Left);
        var calls = 0;
        form.OffsetApplied += (_, _) => calls++;
        form.Show();
        apply.PerformClick();
        Assert.Equal(1, calls);
        Assert.True(form.Visible);
        ok.PerformClick();
        Assert.Equal(1, calls);
    }

    private static Subtitle MakeManyCues()
    {
        var subtitle = new Subtitle();
        subtitle.Paragraphs.AddRange(Enumerable.Range(0, 200).Select(index =>
            new Paragraph("Subtitle " + index, index * 2500, index * 2500 + 1500) { Number = index + 1 }));
        return subtitle;
    }
}
