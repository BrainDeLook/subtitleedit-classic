using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.VTT;
using Nikse.SubtitleEdit.Logic;
namespace Classic54Tests;

public class Classic56BehaviorTests
{
    private static void Click(Form form, string name)
    {
        var control = form.Controls.Find(name, true).Single();
        typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(control, new object[] { EventArgs.Empty });
    }

    [Fact]
    public void NamesCopiesAndImport()
    {
        using var form = new WebVttStyleManager(new Subtitle { Header = "WEBVTT" }, 0);
        var list = (ListView)form.Controls.Find("listViewStyles", true).Single();
        var handle = list.Handle;
        Click(form, "buttonAdd");
        Click(form, "buttonAdd");
        Assert.Equal("new-2", list.Items[1].Text);
        var unique = form.GetType().GetMethod("GetUniqueName", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.Equal(".NEW-3", (string)unique.Invoke(form, new object[] { ".NEW" }));
        ((WebVttStyle)list.Items[0].Tag).FontSize = 23;
        list.Items[0].Selected = true;
        Click(form, "buttonCopy");
        Assert.Equal(4, list.Items.Count);
        Assert.Equal("new-3", list.Items[2].Text);
        Assert.Equal("23", list.Items[2].SubItems[2].Text);
        Assert.Equal("new-2-2", list.Items[3].Text);
        Assert.Equal(2, list.SelectedItems.Count);
    }

    [Fact]
    public void ApplyRenamesAndRetainsOtherBlocks()
    {
        var subtitle = new Subtitle { Header = "WEBVTT\n\nSTYLE\n::cue { color: yellow }\n\nNOTE retain\n\nSTYLE\n::cue(.a) { color: red; }\n" };
        subtitle.Paragraphs.Add(new Paragraph("<c.a.b>A</c> .a <v.a Speaker>A</v>",1,1000));
        using var form = new WebVttStyleManager(subtitle, 0);
        var list = (ListView)form.Controls.Find("listViewStyles",true).Single();
        var handle = list.Handle;
        list.SelectedIndices.Clear();
        list.Items[0].Selected = true;
        var name = form.Controls.Find("textBoxStyleName",true).Single();
        name.Text = "first";
        Click(form,"buttonApply");
        Assert.Equal("<c.first.b>A</c> .a <v.first Speaker>A</v>", subtitle.Paragraphs[0].Text);
        Assert.True(subtitle.Header.Contains("::cue { color: yellow }"));
        Assert.True(subtitle.Header.Contains("NOTE retain"));
        name.Text = "second";
        Click(form,"buttonOK");
        Assert.True(subtitle.Header.Contains("::cue(.second)"));
        Assert.True(subtitle.Paragraphs[0].Text.Contains("<c.second.b>"));
    }

    [Fact]
    public void ValidateBeforeSaving()
    {
        var sub = new Subtitle { Header = "WEBVTT" };
        using var form = new WebVttStyleManager(sub,0);
        var list = (ListView)form.Controls.Find("listViewStyles",true).Single();
        var handle = list.Handle;
        Click(form,"buttonAdd");
        Click(form,"buttonAdd");
        foreach (var invalid in new[] { "NEW", "" })
        {
            form.Controls.Find("textBoxStyleName",true).Single().Text = invalid;
            Click(form,"buttonOK");
            Assert.Equal(DialogResult.None,form.DialogResult);
            Assert.Equal("WEBVTT",sub.Header);
        }
    }

    [Fact]
    public void OrderPreservesSelectedObjects()
    {
        foreach (var direction in new[] {"up","down","top","bottom"})
        {
            var model = new List<string>{"A","B","C","D","E"};
            using var list = new ListView();
            var handle = list.Handle;
            foreach (var name in model) list.Items.Add(name);
            foreach (var i in new[]{0,2,3}) list.Items[i].Selected=true;
            ClassicStyleTransfer.MoveRows(list,model,direction);
            Assert.Equal(direction=="down"?"BAECD":direction=="bottom"?"BEACD":"ACDBE",string.Concat(model));
            Assert.Equal(string.Concat(model),string.Concat(list.Items.Cast<ListViewItem>().Select(row=>row.Text)));
            Assert.Equal("ACD",string.Concat(list.SelectedItems.Cast<ListViewItem>().Select(row=>row.Text)));
        }
    }

    [Fact]
    public void SwapClassNamesOnce()
    {
        Assert.Equal("<c.b.a><i.b>abc</i></c>",WebVttClassRenamer.RenameClasses("<c.a.b><i.a>abc</i></c>",
            new Dictionary<string,string>{{"a","b"},{"b","a"}}));
    }

    [Fact]
    public void EmbeddedTracksMoveToggleAndKeepMetadata()
    {
        using var form = new Nikse.SubtitleEdit.Forms.GenerateVideoWithSoftSubs(new Subtitle(), "", new VideoInfo());
        var add = form.GetType().GetMethod("AddListViewItem", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] {typeof(VideoPreviewGeneratorSub)}, null);
        var list = (ListView)form.Controls.Find("listViewSubtitles",true).Single();
        var handle = list.Handle;
        foreach (var title in new[]{"A","B","C"})
            add.Invoke(form,new object[]{new VideoPreviewGeneratorSub { Title=title, Format="SubRip" }});
        list.SelectedIndices.Clear();
        list.Items[1].Selected=true;
        Click(form,"ButtonMoveSubUp");
        Assert.Equal("B",((VideoPreviewGeneratorSub)list.SelectedItems[0].Tag).Title);
        Click(form,"ButtonMoveSubDown");
        Assert.Equal(1,list.SelectedIndices[0]);
        Assert.Equal("B",((VideoPreviewGeneratorSub)list.Items[1].Tag).Title);
        Click(form,"ButtonMoveSubUp");
        Click(form,"buttonToggleForced");
        Click(form,"buttonSetDefault");
        Click(form,"ButtonRemoveSubtitles");
        Assert.True(list.Items[0].Text.StartsWith("✕"));
        Click(form,"ButtonRemoveSubtitles");
        Assert.Equal("SubRip",list.Items[0].Text);
        var process = form.GetType().GetMethod("GetFfmpegProcess",BindingFlags.Instance | BindingFlags.NonPublic);
        using var command = (System.Diagnostics.Process)process.Invoke(form,new object[]{"input.mkv","output.mkv"});
        Assert.True(command.StartInfo.Arguments.Contains("-map 0:s:1 -map 0:s:0 -map 0:s:2"));
        Assert.True(command.StartInfo.Arguments.Contains("-disposition:s:0 default+forced"));
        Click(form,"buttonClear");
        Assert.True(list.Items.Cast<ListViewItem>().All(item=>item.Text.StartsWith("✕")));
    }

