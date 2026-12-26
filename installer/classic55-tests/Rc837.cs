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

public class Rc837 : IDisposable {
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
 readonly GeneralSettings g=Configuration.Settings.General;
 readonly ToolsSettings tools=Configuration.Settings.Tools;
 readonly Action restore;
 public Rc837(){
 var orig=(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowFrameRate,g.Language);
 var limits=(tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit);
 restore=()=>{(g.UseTimeFormatHHMMSSFF,g.CurrentFrameRate,g.StartLoadLastFile,g.LayoutNumber,g.ShowToolbarFormat,g.ShowFrameRate,g.Language)=orig;
 (tools.DurationLimitMinimumMs,tools.DurationLimitMaximumMs,tools.ApplyMinimumDurationLimit,tools.ApplyMaximumDurationLimit)=limits;};
 g.Language="en-US";g.UseTimeFormatHHMMSSFF=false; g.StartLoadLastFile=false;g.LayoutNumber=LayoutManager.LayoutNoVideo;
 }
 public void Dispose()=>restore();
 [Fact] public void IndependentHistory(){
    var settings=Configuration.Settings;
    var old=settings.RecentFiles;
    var show=g.ShowRecentFiles;
    try{
       g.ShowRecentFiles=true;
       var h=settings.RecentFiles=new RecentFilesSettings();
       var path=Path.Combine(AppContext.BaseDirectory,"a&b.mkv");
       h.RememberVideo(path);
       using var main=new Main{Location=new Point(-30000,-30000),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false};
       typeof(Main).GetMethod("UpdateRecentFilesUI",B).Invoke(main,null);
       Assert.Equal(1,h.Videos.Count);
       h.Files.Add(new RecentFileEntry{FileName="sub.srt",VideoFileName="association.mkv"});
       var menu=(ToolStripMenuItem)typeof(Main).GetField("toolStripMenuItemVideo",B).GetValue(main);
       var videos=(ToolStripMenuItem)menu.DropDownItems["classicRecentVideos"];
       void OpenMenu()=>typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow",B).Invoke(menu,new object[]{EventArgs.Empty});
       OpenMenu();
       Assert.Equal(3,videos.DropDownItems.Count);
       Assert.Equal(path,videos.DropDownItems[0].ToolTipText);
       videos.DropDownItems["classicClearRecentVideos"].PerformClick();
       OpenMenu();
       Assert.False(videos.Enabled);
       Assert.Equal(0,h.Videos.Count);
       Assert.Equal("association.mkv",h.Files.Single().VideoFileName);
       menu.HideDropDown();
       h.RememberVideo(path);
       h.Files.Clear();
       typeof(Main).GetMethod("UpdateRecentFilesUI",B).Invoke(main,null);
       Assert.Equal(path,h.Videos.Single());

    }finally{settings.RecentFiles=old;g.ShowRecentFiles=show;}
 }
 [Theory]
 [InlineData(true,0,600)]
 [InlineData(true,2,600)]
 [InlineData(false,2,1000)]
 public void ShotBoundary(bool enabled,int gap,int expected){
    g.CurrentFrameRate=25;
    var profile=Configuration.Settings.BeautifyTimeCodes.Profile;
    var old=profile.OutCuesGap;
    try{
       profile.OutCuesGap=gap;
       using var f=new ApplyDurationLimits();
       var sub=new Subtitle();
       sub.Paragraphs.Add(new Paragraph("one",0,200));
       T Field<T>(string name)=>(T)typeof(ApplyDurationLimits).GetField(name,B).GetValue(f);
       Field<CheckBox>("checkBoxMinDuration").Checked=true;
       Field<CheckBox>("checkBoxMaxDuration").Checked=false;
       Field<CheckBox>("checkBoxCheckShotChanges").Checked=enabled;
       Field<NikseUpDown>("numericUpDownDurationMin").Value=1000;
       var shots=new List<double>{0.8,0.2,0.6,0.2};
       f.Initialize(sub,shots);
       typeof(ApplyDurationLimits).GetMethod("buttonOK_Click",B).Invoke(f,new object[]{null,EventArgs.Empty});
       Assert.Equal(expected,(int)f.FixedSubtitle.Paragraphs[0].EndTime.TotalMilliseconds);
       Assert.Equal(0.8,shots[0]);
    }finally{profile.OutCuesGap=old;}
 }
 [Theory]
 [InlineData(true)]
 [InlineData(false)]
 public void ErrorAndCommandRows(bool enter){
    var errors=new[]{1,2}.Select(n=>new ClassicLineError{Number=n,Cue=new Paragraph("cue"+n,0,400),Detail="Error"}).ToList();
    using var error=new ClassicErrorList(errors,2,"sub.srt");
    using var commands=new ClassicCommandPaletteForm(new[]{1,2}.Select(n=>new ClassicPaletteCommand{Id="id"+n,Name="command"+n,Group="Test",Execute=()=>true}));
    foreach(Form form in new Form[]{error,commands}){
       form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);form.ShowInTaskbar=false;
       form.Show();Application.DoEvents();
       var grid=(DataGridView)form.GetType().GetField(form==error?"_grid":"_list",B).GetValue(form);
       grid.CurrentCell=grid.Rows[1].Cells[0];
       grid.Rows[1].Selected=true;
       void Click(int row)=>typeof(DataGridView).GetMethod("OnCellDoubleClick",B).Invoke(grid,new object[]{new DataGridViewCellEventArgs(0,row)});
       Click(-1);Assert.Equal(DialogResult.None,form.DialogResult);
       if(!enter)Click(1);
       else if(form==commands)typeof(ClassicCommandPaletteForm).GetMethod("ProcessCmdKey",B).Invoke(form,new object[]{new Message(),Keys.Enter});
       else typeof(Control).GetMethod("OnKeyDown",B).Invoke(grid,new object[]{new KeyEventArgs(Keys.Enter)});
       Assert.Equal(DialogResult.OK,form.DialogResult);
       if(form==error)Assert.Equal(2,error.SelectedError.Number);
       else Assert.Equal("id2",commands.SelectedCommand.Id);
       form.Close();
       Application.DoEvents();
    }
 }

 [Theory]
 [InlineData(true)]
 [InlineData(false)]
 public void ChapterAndOcrRows(bool enter){
    using var toolsForm=new ClassicVideoToolsForm("");
    using var ocr=new ClassicVideoOcr("");
    foreach(Form form in new Form[]{toolsForm,ocr}){
       T Get<T>(string name)=>(T)form.GetType().GetField(name,B).GetValue(form);
       var grid=Get<DataGridView>(form==ocr?"_lines":"_chapters");
       if(form==toolsForm){
          typeof(ClassicVideoToolsForm).GetField("_info",B).SetValue(form,new ClassicMediaInfo{Seconds=3});
          Get<Button>("_previewCut").Enabled=true;
          grid.Rows.Add(6,"outside");
       }else{
          var i=grid.Rows.Add();
          grid.Rows[i].Tag=new Paragraph("cue",1000,2000);
          Get<NumericUpDown>("_seconds").Maximum=10;
          Get<NumericUpDown>("_seconds").Value=0;
       }
       grid.CurrentCell=grid.Rows[0].Cells[0];
       void Click(int row)=>typeof(DataGridView).GetMethod("OnCellDoubleClick",B).Invoke(grid,new object[]{new DataGridViewCellEventArgs(0,row)});
       var initial=form==ocr?"":Get<Label>("_status").Text;
       Click(-1);
       if(form==ocr)Assert.Equal(0m,Get<NumericUpDown>("_seconds").Value);
       else Assert.Equal(initial,Get<Label>("_status").Text);
       if(enter)typeof(Control).GetMethod("OnKeyDown",B).Invoke(grid,new object[]{new KeyEventArgs(Keys.Enter)});
       else Click(0);
       if(form==ocr)Assert.True(Get<NumericUpDown>("_seconds").Value>0);
       else Assert.True(Get<Label>("_status").Text!=initial);
    }
 }
}
