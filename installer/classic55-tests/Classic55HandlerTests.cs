using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;

namespace Classic54Tests;

public class Classic55HandlerTests
{
    [Fact]
    public void EmbeddedNameSettingsCommitAndCancel()
    {
        foreach (var ok in new[] { false, true })
        {
            using var form = new GenerateVideoWithSoftSubsOutFileName("old", "abc");
            form.Controls.Find("textBoxSuffix", true).Single().Text = " dual ";
            form.Controls.Find("textBoxReplaceList", true).Single().Text = "old\r\nembed";
            var button = form.Controls.Find(ok ? "buttonOK" : "buttonCancel", true).Single();
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(button, new object[] { EventArgs.Empty });
            Assert.Equal(ok ? DialogResult.OK : DialogResult.Cancel, form.DialogResult);
            Assert.Equal(ok ? "dual" : null, form.Suffix);
            Assert.Equal(ok ? "old\r\nembed" : null, form.ReplaceList);
        }
    }

    [Fact]
    public void EmbeddedFilePreservesTitleAndAvoidsExistingFiles()
    {
        var tools = Configuration.Settings.Tools;
        var previous = (tools.GenVideoShareOutputSuffix, tools.GenVideoEmbedOutputSuffix, tools.GenVideoEmbedOutputReplace, tools.GenVideoEmbedOutputExt);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        try
        {
            tools.GenVideoShareOutputSuffix = false;
            tools.GenVideoEmbedOutputSuffix = "dual";
            tools.GenVideoEmbedOutputReplace = "embed\r\nsoftsub";
            tools.GenVideoEmbedOutputExt = ".webm";
            var source = Path.Combine(dir.FullName, "embedded.S01E02.SoftSub.mkv");
            using var form = new GenerateVideoWithSoftSubs(new Subtitle(), source, new VideoInfo());
            var suggest = form.GetType().GetMethod("SuggestNewVideoFileName", BindingFlags.Instance | BindingFlags.NonPublic);
            var first = Path.Combine(dir.FullName, "embedded.S01E02-dual.webm");
            Assert.Equal(first, (string)suggest.Invoke(form, null));
            File.WriteAllText(first, "test");
            Assert.Equal(Path.Combine(dir.FullName, "embedded.S01E02-dual_2.webm"), (string)suggest.Invoke(form, null));
            tools.GenVideoEmbedOutputSuffix = null;
            tools.GenVideoEmbedOutputExt = ".mp4";
            Assert.Equal(Path.Combine(dir.FullName, "embedded.S01E02.mp4"), (string)suggest.Invoke(form, null));
        }
        finally
        {
            (tools.GenVideoShareOutputSuffix, tools.GenVideoEmbedOutputSuffix, tools.GenVideoEmbedOutputReplace, tools.GenVideoEmbedOutputExt) = previous;
            dir.Delete(true);
        }
    }

    [Fact]
    public void LastTimedTextStyleCanBeRemovedAndRecreated()
    {
        using var form = new Nikse.SubtitleEdit.Forms.Styles.TimedTextStyles(new Subtitle());
        var styles = (ListView)form.Controls.Find("listViewStyles", true).Single();
        var handle = styles.Handle;
        var click = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
        var add = form.Controls.Find("buttonAdd", true).Single();
        var remove = form.Controls.Find("buttonRemove", true).Single();
        click.Invoke(add, new object[] { EventArgs.Empty });
        while (styles.Items.Count > 0)
        {
            var count = styles.Items.Count;
            styles.SelectedIndices.Clear();
            styles.Items[count - 1].Selected = true;
            click.Invoke(remove, new object[] { EventArgs.Empty });
            Assert.Equal(count - 1, styles.Items.Count);
        }
        click.Invoke(add, new object[] { EventArgs.Empty });
        Assert.Equal(1, styles.Items.Count);
    }

    [Fact]
    public void MissingDvdDriveLeavesFolderChoiceOpen()
    {
        using var form = new OpenVideoDvd();
        var ok = form.Controls.Find("buttonOK", true).Single();
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(ok, new object[] { EventArgs.Empty });
        Assert.Equal(DialogResult.None, form.DialogResult);
        Assert.True(((RadioButton)form.Controls.Find("radioButtonFolder",true).Single()).Checked);
    }

    [Fact]
    public void ConfirmBeforePlayerLoadsUsesZeroAsInSelectVideoPosition()
    {
        using var form = new GetVideoPosition(new Subtitle(), "", new VideoInfo(), TimeSpan.FromSeconds(7), "Position");
        var ok = form.Controls.Find("buttonOK", true).Single();
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(ok, new object[] { EventArgs.Empty });
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Equal(TimeSpan.Zero, form.VideoPosition);
    }

    [Fact]
    public void TransparentProResUsesCompatibleContainers()
    {
        var tools = Configuration.Settings.Tools;
        var previous = tools.GenTransparentVideoExtension;
        try
        {
            foreach (var saved in new[] { ".webm", ".mp4", ".mov", ".mkv" })
            {
                tools.GenTransparentVideoExtension = saved;
                var sub = new Subtitle();
                sub.Paragraphs.Add(new Paragraph("Test", 100, 800));
                using var form = new GenerateTransparentVideoWithSubtitles(sub, new System.Collections.Generic.List<int> { 0 },
                    new Nikse.SubtitleEdit.Core.SubtitleFormats.SubRip(), "", new VideoInfo { Width = 640, Height = 360 });
                var box = form.Controls.Find("nikseComboBoxVideoExtension", true).Single();
                Assert.Equal(saved == ".mkv" ? ".mkv" : ".mov", box.Text);
            }
        }
        finally
        {
            tools.GenTransparentVideoExtension = previous;
        }
    }
}
