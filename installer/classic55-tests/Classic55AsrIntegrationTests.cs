using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;
namespace Classic54Tests
{
 public sealed class Classic55AsrIntegrationTests : IDisposable
 {
  private readonly string _settings=Path.Combine(ClassicSpeechCatalog.Root,"settings.json");
  private readonly string _previous;
  private readonly string _folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"asr55-"+Guid.NewGuid().ToString("N"));
  public Classic55AsrIntegrationTests(){Directory.CreateDirectory(_folder);if(File.Exists(_settings))_previous=File.ReadAllText(_settings);}
  public void Dispose(){if(_previous!=null)File.WriteAllText(_settings,_previous);else if(File.Exists(_settings))File.Delete(_settings);Directory.Delete(_folder,true);}
  [Theory]
  [InlineData("gigaam", "gigaam-multilingual-v2-e2e-rnnt-q8_0.gguf", "de", "de")]
  [InlineData("gigaam", "gigaam-v4-e2e-rnnt-q8_0.gguf", "en", "auto")]
  [InlineData("gigaam", "gigaam-v4-e2e-rnnt-q8_0.gguf", "ru", "ru")]
  [InlineData("gigaam", "gigaam-v3-e2e-rnnt-q8_0.gguf", "ru", "ru")]
  [InlineData("jais-asr", "jais-asr-q4_k.gguf", "ar", "ar")]
  [InlineData("jais-asr", "jais-asr-q8_0.gguf", "fr", "fr")]
  public void Beta20CrispModelsUseSupportedLanguagesAndKeepVadOn(string backend, string modelName, string language, string runtimeLanguage)
  {
   var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, backend);
   var model = engine.Models.Single(m => m.Name == modelName);
   Assert.Contains(ClassicSpeechCatalog.ModelLanguages(engine, model), l => l.Code == language);
   if (modelName.StartsWith("gigaam-v4-", StringComparison.Ordinal))
    Assert.Equal(new[] { "auto", "en", "ru" }, ClassicSpeechCatalog.ModelLanguages(engine, model).Select(l => l.Code).ToArray());

