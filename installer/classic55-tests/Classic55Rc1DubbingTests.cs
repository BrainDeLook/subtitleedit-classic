using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms.Tts;

namespace Classic54Tests;

public sealed class Classic55Rc1DubbingTests
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void ScriptShowsPendingApprovedAndChangedCuesThroughTheExistingSpeechWindow()
    {
        var source = new Subtitle();
        source.Paragraphs.Add(new Paragraph("The first cue.", 1000, 3000));
        source.Paragraphs.Add(new Paragraph("Comment", 3000, 4100) { IsComment = true });
        source.Paragraphs.Add(new Paragraph("The next cue.", 4200, 6100));
        using var speech = new TextToSpeech(source, new SubRip(), null, null);
        Assert.NotNull(speech.Controls.Find("buttonDubbingWorkspace", true).Single());
        var host = typeof(TextToSpeech);
        var getRows = host.GetMethod("GetDubbingRows", Internal);
        var rows = ((IEnumerable)getRows.Invoke(speech, null)).Cast<object>().ToArray();
        var rowType = rows[0].GetType();
        var takes = (IDictionary)host.GetField("_dubbingWorkspaceTakes", Internal).GetValue(speech);
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dubbing-fixture-" + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        try
        {
            var takeType = host.GetNestedType("DubbingTake", BindingFlags.NonPublic);
            var signature = (string)rowType.GetProperty("Signature").GetValue(rows[0]);
            takes[source.Paragraphs[0].Id] = Activator.CreateInstance(takeType, signature,
                new TextToSpeech.FileNameAndSpeedFactor { Filename = path, Factor = 1 }, true);
            var workspaceType = host.Assembly.GetType("Nikse.SubtitleEdit.Forms.Tts.ClassicDubbingWorkspace");
            using var workspace = (Form)Activator.CreateInstance(workspaceType, Internal, null, new object[] { speech }, null);
            workspace.Show();
            Application.DoEvents();
            var script = (ListView)workspace.Controls.Find("dubbingScript", true).Single();
            Assert.Equal(3, script.Items.Count);
            Assert.Equal("Approved", script.Items[0].SubItems[4].Text);
            Assert.Equal("Skipped", script.Items[1].SubItems[4].Text);
            Assert.Equal("Pending", script.Items[2].SubItems[4].Text);
            Assert.True(workspace.Controls.Find("dubbingPlay", true).Single().Enabled);
            Assert.False(workspace.Controls.Find("dubbingOriginal", true).Single().Enabled);
            var approve = (Button)workspace.Controls.Find("dubbingApprove", true).Single();
            approve.PerformClick();
            Assert.Equal("Voiced", script.Items[0].SubItems[4].Text);
            var workingCue = (Paragraph)rowType.GetProperty("Cue").GetValue(rows[0]);
            workingCue.Text = "Updated words";
            workspaceType.GetMethod("RefreshScript", Internal).Invoke(workspace, null);
            Assert.Equal("Changed", script.Items[0].SubItems[4].Text);
            Assert.False(workspace.Controls.Find("dubbingPlay", true).Single().Enabled);
            Assert.Equal(2, script.ContextMenuStrip.Items.Count);
            host.GetMethod("DeleteDubbingTakes", Internal).Invoke(speech, new[] { getRows.Invoke(speech, null) });
            workspaceType.GetMethod("RefreshScript", Internal).Invoke(workspace, null);
            Assert.Equal("Pending", script.Items[0].SubItems[4].Text);
            Assert.False(File.Exists(path));
            workspace.Close();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
