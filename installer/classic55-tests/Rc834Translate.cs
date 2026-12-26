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
using Nikse.SubtitleEdit.Core.Translate;
using System.Threading;
using System.Threading.Tasks;
public class Rc734Translate {
 const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static object Get(object o,string name)=>o.GetType().GetField(name,B).GetValue(o);
 static void Set(object o,string name,object value)=>o.GetType().GetField(name,B).SetValue(o,value);
 sealed class FakeTranslator:IAutoTranslator {
 public int Calls;public string Name=>"Offline test";public string Url=>"https://invalid.example";public string Error{get;set;}public int MaxCharacters=>1000;public void Initialize(){}
 public List<TranslationPair> GetSupportedSourceLanguages()=>new List<TranslationPair>{new TranslationPair("English","en")};
 public List<TranslationPair> GetSupportedTargetLanguages()=>new List<TranslationPair>{new TranslationPair("Russian","ru")};
 public Task<string> Translate(string text,string from,string to,CancellationToken token){Calls++;return Task.FromResult("Translated "+text);}
 public override string ToString()=>Name;
 }
 [Fact] public void SingleRowKeepsScrollSelectionFocusAndSkipsIdleTick(){
 var sub=new Subtitle();for(int i=0;i<100;i++)sub.Paragraphs.Add(new Paragraph("Cue "+i,i*2000,i*2000+1000){Number=i+1});
 using var form=new AutoTranslate(sub,new Subtitle(sub,false),"",Encoding.UTF8);
 form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.ShowInTaskbar=false;form.Show();Application.DoEvents();
 var fake=new FakeTranslator();
 var engine=(NikseComboBox)Get(form,"nikseComboBoxEngine");
 engine.SelectedIndexChanged-=(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),form,typeof(AutoTranslate).GetMethod("nikseComboBoxEngine_SelectedIndexChanged",B));
 engine.Items.Add(fake);engine.SelectedItem=fake;Set(form,"_autoTranslator",fake);
 var from=(NikseComboBox)Get(form,"comboBoxSource");from.Items.Clear();from.Items.Add(new TranslationPair("English","en"));from.SelectedIndex=0;
 var to=(NikseComboBox)Get(form,"comboBoxTarget");to.Items.Clear();to.Items.Add(new TranslationPair("Russian","ru"));to.SelectedIndex=0;
 var target=(SubtitleListView)Get(form,"subtitleListViewTarget");
 target.Focus();target.SelectedIndices.Clear();target.Items[45].Selected=true;target.TopItem=target.Items[41];Application.DoEvents();
 var first=target.TopItem.Index;var item=target.Items[45];
 typeof(AutoTranslate).GetMethod("translateCurrentLineToolStripMenuItem1_Click",B).Invoke(form,new object[]{null,null});
 var clock=Stopwatch.StartNew();while((bool)Get(form,"_translationInProgress")&&clock.ElapsedMilliseconds<8000){Application.DoEvents();Thread.Sleep(10);}
 Assert.Equal(1,fake.Calls);Assert.True(item.SubItems[target.ColumnIndexText].Text.Contains("Translated"));Assert.True(target.ContainsFocus);
 Assert.Equal(first,target.TopItem.Index);Assert.True(item.Selected);
 typeof(AutoTranslate).GetMethod("TimerUpdate_Tick",B).Invoke(form,new object[]{null,null});
 Assert.True(ReferenceEquals(item,target.Items[45]));Assert.Equal(first,target.TopItem.Index);
 }
}