   var options = new ClassicSpeechOptions { Language = language, Vad = "webrtc", RetryWithoutVad = true, HighlightWords = true };
   options.VadEnabledByEngine["crisp:" + backend] = false;
   options.ExtraArguments[engine.Name] = "--chunk-seconds 10";
   Assert.True(ClassicSpeechExtras.UseVad(engine, options));
   var args = ClassicSpeechRunner.Arguments(engine, model, options, "clip.wav", "out", "forced-aligner.gguf", false);
   Assert.Equal(runtimeLanguage, args[args.IndexOf("-l") + 1]);
   Assert.Contains("--vad", args);
   Assert.Equal("webrtc", args[args.IndexOf("--vad-model") + 1]);
   if (backend == "jais-asr")
   {
    Assert.False(args.Contains("-am"));
    Assert.False(ClassicSpeechRunner.HighlightWordsRequested(engine, options));
   }
  }
  [Fact] public void NewQwen_DefaultsToFireRed_ExplicitOffAndCliVadArePreserved()
  {
   var qwen=ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"qwen3");var options=new ClassicSpeechOptions();
   Assert.True(ClassicSpeechExtras.UseVad(qwen,options));Assert.Equal("firered",ClassicSpeechExtras.EffectiveVad(qwen,options));
   options.VadEnabledByEngine["crisp:qwen3"]=false;Assert.False(ClassicSpeechExtras.UseVad(qwen,options));
   options.VadEnabledByEngine["crisp:qwen3"]=true;options.Vad="webrtc";Assert.Equal("webrtc",ClassicSpeechExtras.EffectiveVad(qwen,options));
   options.ExtraArguments[qwen.Name]="--vad --vad-model custom.gguf";Assert.False(ClassicSpeechExtras.UseVad(qwen,options));
  }
  [Fact] public void OldSavedQwenVadOff_RemainsOffAfterSettingsMigration()
  {
   Directory.CreateDirectory(Path.GetDirectoryName(_settings));File.WriteAllText(_settings,"{\"Engine\":\"Crisp ASR\",\"Backend\":\"qwen3\",\"UseVad\":false}");
   var options=ClassicSpeechOptions.Load();var qwen=ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"qwen3");
   Assert.False(ClassicSpeechExtras.UseVad(qwen,options));options.Save();Assert.False(ClassicSpeechExtras.UseVad(qwen,ClassicSpeechOptions.Load()));
  }
  [Fact] public void NewQwenDefault_SurvivesSaveWithoutOpeningAdvancedSettings()
  {
   var options=new ClassicSpeechOptions{Engine=ClassicSpeechCatalog.Crisp,Backend="qwen3"};options.Save();
   Assert.True(ClassicSpeechExtras.UseVad(ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"qwen3"),ClassicSpeechOptions.Load()));
  }
  [Fact] public void RepeatedSettingsSaveAtomicallyReplacesExistingFileAndLeavesNoTemporaryFiles()
  {
   Directory.CreateDirectory(Path.GetDirectoryName(_settings));
   var previousTemps=Directory.GetFiles(Path.GetDirectoryName(_settings),"settings.json.*.tmp");
   var options=new ClassicSpeechOptions{Engine=ClassicSpeechCatalog.Crisp,Backend="qwen3"};
   options.Save();options.Language="ja";options.VadEnabledByEngine["crisp:qwen3"]=false;options.Save();
   var loaded=ClassicSpeechOptions.Load();Assert.Equal("ja",loaded.Language);Assert.False(loaded.VadEnabledByEngine["crisp:qwen3"]);
   Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(_settings),"settings.json.*.tmp").Except(previousTemps));
  }
  [Fact] public void WhisperX_RecognizesCompleteSharedModel_RejectsPartialWeights()
  {
   var model=new SpeechModel{Name="test",Urls=new[]{"https://huggingface.co/test/asr55-"+Guid.NewGuid().ToString("N")+"/resolve/main/model.bin"}};
   var folder=ClassicSpeechCatalog.WhisperXModelFolder(model);
   try
   {
    Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"config.json"),"{}");
    using(var file=File.Create(Path.Combine(folder,"model.bin")))file.SetLength(100);
    Assert.Null(ClassicSpeechCatalog.InstalledWhisperXModel(model));
    using(var file=File.OpenWrite(Path.Combine(folder,"model.bin")))file.SetLength(10000001);
    Assert.Equal(folder,ClassicSpeechCatalog.InstalledWhisperXModel(model));
    var args=ClassicSpeechRunner.Arguments(new SpeechEngine{Family="whisperx"},model,new ClassicSpeechOptions{Language="en"},"clip.wav",Path.Combine(_folder,"out"),null,false);
    Assert.Equal(folder,args[args.IndexOf("--model")+1]);
   }
   finally {Directory.Delete(folder,true);}
  }
  [Fact] public void WhisperX_ReusesExistingHubSnapshot_WithoutDuplicatingModels()
  {
   var old=Environment.GetEnvironmentVariable("HF_HUB_CACHE");var model=new SpeechModel{Name="test",Urls=new[]{"https://huggingface.co/test/cached-model/resolve/main/model.bin"}};
   var snapshot=Path.Combine(_folder,"models--test--cached-model","snapshots","revision");Directory.CreateDirectory(snapshot);
   File.WriteAllText(Path.Combine(snapshot,"config.json"),"{}");using(var file=File.Create(Path.Combine(snapshot,"model.bin")))file.SetLength(10000001);
   try{Environment.SetEnvironmentVariable("HF_HUB_CACHE",_folder);Assert.Equal(snapshot,ClassicSpeechCatalog.InstalledWhisperXModel(model));}
   finally{Environment.SetEnvironmentVariable("HF_HUB_CACHE",old);}
  }
  [Fact] public void ActiveWordHighlight_PreservesActorsAndEntirePhrase()
  {
   var words=new Subtitle();words.Paragraphs.Add(new Paragraph("Hello",0,200){Actor="Alice"});words.Paragraphs.Add(new Paragraph("world.",200,500){Actor="Alice"});words.Paragraphs.Add(new Paragraph("Bye.",600,900){Actor="Bob"});
   var result=ClassicSpeechExtras.ProcessByActor(words,group=>Qwen3AsrWordSegmenter.BuildHighlightedSubtitle(group.Paragraphs.Select(p=>new Qwen3AsrWord(p.Text,p.StartTime.TotalSeconds,p.EndTime.TotalSeconds)).ToList()));
   Assert.Equal(3,result.Paragraphs.Count);Assert.Equal("<u>Hello</u> world.",result.Paragraphs[0].Text);Assert.Equal("Hello <u>world.</u>",result.Paragraphs[1].Text);
   Assert.Equal("Alice",result.Paragraphs[1].Actor);Assert.Equal("Bob",result.Paragraphs[2].Actor);Assert.Equal(500.0,result.Paragraphs[1].EndTime.TotalMilliseconds);
   var engine=ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp,"parakeet");var options=new ClassicSpeechOptions{HighlightWords=true};
   var args=ClassicSpeechRunner.Arguments(engine,engine.Models.First(m=>!m.Aligner),options,"clip.wav","out",null,false);Assert.Equal("1",args[args.IndexOf("--max-len")+1]);
   options.HighlightWords=false;options.ExtraArguments[engine.Name]="-ml 1 -sow";Assert.True(ClassicSpeechRunner.HighlightWordsRequested(engine,options));
  }
 }
}
