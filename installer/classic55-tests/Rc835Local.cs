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

public class Rc835Local : IDisposable {
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
 readonly GeneralSettings g=Configuration.Settings.General;
 readonly ToolsSettings tools=Configuration.Settings.Tools;
 readonly Action restore;
 public Rc835Local(){
 var orig=(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowToolbarEncoding,g.ShowFrameRate,g.Language);
 var limits=(tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit);
 restore=()=>{(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowToolbarEncoding,g.ShowFrameRate,g.Language)=orig;
 (tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit)=limits;};
 g.Language="en-US";g.UseTimeFormatHHMMSSFF=false; g.StartLoadLastFile=false;g.LayoutNumber=LayoutManager.LayoutNoVideo;
 }
 public void Dispose()=>restore();
 [Theory]
 [InlineData(0,1000,1000)]
 [InlineData(1,200,1000)]
 [InlineData(2,200,1000)]
 [InlineData(3,200,1000)]
 [InlineData(4,1000,10000)]
 [InlineData(5,1000,10000)]
 public void DurationSelections(int i,int expectedFirst,int expectedSecond){
 using var f=new ApplyDurationLimits();var sub=new Subtitle();
 sub.Paragraphs.Add(new Paragraph("first",0,200){Number=1});sub.Paragraphs.Add(new Paragraph("second",3000,i>=4?13000:3200){Number=i==3?1:2});
 T Field<T>(string name)=>(T)f.GetType().GetField(name,B).GetValue(f);
 void Update()=>f.GetType().GetMethod("GeneratePreviewReal",B).Invoke(f,null);
 Field<CheckBox>("checkBoxMinDuration").Checked=i<4;Field<CheckBox>("checkBoxMaxDuration").Checked=i>=4;
 Field<NikseUpDown>("numericUpDownDurationMin").Value=1000;
 Field<NikseUpDown>("numericUpDownDurationMax").Value=5000;
 f.Initialize(sub);
 if(i!=0) {Update();Field<ListView>("listViewFixes").Items[0].Checked=false;}
 if(i>=4)Field<CheckBox>("checkBoxMinDuration").Checked=true;
 if(i==2||i==5)Update();
 f.GetType().GetMethod("buttonOK_Click",B).Invoke(f,new object[]{null,EventArgs.Empty});
 Assert.Equal(expectedFirst,(int)f.FixedSubtitle.Paragraphs[0].DurationTotalMilliseconds);
 Assert.Equal(expectedSecond,(int)f.FixedSubtitle.Paragraphs[1].DurationTotalMilliseconds);
 }
 [Fact] public void SavedSettings(){
 var dir=Path.Combine(AppContext.BaseDirectory,"prefs35");Directory.CreateDirectory(dir);
 var settings=Nikse.SubtitleEdit.Core.Settings.Settings.GetSettings();
 settings.General.ShowToolbarFormat=false;
 settings.Tools.DurationLimitMinimumMs=1034;settings.Tools.DurationLimitMaximumMs=4050;
 var file=Path.Combine(dir,"settings.xml");
 Nikse.SubtitleEdit.Core.Settings.Settings.CustomSerialize(file,settings);
 var loaded=Nikse.SubtitleEdit.Core.Settings.Settings.CustomDeserialize(file);
 Assert.False(loaded.General.ShowToolbarFormat);
 Assert.Equal(1034,loaded.Tools.DurationLimitMinimumMs);Assert.Equal(4050,loaded.Tools.DurationLimitMaximumMs);
 }
 [Fact] public void Frames(){
 g.UseTimeFormatHHMMSSFF=true;g.CurrentFrameRate=29.97;
 using var f=new ApplyDurationLimits();var sub=new Subtitle();
 sub.Paragraphs.Add(new Paragraph("one",0,34));sub.Paragraphs.Add(new Paragraph("two",1000,1066));
 T Field<T>(string name)=>(T)f.GetType().GetField(name,B).GetValue(f);
 f.Initialize(sub);
 foreach(bool min in new[]{true,false}){
 Field<CheckBox>("checkBoxMinDuration").Checked=min;Field<CheckBox>("checkBoxMaxDuration").Checked=!min;
 Field<NikseUpDown>("numericUpDownDurationMin").Value=2;
 Field<NikseUpDown>("numericUpDownDurationMax").Value=1;
 f.GetType().GetMethod("GeneratePreviewReal",B).Invoke(f,null);
 var items=Field<ListView>("listViewFixes").Items;
 Assert.Equal(1,items.Count);Assert.Equal(min?0:1,(int)items[0].Tag);
 }}
 [Fact] public void TextOcrDoesNotUseImageRules(){
 Nikse.SubtitleEdit.Logic.ClassicFormats.ClassicFormatRegistry.Register();
 using var parent=new Form();var sub=new Subtitle();
 var input=@"fr/ends tv\/o mi//ion They/re \Ne're";sub.Paragraphs.Add(new Paragraph(input,0,1000));
 using var o=new OcrFixEngine("eng","",parent,false);
 Assert.Equal(input,o.FixOcrErrors(input,sub,0,"","",false,OcrFixEngine.AutoGuessLevel.None));
 }
 [Fact] public void StablePrevious(){
 var rows=new[]{4,2,6,4,1,2}.Select(i=>new Paragraph("s",1000*i,1000*i+100)).ToList();
 var fn=typeof(Main).GetMethod("PreviousByTime",BindingFlags.NonPublic|BindingFlags.Static);
 int Prev(double ms)=>(int)fn.Invoke(null,new object[]{rows,ms});
 Assert.Equal(new[]{-1,-1,4,5,0,0,3,3},new[]{double.NaN,0,1000,3500,3990,5000,5010,6000}.Select(Prev).ToArray());
 }
 [Fact] public void OriginalPairsWithEqualStarts(){
 var work=Enumerable.Range(0,10000).Select(i=>new Paragraph("w"+i,(i/2)*500,(i/2)*500+400)).ToList();
 var orig=work.Select(p=>new Paragraph(p)).ToList();
 Assert.True(ClassicOriginalAligner.Align(work,orig).SequenceEqual(Enumerable.Range(0,work.Count)));
 }
 [Fact] public void PendingCacheTrackReturn(){
 using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
 main.Show();Application.DoEvents();
 var path=Path.Combine(AppContext.BaseDirectory,"cache-source.mp4");
 File.WriteAllBytes(path,new byte[150000]);
 typeof(Main).GetField("_videoFileName",B).SetValue(main,path);
 var gate=new System.Threading.Tasks.TaskCompletionSource<bool>();
 var task=typeof(Main).GetField("_classicWaveformTask",B);
 task.SetValue(main,gate.Task);
 var request=typeof(Main).GetMethod("RequestCachedWaveform",B);
 foreach(int n in new[]{1,2,1})request.Invoke(main,new object[]{path,n,false});
 Application.DoEvents();
 var waiting=(System.Threading.Tasks.Task)task.GetValue(main);
 Assert.False(waiting.IsCompleted);
 var file=WavePeakGenerator.GetPeakWaveFileName(path,1);
 WavePeakGenerator.GenerateEmptyPeaks(file,5);
 gate.SetResult(true);
 for(int i=0;i<500&&!waiting.IsCompleted;i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
 Assert.True(waiting.IsCompleted);
 var visual=main.audioVisualizer;
 Assert.True(visual.WavePeaks!=null,"missing cached peaks");
 }

 [Theory]
 [InlineData(true)]
 [InlineData(false)]
 public void AudioSelection(bool enter){
 using var form=new ChooseAudioTrack(new List<string>{"first","second"},-1);
 var list=(ListBox)typeof(ChooseAudioTrack).GetField("listBoxTracks",B).GetValue(form);
 var handle=list.Handle;
 Assert.Equal(0,list.SelectedIndex);
 void Click(int y)=>typeof(Control).GetMethod("OnMouseDoubleClick",B).Invoke(list,new object[]{new MouseEventArgs(MouseButtons.Left,2,4,y,0)});
 Click(list.Height-2);Assert.Equal(DialogResult.None,form.DialogResult);
 list.SelectedIndex=1;
 if(enter)typeof(Control).GetMethod("OnKeyDown",B).Invoke(list,new object[]{new KeyEventArgs(Keys.Enter)});
 else Click(list.GetItemRectangle(1).Top+3);
 Assert.Equal(DialogResult.OK,form.DialogResult);
 Assert.Equal(1,form.SelectedTrack);
 }
 [Fact] public void DialogBlankSpace(){
 foreach(var form in new Form[]{new MatroskaSubtitleChooser("MKV"),new MatroskaSubtitleChooser("MP4"),new DvdSubRipChooseLanguage(),new Nikse.SubtitleEdit.Forms.Assa.TagHistory(),new ProfileChoose(new List<RulesProfile>{new RulesProfile{Name="One"}},"One"),new BookmarksGoTo(new Subtitle()),new FindSubtitleLine(),new ShotChangesList("example.srt",new List<double>{1,2})}){
 using(form){
 foreach(var field in form.GetType().GetFields(B).Where(f=>typeof(ListView).IsAssignableFrom(f.FieldType)||typeof(ListBox).IsAssignableFrom(f.FieldType))){
 var list=(Control)field.GetValue(form);if(list==null)continue;
 var handle=list.Handle;
 typeof(Control).GetMethod("OnMouseDoubleClick",B).Invoke(list,new object[]{new MouseEventArgs(MouseButtons.Left,2,2,list.Height-3,0)});
 Assert.True(form.DialogResult==DialogResult.None,form.GetType().Name);
 }}}
 }
 [Fact] public void ToolbarAndRtl(){
 using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
 main.Show(); Application.DoEvents();
 T Field<T>(string name)=>(T)typeof(Main).GetField(name,B).GetValue(main);
 var editor=Field<SETextBox>("textBoxListViewText");
 editor.Text="שלום";Assert.Equal(RightToLeft.Yes,editor.RightToLeft);
 editor.Text="Test";Assert.Equal(RightToLeft.No,editor.RightToLeft);
 var bar=Field<ToolStrip>("toolStrip1");foreach(var button in bar.Items.OfType<ToolStripItem>().Where(i=>i is ToolStripButton || i.Name.StartsWith("classicPluginToolbar_")).ToArray())button.Available=false;
 g.ShowFrameRate=false;g.ShowToolbarEncoding=false;
 foreach(var visible in new[]{false,true}){
 g.ShowToolbarFormat=visible;
 typeof(Main).GetMethod("UpdateClassicToolbarVisibility",B).Invoke(main,null);
 Assert.Equal(visible,bar.Visible);
 Assert.Equal(!visible,Field<ToolStripMenuItem>("_formatWithoutToolbar").Available);
 }
 
 }
}
