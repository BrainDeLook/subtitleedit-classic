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
public class ClassicRc734Checks
{
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
 [Theory]
 [InlineData(0,0,true,1.0)]
 [InlineData(1,0,true,90.5)]
 [InlineData(1,1500,true,89.0)]
 [InlineData(0,3000,true,0.0)]
 [InlineData(1,0,false,0.0)]
 [InlineData(99,0,true,0.0)]
 [InlineData(-1,0,true,0.0)]
 public void RestoredPlayerStart(int row,int offset,bool remember,double expected){
 var sub=new Subtitle();
 sub.Paragraphs.Add(new Paragraph("one",1000,2000));
 sub.Paragraphs.Add(new Paragraph("two",90500,92000));
 var entry=new RecentFileEntry{FirstSelectedIndex=row,VideoOffsetInMs=offset};
 var start=typeof(Main).GetMethod("RestoredStartSeconds",BindingFlags.NonPublic|BindingFlags.Static);
 Assert.Equal(expected,(double)start.Invoke(null,new object[]{sub,entry,remember}));
 }
 [Fact] public void ShotsStayCorrectAfterBatchAndReverseEdits(){
 using var view=new SubtitleListView();view.InitializeLanguage(LanguageSettings.Current.General,Configuration.Settings);
 view.ShowShotColumn(SubtitleListView.SubtitleColumn.ShotIn,"in");view.ShowShotColumn(SubtitleListView.SubtitleColumn.ShotOut,"out");
 var sub=new Subtitle();for(int i=0;i<420;i++)sub.Paragraphs.Add(new Paragraph("test",i*500,i*500+470));
 typeof(SubtitleListView).GetMethod("Fill",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(Subtitle),typeof(Subtitle)},null).Invoke(view,new object[]{sub,null});
 var cuts=Enumerable.Range(0,2000).Select(i=>i*.25).ToList();
 void Refresh()=>view.UpdateShotChangeOffsets(cuts,Configuration.Settings.BeautifyTimeCodes.Profile,25,false);
 Refresh();
 for(int i=419;i>=0;i--){
 var p=sub.Paragraphs[i];p.StartTime.TotalMilliseconds=(i%63)*125;
 p.EndTime.TotalMilliseconds=p.StartTime.TotalMilliseconds+473+i%11*19;
 for(int n=0;n<3;n++)view.SetStartTimeAndDurationBackground(i,p,sub.GetParagraphOrDefault(i+1),sub.GetParagraphOrDefault(i-1));}
 typeof(SubtitleListView).GetMethod("SetStartAndDurationTimerTick",B).Invoke(view,new object[]{null,EventArgs.Empty});
 string[] Data()=>view.Items.Cast<ListViewItem>().Select(row=>row.SubItems[view.ColumnIndexShotIn].Text+"|"+row.SubItems[view.ColumnIndexShotOut].Text).ToArray();
 var batch=Data(); Refresh(); Assert.True(Data().SequenceEqual(batch),"offset mismatch");
 for(int i=0;i<420;i++){var p=sub.Paragraphs[i];view.SetStartTimeAndDuration(i,p,sub.GetParagraphOrDefault(i+1),sub.GetParagraphOrDefault(i-1));}
 Assert.True(Data().SequenceEqual(batch),"offset mismatch");Assert.True(batch.Distinct().Count()>5,string.Join(",",batch.Distinct()));
 }
 [Fact] public void MixedRtlKeepsStartWhenResized(){
 using var font=new Font("Arial",14);
 var painter=new ClassicGridPainter();
 foreach(int w in new[]{210,89,165}){
 using var bmp=new Bitmap(w+30,42);using var g=Graphics.FromImage(bmp);g.Clear(Color.White);
 painter.Draw(g,new Rectangle(15,2,w,36),"<font color=\"#ff0000\">مرحبا</font> <i>بالعالم</i> "+new string('س',120),font,Color.Black,Color.White,false,true,ClassicGridFormattingMode.ShowFormatting);
 bool red=false;for(int x=0;x<bmp.Width;x++)for(int y=0;y<42;y++){
 var p=bmp.GetPixel(x,y); if(x<15||x>=w+15)Assert.Equal(Color.White.ToArgb(),p.ToArgb());
 if(x>w-50 && p.R>p.G+40)red=true;}
 Assert.True(red,"red RTL prefix missing");
 }}
 [Fact] public void NewTrackAndCloseDiscardQueuedTiles(){
 var path=Path.Combine(AppContext.BaseDirectory,"tiles");Directory.CreateDirectory(path);
 File.WriteAllText(Path.Combine(path,"Info.xml"),"<Info><NFFT>32</NFFT><ImageWidth>12</ImageWidth><SampleDuration>0.1</SampleDuration></Info>");
 using(var tile=new Bitmap(12,16))tile.Save(Path.Combine(path,"0.gif"),System.Drawing.Imaging.ImageFormat.Gif);
 using var v=new AudioVisualizer();v.CreateControl();
 var prop=typeof(AudioVisualizer).GetField("_spectrogram",B);
 for(int n=0;n<12;n++){
 v.SetSpectrogram(SpectrogramData.FromDisk(path));
 var current=n%2==0?new SpectrogramData(32,12,.1,new[]{new Bitmap(12,16)}):null;
 v.SetSpectrogram(current);
 for(int i=0;i<10;i++){System.Threading.Thread.Sleep(3);Application.DoEvents();}
 Assert.True(ReferenceEquals(prop.GetValue(v),current));}
 v.SetSpectrogram(SpectrogramData.FromDisk(path));
 for(int i=0;i<150&&!v.IsSpectrogramAvailable;i++){System.Threading.Thread.Sleep(5);Application.DoEvents();}
 Assert.True(v.IsSpectrogramAvailable);v.SetSpectrogram(null);Assert.True(!v.IsSpectrogramAvailable);
 }
 [Fact] public void StreamTextDoubleClickPreservesBothCheckStates(){
 var t=typeof(ClassicVideoToolsForm).GetNestedType("StreamList",BindingFlags.NonPublic);
 using var list=(CheckedListBox)Activator.CreateInstance(t,true); list.CheckOnClick=true;
 list.Items.Add("English",true);list.Items.Add("Russian",false);list.CreateControl();
 foreach(var i in new[]{0,1}){
 var p=list.GetItemRectangle(i);var pos=(IntPtr)(((p.Top+4)<<16)+45);
 foreach(int msg in new[]{513,514,515,514}){
 var m=Message.Create(list.Handle,msg,IntPtr.Zero,pos);t.GetMethod("WndProc",B).Invoke(list,new object[]{m});}
 Assert.True(list.GetItemChecked(0));Assert.True(!list.GetItemChecked(1));}
 }
 [Fact] public void ModelsAndPlacement(){
 var old="baidu/ernie-5.5-flash-preview:free";
 Assert.True(OpenRouterTranslate.ResolveModel(old,null).EndsWith(":free"));
 Assert.Equal(old,OpenRouterTranslate.ResolveModel(old,"https://custom.invalid"));
 Assert.Equal(ChatGptTranslate.DefaultModel,ChatGptTranslate.ResolveModel("gpt-5",null));
 Assert.Equal("gpt-5",ChatGptTranslate.ResolveModel("gpt-5","https://custom.invalid"));
 var method=typeof(ClassicAssistedSplitManager).GetMethod("PreserveAssaPlacement",BindingFlags.Static|BindingFlags.NonPublic);
 (string,string) Split(string a,string b)=>((string,string))method.Invoke(null,new object[]{a,b});
 Assert.Equal(@"{\an8}{\pos(10,20)}B",Split(@"{\an8\pos(10,20)}A","B").Item2);
 Assert.Equal("B",Split(@"{\move(1,2,3,4)\t(\clip(1,2,3,4)\an8)}A","B").Item2);
 Assert.Equal(@"{\an1}A",Split("A",@"{\an1}B").Item1);
 }
 [Fact] public void RuleIgnoresBlankArea(){
 using var dialog = new Form();
 var list=new ListBox { Height=120 };
 dialog.Controls.Add(list);
 list.Items.AddRange(new object[]{"First","Second"});
 list.SelectedIndex=0;
 var handle=list.Handle;
 void Click(int y)=>typeof(MultipleReplace).GetMethod("ActivateMatchingRule",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{list,new MouseEventArgs(MouseButtons.Left,2,3,y,0)});
 Click(list.Height-3);
 Assert.Equal(DialogResult.None,dialog.DialogResult);
 Click(list.GetItemRectangle(1).Top+3);
 Assert.Equal(DialogResult.OK,dialog.DialogResult);
 Assert.Equal(1,list.SelectedIndex);
 }
}


