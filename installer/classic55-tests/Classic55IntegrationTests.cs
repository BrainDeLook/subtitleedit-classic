using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Interfaces;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.NetflixQualityCheck;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
 public class Classic55IntegrationTests : IDisposable
 {
  private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"integrity-"+Guid.NewGuid().ToString("N"));
  public Classic55IntegrationTests() { Directory.CreateDirectory(_folder); }
  public void Dispose() { Directory.Delete(_folder,true); }
  private sealed class EbuHelper : Ebu.IEbuUiHelper
  {
   public byte JustificationCode {get;set;}
   public void Initialize(Ebu.EbuGeneralSubtitleInformation header,byte code,string file,Subtitle subtitle) {}
   public bool ShowDialogOk()=>true;
  }
  [Fact] public void LongStlCue_PreservesEveryExtensionAndHeaderCount()
  {
   Ebu.EbuUiHelper=new EbuHelper();
   var text="{\\an8}"+new string('x',650)+" end €";
   var source=new Subtitle();source.Paragraphs.Add(new Paragraph(text,1000,3000));
   using(var stream=new MemoryStream())
   {
    Assert.True(new Ebu().Save("long.stl",stream,source,true,new Ebu.EbuGeneralSubtitleInformation()));
    var bytes=stream.ToArray();
    Assert.True(bytes.Length>1024+128*3);
    Assert.Equal((bytes.Length-1024)/128,int.Parse(Encoding.ASCII.GetString(bytes,238,5)));
    var result=new Subtitle();new Ebu().LoadSubtitle(result,bytes);
    Assert.Equal(1,result.Paragraphs.Count);
    Assert.Equal(text,result.Paragraphs[0].Text);
   }
  }
  [Theory]
  [InlineData(100010,100020)]
  [InlineData(99900,99950)]
  [InlineData(100100,100120)]
  public void ShotChangeSuggestions_AlwaysHaveValidBoundsAtDifferentProjectFps(int start,int end)
  {
   var file=Path.Combine(_folder,"video.mkv");File.WriteAllBytes(file,new byte[131072]);
   ShotChangeHelper.SaveShotChanges(file,new List<double>{100});
   var previous=Configuration.Settings.General.CurrentFrameRate;
   try
   {
    Configuration.Settings.General.CurrentFrameRate=23.976;
    var source=new Subtitle();source.Paragraphs.Add(new Paragraph("Short cue",start,end));
    var controller=new NetflixQualityController{VideoFileName=file,FrameRate=25};
    new NetflixCheckShotChange().Check(source,controller);
    Assert.All(controller.Records.Where(r=>r.FixedParagraph!=null),r=>
      Assert.True(r.FixedParagraph.StartTime.TotalMilliseconds>=0 && r.FixedParagraph.EndTime.TotalMilliseconds>r.FixedParagraph.StartTime.TotalMilliseconds));
    Assert.Equal((double)start,source.Paragraphs[0].StartTime.TotalMilliseconds);
   }
   finally {Configuration.Settings.General.CurrentFrameRate=previous;}
  }
  private sealed class Dictionary : IDoSpell { public bool DoSpell(string word)=>word=="AI"; }
  [Fact] public void ConditionalUserRegex_PersistsDisableStateAndRespectsKnownNames()
  {
   var file=Path.Combine(_folder,"eng_OCRFixReplaceList.xml");
   File.WriteAllText(file,"<ReplaceList/>");
   var list=new OcrFixReplaceList(file);Assert.True(list.AddRegexRule("Al","AI","AI"));
   var sub=new Subtitle();sub.Paragraphs.Add(new Paragraph("Al",0,1000));
   Func<OcrFixReplaceList,Func<string,bool>,string> apply=(rules,known)=>rules.FixOcrErrorViaLineReplaceList("Al",sub,0,new Dictionary(),new List<string>(),false,known);
   list=new OcrFixReplaceList(file);
   Assert.Equal("AI",apply(list,null));
   Assert.Equal("Al",apply(list,word=>word=="Al"));
   var rule=list.GetRegexRules().Single(r=>r.IsSpellChecked);
   Assert.True(list.SetRegexRulesEnabled(new[]{rule},false));
   Assert.Equal("Al",apply(new OcrFixReplaceList(file),null));
   Assert.True(list.SetRegexRulesEnabled(new[]{rule},true));
   Assert.Equal("AI",apply(new OcrFixReplaceList(file),null));
  }
  [Fact] public void AnsiUserRules_AndEscapedNewline_AreApplied()
  {
   var file=Path.Combine(_folder,"eng_OCRFixReplaceList.xml");
   File.WriteAllText(OcrFixReplaceList.GetUserFileName(file),"<?xml version=\"1.0\" encoding=\"utf-8\"?><ReplaceList><RegularExpressions><Rule find=\"hello\" replaceWith=\"café\\nworld\"/></RegularExpressions></ReplaceList>",Encoding.GetEncoding(1252));
   var list=new OcrFixReplaceList(file);var sub=new Subtitle();sub.Paragraphs.Add(new Paragraph("hello",0,1000));
   Assert.Equal("café\nworld",list.FixOcrErrorViaLineReplaceList("hello",sub,0));
   Assert.True(string.IsNullOrEmpty(list.ErrorMessage),list.ErrorMessage);
  }
  [Fact] public void WebVttStyleCopy_KeepsItalicCss()
  {
   var copy=new WebVttStyle(new WebVttStyle{Italic=true,Bold=true});
   Assert.True(copy.Italic);Assert.Contains("italic",copy.ToString());
  }
  [Fact] public void NewAsrModels_AreRoutableAndDoNotChangeExplicitVad()
  {
   var granite=ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"granite-4.1");
   Assert.True(granite.Models.Count(m=>m.Name.StartsWith("granite-speech-5.0-"))==2);
   Assert.True(ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"parakeet").Models.Count(m=>m.Name.StartsWith("haas-ja-v1.0-") && !m.Name.Contains("-dialogue-"))==3);
   Assert.True(ClassicSpeechExtras.Catalog.Aligners.Any(a=>a.Choice=="qwen3-forced-ultra"));
   var qwen=ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"qwen3");
   Assert.Equal("rumble-2-flash-q8_0.gguf", qwen.Models[0].Name);
   Assert.Equal("rumble-2-flash-q4_k.gguf", qwen.Models[1].Name);
   Assert.Equal("firered",ClassicSpeechExtras.EffectiveVad(qwen,new ClassicSpeechOptions{Vad="auto"}));
   Assert.Equal("silero",ClassicSpeechExtras.EffectiveVad(qwen,new ClassicSpeechOptions{Vad="silero"}));
   Assert.Equal("0.8.61",ClassicSpeechCatalog.PinnedVersion(qwen));
  }
  [Theory]
  [InlineData(false, "en", "ja", 0, "ja")]
  [InlineData(false, "nb", "da", 100, "nb")]
  [InlineData(false, "pt-br", "pt", 100, "pt-br")]
  [InlineData(true, "ja", "ru", 100, "en")]
  [InlineData(false, "en", "de", 2, "en")]
  [InlineData(false, "en", "de", 20, "de")]
  public void AsrFileName_PrefersStrongLanguageEvidence(bool english, string configured, string detected, int score, string expected)
  {
   Assert.Equal(expected, SpeechToTextFileNameLanguage.Resolve(english, configured, detected, score));
  }
  [Theory]
  [InlineData(null)] [InlineData("24")] [InlineData("0 1")] [InlineData("24 0")] [InlineData("bad rate")]
  public void DCinemaSmpte_WritesValidRationalForInvalidSettings(string value)
  {
   var settings=Configuration.Settings.SubtitleSettings;
   var rate=settings.CurrentDCinemaEditRate;var timeCode=settings.CurrentDCinemaTimeCodeRate;
   try
   {
    var subtitle=new Subtitle();subtitle.Paragraphs.Add(new Paragraph("Cinema",1000,2000));
    foreach(var format in new SubtitleFormat[]{new DCinemaSmpte2007(),new DCinemaSmpte2014()})
    {
     settings.CurrentDCinemaEditRate=value;settings.CurrentDCinemaTimeCodeRate="24";
     var xml=new System.Xml.XmlDocument();xml.LoadXml(format.ToText(subtitle,"test"));
     var node=xml.SelectSingleNode("//*[local-name()='EditRate']");
     Assert.True(DCinemaEditRate.TryParse(node.InnerText,out var numerator,out var denominator));
     Assert.True(numerator>0 && denominator>0);
    }
   }
   finally {settings.CurrentDCinemaEditRate=rate;settings.CurrentDCinemaTimeCodeRate=timeCode;}
  }
  [Fact] public void ConditionalOcrEditor_SelectsAndDisplaysDictionaryRule()
  {
   var file=Path.Combine(_folder,"eng_OCRFixReplaceList.xml");File.WriteAllText(file,"<ReplaceList/>");
   var list=new OcrFixReplaceList(file);list.AddRegexRule("Al","AI","AI");
   using(var form=new Nikse.SubtitleEdit.Forms.Options.ClassicOcrRegexRulesForm(list))
   {
    form.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
    form.Location=new System.Drawing.Point(-20000,-20000);form.Show();System.Windows.Forms.Application.DoEvents();
    var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    var grid=(System.Windows.Forms.DataGridView)form.GetType().GetField("_grid",flags).GetValue(form);
    Assert.Equal(1,grid.Rows.Count);grid.CurrentCell=grid.Rows[0].Cells[1];
    var spell=(System.Windows.Forms.TextBox)form.GetType().GetField("_spell",flags).GetValue(form);
    Assert.Equal("AI",spell.Text);Assert.True(spell.Enabled);
    using(var bitmap=new System.Drawing.Bitmap(form.Width,form.Height))
    {form.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ocr-editor-55.png"));}
    form.Close();
   }
  }
  private sealed class Video : IClassicSpeechVideo
  {
   private readonly Stopwatch _clock=Stopwatch.StartNew();public bool HasVideo=>true;public bool IsPlaying{get;private set;}
   public double Position=>_clock.Elapsed.TotalSeconds;public double Speed=>1;public double Volume{get;set;}=70;
   public void Play(){IsPlaying=true;}public void Pause(){IsPlaying=false;}
  }
  private sealed class Audio : IClassicSpeechAudio
  {
   private readonly Stopwatch _clock=new Stopwatch();
   public double Duration=>1.2;public double Position=>Math.Min(Duration,_clock.Elapsed.TotalSeconds);
   // mpv's cached pause state remains stale for half a second after starting.
   public bool IsPaused=>_clock.Elapsed.TotalSeconds<0.6 || Position>=Duration;
   public double Speed{set{}}public Task LoadAudio(string path)=>Task.CompletedTask;
   public void Play(){_clock.Start();}public void Pause(){_clock.Stop();}public void Dispose(){}
  }
  [Fact] public async Task SpeechReader_DoesNotTruncateClipOnEarlyPausedState()
  {
   var audio=new Audio();var video=new Video();var watch=Stopwatch.StartNew();
   var reader=new ClassicSpeechReader((line,folder,token)=>Task.FromResult("fixture.wav"),audioFactory:()=>audio);
   using(var timeout=new CancellationTokenSource(5000))
    await reader.RunAsync(new[]{new ClassicSpeechLine{Paragraph=new Paragraph("spoken",0,2000)}},video,i=>{},i=>{},timeout.Token);
   Assert.True(watch.Elapsed.TotalSeconds>=1.0,"Clip was cut short");
   Assert.True(audio.Position>=1.0);Assert.Equal(70.0,video.Volume);
  }
  [Fact] public void DecodeAndMix_ResamplesStereoAndKeepsLateClipTail()
  {
   var source=Path.Combine(_folder,"source.wav");
   using(var writer=new BinaryWriter(File.Create(source)))
   {
    writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(16000*2+36);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
    writer.Write((short)1);writer.Write((short)1);writer.Write(16000);writer.Write(32000);writer.Write((short)2);writer.Write((short)16);
    writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(16000*2);
    for(var i=0;i<16000;i++)writer.Write((short)(Math.Sin(i*2*Math.PI*440/16000)*1000));
   }
   var raw=Path.Combine(_folder,"segment.raw");
   using(var decode=VideoPreviewGenerator.DecodeToRawPcm(source,raw,44100,2))
   {decode.Start();Assert.True(decode.WaitForExit(10000));Assert.Equal(0,decode.ExitCode);}
   var output=Path.Combine(_folder,"mixed.wav");
   using(var mixer=new PcmWaveMixer(output,44100,2,1))
   {mixer.Mix(0.75,File.ReadAllBytes(raw));mixer.Complete();Assert.Equal(1.75,mixer.DurationSeconds,0.001);}
   var bytes=File.ReadAllBytes(output);Assert.Equal(44100,BitConverter.ToInt32(bytes,24));Assert.Equal((short)2,BitConverter.ToInt16(bytes,22));
   Assert.True(bytes.Skip(44+44100*4).Any(b=>b!=0),"Clip tail is missing");
  }
 }
}