    [Theory]
    [InlineData("mkv","srt")]
    [InlineData("mp4","mov_text")]
    public void PreviewEmbeddedTracksInOriginalOrder(string extension,string codec)
    {
        var prefix = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"));
        var file = prefix+"."+extension;
        System.IO.File.WriteAllText(prefix+".srt","1\n00:00:00,000 --> 00:00:01,000\nHello 57\n");
        var info = new System.Diagnostics.ProcessStartInfo(Configuration.Settings.General.FFmpegLocation,
            $"-nostdin -loglevel error -f lavfi -i color=s=320x180:d=2 -i \"{prefix}.srt\" -map 0:v -map 1:s -map 1:s -c:v libx264 -c:s {codec} \"{file}\"")
            { UseShellExecute=false, CreateNoWindow=true };
        using var process=System.Diagnostics.Process.Start(info);
        process.WaitForExit();
        Assert.Equal(0,process.ExitCode);
        using var form=new Nikse.SubtitleEdit.Forms.GenerateVideoWithSoftSubs(new Subtitle(),file,new VideoInfo());
        var list=(ListView)form.Controls.Find("listViewSubtitles",true).Single();
        var handle=list.Handle;
        Assert.Equal(2,list.Items.Count);
        list.SelectedIndices.Clear();
        list.Items[1].Selected=true;
        Click(form,"buttonSetDefault");
        var track=(VideoPreviewGeneratorSub)list.Items[1].Tag;
        Assert.Equal(1,track.SourceSubtitleIndex);
        Assert.True(track.IsDefault);
        Assert.False(((VideoPreviewGeneratorSub)list.Items[0].Tag).IsDefault);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        using var viewer=(Form)form.GetType().GetMethod("CreateTrackPreview",flags).Invoke(form,new object[]{track});
        var sub=(Subtitle)viewer.GetType().GetField("_subtitle",flags).GetValue(viewer);
        Assert.Equal("Hello 57",sub.Paragraphs[0].Text.Trim());
        Assert.True(sub.OriginalFormat!=null);
        var target = prefix+"-result."+extension;
        System.IO.File.WriteAllText(target,"previous output");
        form.GetType().GetProperty("VideoFileName").SetValue(form,target);
        form.GetType().GetField("_log",flags).SetValue(form,new System.Text.StringBuilder());
        var run=form.GetType().GetMethod("RunEmbedding",flags);
        Assert.True((bool)run.Invoke(form,null));
        var previous=System.IO.File.ReadAllBytes(target);
        Assert.True(previous.Length>100);
        form.GetType().GetField("_inputVideoFileName",flags).SetValue(form,prefix+".missing");
        Assert.False((bool)run.Invoke(form,null));
        Assert.True(previous.SequenceEqual(System.IO.File.ReadAllBytes(target)));
    }