public class Rc8NamesOverlapTests
{
    private object matcher;
    private void NewMatcher(string[] names) => matcher = Activator.CreateInstance(typeof(Main).Assembly.GetType("Nikse.SubtitleEdit.Forms.FixNamesLogic"), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[]{names,""},null);
    private string Apply(string text,ISet<string> names) => (string)matcher.GetType().GetMethod("Apply",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(matcher,new object[]{text,names});
    private IEnumerable<(string Name,bool IsChecked)> Find(Subtitle subtitle) => (IEnumerable<(string,bool)>)matcher.GetType().GetMethod("FindNames",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(matcher,new object[]{subtitle,"en_US"});
    [Theory]
    [InlineData("PayPal or Paypal", "PayPal or Paypal")]
    [InlineData("PayPal or Paypal or paypal", "PayPal or Paypal or PayPal")]
    [InlineData("Cape Cod and cod", "Cape Cod and COD")]
    [InlineData("2 < cod > 1", "2 < COD > 1")]
    [InlineData("cape cod and cod", "Cape Cod and COD")]
    [InlineData("Leonardo da Vinci and da vinci", "Leonardo da Vinci and Da Vinci")]
    [InlineData("<i>cape cod</i> or <b>cod</b>", "<i>Cape Cod</i> or <b>COD</b>")]
    [InlineData("Cape <i>Cod</i> and cod", "Cape <i>Cod</i> and COD")]
    [InlineData("cape\r\ncod and cod", "Cape\r\nCod and COD")]
    [InlineData(@"{\an8}cape {\i1}cod{\i0}", @"{\an8}Cape {\i1}Cod{\i0}")]
    [InlineData("<font face=\"cod\">pay<i>pal</i></font>", "<font face=\"cod\">Pay<i>Pal</i></font>")]
    public void PreservesFullNamesAndExactVariantsOnRepeatedRuns(string input, string expected)
    {
        NewMatcher(new[]{"COD", "Cape Cod", "Da Vinci", "Leonardo da Vinci", "PayPal", "Paypal"});
        string Fix(string text)
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph(text, 0, 1000));
            var selected = Find(subtitle).Where(n => n.IsChecked).Select(n => n.Name).ToHashSet();
            return Apply(text, selected);
        }

        Assert.Equal(expected, Fix(input));
        Assert.Equal(expected, Fix(expected));
    }

    [Fact]
    public void UnselectedFullNameStillProtectsItsParts()
    {
        NewMatcher(new[]{"COD", "Cape Cod"});
        Assert.Equal("cape cod and COD", Apply("cape cod and cod", new HashSet<string> { "COD" }));
    }
}
