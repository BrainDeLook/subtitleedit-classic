using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
namespace Classic54Tests;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

public class Rc836 : IDisposable {
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
 readonly GeneralSettings g=Configuration.Settings.General;
 readonly ToolsSettings tools=Configuration.Settings.Tools;
 readonly Action restore;
 public Rc836(){
 var orig=(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowFrameRate,g.Language);
 var limits=(tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit);
 restore=()=>{(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowFrameRate,g.Language)=orig;
 (tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit)=limits;};
 g.Language="en-US";g.UseTimeFormatHHMMSSFF=false; g.StartLoadLastFile=false;g.LayoutNumber=LayoutManager.LayoutNoVideo;
 }
 public void Dispose()=>restore();
 [Theory]
 [InlineData(5000)]
 [InlineData(1000)]
 [InlineData(500)]
 public void Limits(int max){
    using var f=new ApplyDurationLimits();
    var sub=new Subtitle();
    sub.Paragraphs.Add(new Paragraph("one",0,200));
    sub.Paragraphs.Add(new Paragraph("two",600,800));
    sub.Paragraphs.Add(new Paragraph("three",3000,3400));
    T Field<T>(string name)=>(T)typeof(ApplyDurationLimits).GetField(name,B).GetValue(f);
    typeof(ApplyDurationLimits).GetProperty("SelectedRows",B).SetValue(f,new HashSet<int>{0,2});
    Field<CheckBox>("checkBoxMinDuration").Checked=true;
    Field<CheckBox>("checkBoxMaxDuration").Checked=true;
    Field<NikseUpDown>("numericUpDownDurationMin").Value=1000;
    Field<NikseUpDown>("numericUpDownDurationMax").Value=max;
    f.Initialize(sub);
    typeof(ApplyDurationLimits).GetMethod("GeneratePreviewReal",B).Invoke(f,null);
    typeof(ApplyDurationLimits).GetMethod("buttonOK_Click",B).Invoke(f,new object[]{null,EventArgs.Empty});
    if(max<=1000){Assert.Equal(DialogResult.None,f.DialogResult);return;}
    Assert.Equal(DialogResult.OK,f.DialogResult);
    Assert.Equal(600-g.MinimumMillisecondsBetweenLines,(int)f.FixedSubtitle.Paragraphs[0].EndTime.TotalMilliseconds);
    Assert.Equal(800,(int)f.FixedSubtitle.Paragraphs[1].EndTime.TotalMilliseconds);
    Assert.Equal(4000,(int)f.FixedSubtitle.Paragraphs[2].EndTime.TotalMilliseconds);
 }
 [Fact] public void HistoryAndEmptyText(){
    var prefs=Settings.GetSettings();
    for(int i=0;i<30;i++)prefs.RecentFiles.RememberVideo(@"C:\video"+i+".mkv");
    prefs.RecentFiles.RememberVideo(@"C:\VIDEO10.mkv");
    var file=Path.Combine(AppContext.BaseDirectory,"recent36.xml");
    Settings.CustomSerialize(file,prefs);
    var videos=Settings.CustomDeserialize(file).RecentFiles.Videos;
    Assert.Equal(25,videos.Count);Assert.Equal(@"C:\VIDEO10.mkv",videos[0]);
    Assert.Equal(25,videos.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
    main.Show();Application.DoEvents();
    var editor=(SETextBox)typeof(Main).GetField("textBoxListViewText",B).GetValue(main);
    bool old=g.RightToLeftMode;
    try{
       foreach(bool rtl in new[]{true,false}){
           g.RightToLeftMode=rtl;
           editor.Text=rtl?"Hello":"שלום";
           editor.Text="";
           Assert.Equal(rtl?RightToLeft.Yes:RightToLeft.No,editor.RightToLeft);
       }
    }finally{g.RightToLeftMode=old;}
 }
 [Fact] public void TrackSwitch(){
    using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
    main.Show();Application.DoEvents();
    var path=Environment.GetEnvironmentVariable("CLASSIC_TEST_MKV");
    bool remote=path!=null;
    if(!remote){path=Path.Combine(AppContext.BaseDirectory,"test36.mkv"); File.WriteAllBytes(path,new byte[150000]);}
    typeof(Main).GetField("_videoFileName",B).SetValue(main,path);
    var counts=new int[2];
    for(int i=0;i<2;i++){
       var cache=WavePeakGenerator.GetPeakWaveFileName(path,i);
       Assert.True(Path.GetFullPath(cache).StartsWith(AppContext.BaseDirectory,StringComparison.OrdinalIgnoreCase),cache);
       if(remote){
           using var gen=new WavePeakGenerator(Path.Combine(Environment.GetEnvironmentVariable("CLASSIC_WAVE_DIR"),"t"+i+".wav"));
           gen.GeneratePeaks(0,cache);
       }else WavePeakGenerator.GenerateEmptyPeaks(cache,6+3*i);
       counts[i]=WavePeakData.FromDisk(cache).Peaks.Count;
    }
    Assert.True(counts[0]!=counts[1]);
    var task=typeof(Main).GetField("_classicWaveformTask",B);
    var request=typeof(Main).GetMethod("RequestCachedWaveform",B);
    foreach(var seq in new[]{new[]{0},new[]{1},new[]{0,1,0},new[]{1,0,1}}){
       var sw=Stopwatch.StartNew();
       foreach(var i in seq){
           typeof(Main).GetField("_videoAudioTrackNumber",B).SetValue(main,i);
           request.Invoke(main,new object[]{path,i,true});
       }
       var pending=(System.Threading.Tasks.Task)task.GetValue(main);
       Assert.False(pending.IsCompleted);
       while(!pending.IsCompleted && sw.ElapsedMilliseconds<20000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
       Assert.True(pending.IsCompleted);
       Assert.True(pending==task.GetValue(main),"unexpected regeneration");
       Assert.Equal(counts[seq.Last()],main.audioVisualizer.WavePeaks.Peaks.Count);
       Console.WriteLine("cache remote="+remote+" tracks="+string.Join(",",seq)+" peaks="+counts[seq.Last()]+" ms="+sw.ElapsedMilliseconds);
    }
 }

 [Theory]
 [InlineData(true)]
 [InlineData(false)]
 public void DialogRows(bool enter){
    var sub=new Subtitle();
    sub.Paragraphs.Add(new Paragraph("one",0,1000){Bookmark="a",Number=1});
    sub.Paragraphs.Add(new Paragraph("two",2000,3000){Bookmark="b",Number=2});
    var encoding=new ChooseEncoding();
    var sample=Path.Combine(AppContext.BaseDirectory,"dialog36.txt");
    File.WriteAllText(sample,"Hello",Encoding.UTF8);
    encoding.Initialize(sample);
    var ts=new TransportStreamSubtitleChooser();
    var parser=new Nikse.SubtitleEdit.Core.ContainerFormats.TransportStream.TransportStreamParser();
    var transport=Path.Combine(AppContext.BaseDirectory,"dialog36.ts");
    File.WriteAllBytes(transport,new byte[188*10]);
    using(var input=File.OpenRead(transport))parser.Parse(input,null);
    parser.TeletextSubtitlesLookup=new SortedDictionary<int,SortedDictionary<int,List<Paragraph>>>{
       [100]=new SortedDictionary<int,List<Paragraph>>{[101]=sub.Paragraphs,[102]=sub.Paragraphs}};
    typeof(TransportStreamSubtitleChooser).GetMethod("Initialize",B).Invoke(ts,new object[]{parser,transport});
    var dvd=new DvdSubRipChooseLanguage();
    var reader=new Nikse.SubtitleEdit.Core.VobSub.VobSubParser(true);
    string Source([System.Runtime.CompilerServices.CallerFilePath] string file="")=>Path.GetDirectoryName(file);
    reader.Open(Path.Combine(Source(),"../../src/Tests/Files/sample_VodSub_stuffingBytes.sub"));
    var packs=reader.MergeVobSubPacks();
    typeof(DvdSubRipChooseLanguage).GetMethod("Initialize",B).Invoke(dvd,new object[]{new List<Nikse.SubtitleEdit.Core.VobSub.VobSubMergedPack>{packs[0],packs[0]},reader.IdxPalette,new List<string>(),null});
    var find=new FindSubtitleLine();
    find.Initialize(sub.Paragraphs,"");
    var previousTags=Configuration.Settings.SubtitleSettings.AssaOverrideTagHistory;
    Configuration.Settings.SubtitleSettings.AssaOverrideTagHistory=new List<string>{"One","Two"};
    try{
    var history=new Nikse.SubtitleEdit.Forms.Assa.TagHistory();
    var profiles=new List<RulesProfile>{new RulesProfile{Name="One"},new RulesProfile{Name="Two"}};
    foreach(var pair in new (Form form,string name)[]{
       (new MatroskaSubtitleChooser("MKV"),"listView1"),(new MatroskaSubtitleChooser("MP4"),"listView1"),
       (new BookmarksGoTo(sub),"listViewBookmarks"),(new ShotChangesList("example.srt",new List<double>{1,2}),"listViewShotChanges"),
       (ts,"_trackDetails"),(dvd,"listBox1"),(encoding,"listView1"),(history,"listBoxHistory"),(find,"subtitleListView1"),(new ProfileChoose(profiles,"One"),"listViewProfiles")}){
       using var f=pair.form;
       var list=(Control)f.GetType().GetField(pair.name,B).GetValue(f);
       if(f is MatroskaSubtitleChooser){
           var lv=(ListView)list;
           lv.Visible=true;
           ((Control)f.GetType().GetField("listBox1",B).GetValue(f)).Visible=false;
           lv.Items.Add("One");lv.Items.Add("Two");
       }
       f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.ShowInTaskbar=false;
       f.Show();list.Focus();Application.DoEvents();
       Rectangle rect;
       if(list is ListBox box){
           box.SelectedIndex=1;rect=box.GetItemRectangle(1);
       }else{
           var lv=(ListView)list;
           if(f==encoding)while(lv.Items.Count>2)lv.Items.RemoveAt(lv.Items.Count-1);
           lv.SelectedIndices.Clear();lv.Items[1].Selected=true;lv.Items[1].Focused=true;
           rect=lv.GetItemRect(1);
       }
       void Click(int y)=>typeof(Control).GetMethod("OnMouseDoubleClick",B).Invoke(list,new object[]{new MouseEventArgs(MouseButtons.Left,2,6,y,0)});
       Click(list.ClientSize.Height-3);
       if(list is ListView view && view.HeaderStyle!=ColumnHeaderStyle.None)Click(1);
       Assert.True(f.DialogResult==DialogResult.None,pair.name+" blank/header");
       if(enter){
           Control target=f.KeyPreview?f:list;
           var e=new KeyEventArgs(Keys.Enter);
           var key=typeof(Control).GetMethod("OnKeyDown",B);
           key.Invoke(target,new object[]{e});
           if(target!=list && !e.Handled && f.DialogResult==DialogResult.None)key.Invoke(list,new object[]{e});
       }else Click(rect.Top+3);
       Assert.True(f.DialogResult==DialogResult.OK || f==find && f.IsDisposed,pair.name+" activation enter="+enter);
       if(f==ts)Assert.Equal(1,ts.SelectedIndex);
       if(f is MatroskaSubtitleChooser track)Assert.Equal(1,track.SelectedIndex);
       if(f is BookmarksGoTo bookmark)Assert.Equal(1,bookmark.BookmarkIndex);
       if(f==find)Assert.Equal(1,find.SelectedIndex);
       if(f is ShotChangesList shots)Assert.Equal(2.0,shots.ShotChangeSeconds);
       if(f==history)Assert.Equal("Two",history.HistoryStyle);
       Console.WriteLine("OK "+pair.name+" "+enter);
    }
    }finally{Configuration.Settings.SubtitleSettings.AssaOverrideTagHistory=previousTags;}
 }

 [Fact] public void SelectedLimitsFromMenu(){
    using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
    main.Show();Application.DoEvents();
    T Field<T>(string name)=>(T)typeof(Main).GetField(name,B).GetValue(main);
    var sub=Field<Subtitle>("_subtitle");
    sub.Paragraphs.Clear();
    sub.Paragraphs.Add(new Paragraph("one",0,200){Number=1});
    sub.Paragraphs.Add(new Paragraph("two",600,800){Number=2});
    sub.Paragraphs.Add(new Paragraph("three",3000,3400){Number=3});
    var list=Field<SubtitleListView>("SubtitleListview1");
    typeof(SubtitleListView).GetMethod("Fill",B,null,new[]{typeof(Subtitle),typeof(Subtitle)},null).Invoke(list,new object[]{sub,null});
    list.Items[0].Selected=true;list.Items[2].Selected=true;
    var menu=Field<ToolStripMenuItem>("toolStripMenuItemSelectedLines");
    var action=menu.DropDownItems["classicSelectedDurationLimits"];
    Assert.True(action!=null && !string.IsNullOrEmpty(action.Text));
    using var timer=new System.Windows.Forms.Timer{Interval=45};
    timer.Tick+=(_,_)=>{
       var dialog=Application.OpenForms.OfType<ApplyDurationLimits>().FirstOrDefault();
       if(dialog==null)return;
       timer.Stop();
       T Get<T>(string name)=>(T)dialog.GetType().GetField(name,B).GetValue(dialog);
       Get<CheckBox>("checkBoxMinDuration").Checked=true;
       Get<CheckBox>("checkBoxMaxDuration").Checked=false;
       Get<NikseUpDown>("numericUpDownDurationMin").Value=1000;
       Get<Button>("buttonOK").PerformClick();
    };
    timer.Start();
    action.PerformClick();
    Assert.Equal(600-g.MinimumMillisecondsBetweenLines,(int)sub.Paragraphs[0].EndTime.TotalMilliseconds);
    Assert.Equal(800,(int)sub.Paragraphs[1].EndTime.TotalMilliseconds);
    Assert.Equal(4000,(int)sub.Paragraphs[2].EndTime.TotalMilliseconds);
 }
}