    [Fact]
    public void TrackEditPreservesTitleAndFlags()
    {
        using var dialog = new Nikse.SubtitleEdit.Forms.GenerateVideoWithSoftSubsLanguage("eng","iTunes commentary");
        dialog.GetType().GetMethod("ShowFlags",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(dialog,new object[]{true,false});
        Assert.Equal("iTunes commentary",dialog.Result.Title);
        Assert.True(((CheckBox)dialog.Controls.Find("checkDefault",true).Single()).Checked);
        Assert.False(((CheckBox)dialog.Controls.Find("checkForced",true).Single()).Checked);
    }

    [Fact]
    public void SyncUsesFrameRateAndConfiguredSeekDistances()
    {
        var seek=typeof(ClassicStyleTransfer).Assembly.GetType("Nikse.SubtitleEdit.Logic.ClassicSyncKeys").GetMethod("SeekSeconds");
        double Seek(Keys key) => (double)seek.Invoke(null,new object[]{key});
        var keys=Configuration.Settings.Shortcuts;
        var general=Configuration.Settings.General;
        var saved=(keys.MainVideo1FrameLeft,keys.MainVideoXLMsRight,keys.MainVideo1000MsLeft,keys.MainVideo1000MsRight,general.CurrentFrameRate,general.LargeDelayMilliseconds);
        try
        {
            keys.MainVideo1000MsLeft=keys.MainVideo1000MsRight="";
            Assert.Equal(-1.0,Seek(Keys.Left));
            Assert.Equal(1.0,Seek(Keys.Right));
            keys.MainVideo1FrameLeft="Control+Left";
            general.CurrentFrameRate=50;
            Assert.Equal(-.02,Seek(Keys.Control|Keys.Left));
            keys.MainVideoXLMsRight="Alt+Right";
            general.LargeDelayMilliseconds=1750;
            Assert.Equal(1.75,Seek(Keys.Alt|Keys.Right));
        }
        finally
        {
            (keys.MainVideo1FrameLeft,keys.MainVideoXLMsRight,keys.MainVideo1000MsLeft,keys.MainVideo1000MsRight,general.CurrentFrameRate,general.LargeDelayMilliseconds)=saved;
        }
    }

    [Fact]
    public void MixedFilesSkipDeletedInputs()
    {
        var tracks = new List<VideoPreviewGeneratorSub> {
            new VideoPreviewGeneratorSub { SourceSubtitleIndex=1, Title="Director's \"cut\"", Language="en" },
            new VideoPreviewGeneratorSub { IsNew=true, FileName="deleted.srt" },
            new VideoPreviewGeneratorSub { IsNew=true, FileName="new.srt", Language="ru" },
            new VideoPreviewGeneratorSub { SourceSubtitleIndex=0, IsForced=true },
        };
        foreach(var ext in new[]{"mkv","mp4"})
        {
            using var proc = VideoPreviewGenerator.GenerateSoftCodedVideoFile("in.mkv",tracks,new List<VideoPreviewGeneratorSub>{tracks[1]},"output."+ext,null);
            var args = proc.StartInfo.Arguments;
            Assert.False(args.Contains("deleted.srt"));
            Assert.True(args.Contains("-map 0:s:1 -map 1:s:0 -map 0:s:0"));
            Assert.True(args.Contains("-map 0:a?"));
            Assert.Equal(ext=="mkv",args.Contains("-map 0:t?"));
            Assert.True(args.Contains("title=\"Director's 'cut'\""));
            Assert.True(args.Contains("-metadata:s:s:1 language=rus"));
            Assert.True(args.Contains("-disposition:s:2 forced"));
        }
    }

    [Fact]
    public void CompareKeepsPreviousReferenceWhenFileDisappears()
    {
        using var form = new Nikse.SubtitleEdit.Forms.Compare();
        var left = new Subtitle();
        left.Paragraphs.Add(new Paragraph("left",100,500));
        var right = new Subtitle();
        right.Paragraphs.Add(new Paragraph("right",100,500));
        form.Initialize(left,"left.srt",right,"old.srt");
        var load = form.GetType().GetMethod("LoadAndCompare",BindingFlags.Instance | BindingFlags.NonPublic);
        var label = form.Controls.Find("labelSubtitle2",true).Single();
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".srt");
        var before = Nikse.SubtitleEdit.Core.SubtitleFormats.Ebu.OverrideReadFrameRate;
        try
        {
            Nikse.SubtitleEdit.Core.SubtitleFormats.Ebu.OverrideReadFrameRate = 24;
            load.Invoke(form,new object[]{2,file});
            Assert.Equal("old.srt",label.Text);
            System.IO.File.WriteAllText(file,"");
            load.Invoke(form,new object[]{2,file});
            Assert.Equal("old.srt",label.Text);
            System.IO.File.WriteAllText(file,"1\r\n00:00:00,100 --> 00:00:00,500\r\nchanged\r\n");
            load.Invoke(form,new object[]{2,file});
            Assert.Equal(file,label.Text);
            Assert.Equal(24d,Nikse.SubtitleEdit.Core.SubtitleFormats.Ebu.OverrideReadFrameRate);
        }
        finally
        {
            Nikse.SubtitleEdit.Core.SubtitleFormats.Ebu.OverrideReadFrameRate=before;
            System.IO.File.Delete(file);
        }
    }
}
