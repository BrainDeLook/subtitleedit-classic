using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests
{
 public sealed class Classic55TranslationTests
 {
  private sealed class Handler : HttpMessageHandler
  {
   public readonly List<JObject> Requests = new List<JObject>();
   public readonly List<string> Authorization = new List<string>();
   public Func<JObject,int,HttpResponseMessage> Reply;
   protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
   {
    var raw=await request.Content.ReadAsStringAsync(); var body=JObject.Parse(raw);Requests.Add(body);
    Authorization.Add(request.Headers.Authorization?.ToString());
    return Reply(body,Requests.Count);
   }
  }
  private static HttpResponseMessage Reply(string text) => new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(new JObject{["choices"]=new JArray(new JObject{["message"]=new JObject{["content"]=text}})}.ToString(),Encoding.UTF8,"application/json")};
  private static ClassicNewTranslator Engine(Handler handler,string extra="",string key="",string id="lmstudio-advanced")
  {
   var settings=new ClassicTranslationSettings{UseLocalLlama=false,RequestJson=extra};
   settings.Api.Url="https://offline.invalid/v1/chat/completions";settings.Api.Model="offline";settings.Api.ApiKey=key;
   var engine=new ClassicNewTranslator(id,handler);engine.Initialize(settings);return engine;
  }
  [Theory]
  [InlineData("Francis John Bricatino!")]
  [InlineData("Oh, no, no, no, no.")]
  [InlineData("No. Tamara Dobson.")]
  public void NamesAndRepeatedInterjectionsAreNotEchoes(string text) => Assert.False(TranslationEchoGuard.IsUntranslatedEcho(text,text,"en","ru"));
  [Fact] public void RealUntranslatedSentenceIsRejected() => Assert.True(TranslationEchoGuard.IsUntranslatedEcho("I was waiting in the office.","I was waiting in the office.","en","ru"));
  [Theory]
  [InlineData("1你好\n2再见", "你好", "再见")]
  [InlineData("1. こんにちは\n2、さようなら", "こんにちは", "さようなら")]
  [InlineData("```json\n{\"2\":\"さようなら\",\"1\":\"こんにちは\"}\n```", "こんにちは", "さようなら")]
  public void RepliesSupportValidatedCjkAndUnorderedJson(string input,string first,string second)
  {Assert.Equal(new[]{first,second},ClassicTranslationProtocol.Parse(input,2));}
  [Theory]
  [InlineData("2再见\n1你好")]
  [InlineData("1你好\n1再见")]
  [InlineData("{\"1\":\"one\",\"1\":\"two\"}")]
  [InlineData("{\"1\":\"one\",\"3\":\"three\"}")]
  [InlineData("1你好")]
  public void MissingDuplicateAndReorderedPlainRepliesAreRejected(string text)
  {bool failed=false;try{ClassicTranslationProtocol.Parse(text,2);}catch(Newtonsoft.Json.JsonException){failed=true;}catch(InvalidDataException){failed=true;}Assert.True(failed);}
  [Fact] public void CjkExpansionIsMeasuredAndSingletonLengthIsNotRejected()
  {
   var expansion=ClassicTranslationProtocol.MeasureExpansion(new[]{(new string('中',30),new string('e',150)),(new string('文',30),new string('f',180)),(new string('字',20),new string('r',5000))});
   Assert.Equal(6.0,expansion.Value);
   Assert.False(ClassicTranslationProtocol.IsBrokenValue("中文中文中文中文中文",new string('a',100),expansion));
   Assert.False(ClassicTranslationProtocol.IsBrokenValue("中文",new string('a',500),null));
   Assert.True(ClassicTranslationProtocol.IsBrokenValue("短句", "Translation \"2\":\"leaked next cue",null));
  }
  [Theory]
  [InlineData("<i>♪  Hello world  ♪</i>","<i>♪  Привет мир  ♪</i>")]
  [InlineData("{\\an8}<b>Hello world</b>{\\r}","{\\an8}<b>Привет мир</b>{\\r}")]
  public async Task WholeCueWrappersStayOutsideModel(string input,string expected)
  {
   var old=Configuration.Settings.Tools.AutoTranslateKeepMusicLines;Configuration.Settings.Tools.AutoTranslateKeepMusicLines=false;
   try
   {
    using(var h=new Handler{Reply=(body,n)=>Reply("{\"1\":\"Привет мир\"}")})using(var engine=Engine(h))
    {
     var output=await engine.TranslateBatchAsync(new[]{input},"en","ru",CancellationToken.None);Assert.Equal(expected,output[0]);
     var user=JObject.Parse((string)h.Requests[0]["messages"][1]["content"]);Assert.Equal("Hello world",(string)user["lines"][0]["text"]);
    }
   }
   finally{Configuration.Settings.Tools.AutoTranslateKeepMusicLines=old;}
  }
  [Fact] public async Task ExtraRequestFieldsAndNullRemovalSurviveFormatFallback()
  {
   using(var h=new Handler{Reply=(body,n)=>n==1?new HttpResponseMessage(HttpStatusCode.BadRequest){Content=new StringContent("response_format unsupported")}:Reply("{\"1\":\"Привет\"}")})
   using(var engine=Engine(h,"{\"temperature\":0.7,\"max_tokens\":null,\"reasoning\":{\"enabled\":false}}","offline-secret"))
   {
    var logs=new List<string>();engine.PromptLog=logs.Add;
    Assert.Equal("Привет",(await engine.TranslateBatchAsync(new[]{"Hello"},"en","ru",CancellationToken.None))[0]);
    Assert.Equal(2,h.Requests.Count);
    foreach(var body in h.Requests){Assert.Equal(.7,(double)body["temperature"]);Assert.Null(body["max_tokens"]);Assert.False((bool)body["reasoning"]["enabled"]);}
    Assert.All(h.Authorization,value=>Assert.Equal("Bearer offline-secret",value));
    Assert.False(logs.Any(line=>line.Contains("offline-secret")));
    Assert.Contains("Hello",logs[0]);
   }
  }
  [Fact] public async Task LocalCompatibleServerCanUseNoKey()
  {
   using(var h=new Handler{Reply=(body,n)=>Reply("{\"1\":\"こんにちは\"}")})using(var engine=Engine(h))
   {await engine.TranslateBatchAsync(new[]{"Hello"},"en","ja",CancellationToken.None);Assert.Null(h.Authorization[0]);}
  }
  [Theory]
  [InlineData("[]")]
  [InlineData("{\"messages\":[]}")]
  [InlineData("{\"response_format\":null}")]
  [InlineData("{\"stream\":\"true\"}")]
  [InlineData("{\"temperature\":0,\"temperature\":1}")]
  public void InvalidExtraRequestJsonFailsBeforeRequests(string input)
  {
   using(var h=new Handler{Reply=(body,n)=>throw new Exception("No network expected")})
   {bool failed=false;try{using(var engine=Engine(h,input)) {}}catch(Newtonsoft.Json.JsonException){failed=true;}catch(ArgumentException){failed=true;}Assert.True(failed);Assert.Empty(h.Requests);}
  }
  [Theory]
  [InlineData("",true)]
  [InlineData("{\"stream\":true}",true)]
  [InlineData("{\"stream\":false}",false)]
  public async Task AdvancedTransportRespectsStreamAndStopsAtDone(string extra,bool expected)
  {
   using var h=new Handler {Reply=(body,n)=>{
    Assert.Equal(expected,(bool)body["stream"]);
    if(!expected)return Reply("{\"1\":\"こんにちは\"}");
    return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(
     ": heartbeat\ndata: {\"choices\":[{\"delta\":{\"content\":\"{\\\"1\\\":\\\"こん\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"にちは\\\"}\"}}]}\ndata: [DONE]\ndata: invalid\n", Encoding.UTF8,"text/plain")};
   }};
   using var engine=Engine(h,extra);
   Assert.Equal("こんにちは",(await engine.TranslateBatchAsync(new[]{"Hello"},"en","ja",CancellationToken.None))[0]);
   Assert.Equal(1,h.Requests.Count);
  }
  [Fact] public async Task AdvancedTransportRetriesServerRejectingStream()
  {
   using var h=new Handler{Reply=(body,n)=> n==1 ? new HttpResponseMessage(HttpStatusCode.BadRequest){Content=new StringContent("unsupported parameter: stream")} : Reply("{\"1\":\"こんにちは\"}")};
   using var engine=Engine(h);
   Assert.Equal("こんにちは",(await engine.TranslateBatchAsync(new[]{"Hello"},"en","ja",CancellationToken.None))[0]);
   Assert.Equal(2,h.Requests.Count);
   Assert.True(h.Requests[1].Property("stream")==null);
  }
  [Fact] public async Task InvalidBatchSplitsAndHistoryCommitsOnlyAfterCompleteSuccess()
  {
   using(var h=new Handler{Reply=(body,n)=>
   {
    var lines=(JArray)JObject.Parse((string)body["messages"][1]["content"])["lines"];
    return lines.Count>1?Reply("{\"1\":\"<translation of line 1>\",\"2\":\"<translation of line 2>\"}"):Reply(new JObject{["1"]="Перевод "+(string)lines[0]["text"]}.ToString());
   }})using(var engine=Engine(h))
   {
    Assert.Equal(new[]{"Перевод Hello","Перевод World"},await engine.TranslateBatchAsync(new[]{"Hello","World"},"en","ru",CancellationToken.None));
    Assert.Equal(4,h.Requests.Count);
    var history=(System.Collections.ICollection)typeof(ClassicNewTranslator).GetField("_advancedHistory",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(engine);Assert.Equal(2,history.Count);
   }
  }
  [Fact] public void CliSettingsOverrideSavedThenFileThenExplicitArguments()
  {
   var file=new JObject{["translation"]=new JObject{["Api"]=new JObject{["Url"]="http://localhost:1234/v1/chat/completions",["Model"]="file-model",["ApiKey"]="file-key"},["BatchSize"]=3,["KeepLineBreaks"]=true,["Prompt"]="File prompt"}};
   var flags=new Dictionary<string,string>{{"translate-model","flag-model"},{"translate-api-key","flag-key"},{"translate-keep-line-breaks","false"},{"translate-prompt","From {0} to {1}\\nTranslate"}};
   var settings=ClassicTranslationCli.Settings("lmstudio-advanced",flags,file);
   Assert.Equal("flag-model",settings.Api.Model);Assert.Equal("flag-key",settings.Api.ApiKey);Assert.Equal(3,settings.BatchSize);Assert.False(settings.KeepLineBreaks);Assert.Contains(Environment.NewLine,settings.Prompt);
  }
  [Theory]
  [InlineData("llamacpp","llama")]
  [InlineData("llamacpp-advanced","llama-advanced")]
  [InlineData("openai-compatible","compatible")]
  public void CliEngineAliasesReuseSharedTranslator(string name,string expected)=>Assert.Equal(expected,ClassicTranslationCli.NormalizeEngine(name));
  [Theory]
  [InlineData("ollama","ollama-advanced","ollama")]
  [InlineData("lmstudio","lmstudio-advanced","lmstudio")]
  public void ExplicitEngineSelectsRegularWhileHistoricalShorthandStaysAdvanced(string name,string historical,string current)
  {
   Assert.Equal(historical,ClassicTranslationCli.NormalizeEngine(name));
   Assert.Equal(current,ClassicTranslationCli.NormalizeEngine(name,false));
  }
  [Theory]
  [InlineData("ollama")]
  [InlineData("lmstudio")]
  public void RegularLocalCliUsesExistingGuiSettingsAndOptionalModel(string engine)
  {
   var tools=Configuration.Settings.Tools;
   var settings=ClassicTranslationCli.Settings(engine,new Dictionary<string,string>(),null);
   Assert.Equal(engine=="ollama"?tools.OllamaApiKey:tools.LmStudioApiKey,settings.Api.ApiKey);
   Assert.Equal(engine=="ollama"?tools.OllamaPrompt:tools.LmStudioPrompt,settings.Prompt);
   var flags=new Dictionary<string,string>{{"translate-model",""},{"translate-url","http://localhost:1234/"},{"translate-api-key",""}};
   settings=ClassicTranslationCli.Settings(engine,flags,null);
   Assert.Equal("",settings.Api.Model);Assert.Equal("",settings.Api.ApiKey);
  }
  [Fact] public void CliJsonKeepsEscapesInInlineAndFileRequests()
  {
   const string raw=@"{""stop"":[""\nEND""],""template"":""C:\\new\\run""}";
   var file=Path.Combine(Path.GetTempPath(),"classic55-request-"+Guid.NewGuid().ToString("N")+".json");
   File.WriteAllText(file,raw);
   try
   {
    foreach(var value in new[]{raw,file})
    {
     var flags=new Dictionary<string,string>{{"translate-request-json",value}};
     var settings=ClassicTranslationCli.Settings("lmstudio-advanced",flags,null);
     Assert.Equal(raw,settings.RequestJson);
     Assert.Equal("\nEND",(string)settings.ParseRequestJson()["stop"][0]);
     Assert.Equal(@"C:\new\run",(string)settings.ParseRequestJson()["template"]);
    }
   }
   finally{File.Delete(file);}
  }
  [Fact] public void CliSettingsAcceptPlainApiKeyAndExplicitEmptyClearsIt()
  {
   var file=new JObject{["translation"]=new JObject{["Api"]=new JObject{["ApiKey"]="file-secret"}}};
   var settings=ClassicTranslationCli.Settings("compatible",new Dictionary<string,string>(),file);
   Assert.Equal("file-secret",settings.Api.ApiKey);
   settings=ClassicTranslationCli.Settings("compatible",new Dictionary<string,string>{{"translate-api-key",""}},file);
   Assert.Equal("",settings.Api.ApiKey);
  }
  [Theory]
  [InlineData("llama", "")]
  [InlineData("llama", "offline-secret")]
  [InlineData("llama-advanced", "")]
  [InlineData("llama-advanced", "offline-secret")]
  [InlineData("compatible", "")]
  [InlineData("compatible", "offline-secret")]
  public async Task RegularAndAdvancedLlamaAndCompatibleShareOptionalKeyTransport(string id,string key)
  {
   var settings=ClassicTranslationCli.Settings(id,new Dictionary<string,string>{{"translate-url","https://offline.invalid/v1/chat/completions"},{"translate-api-key",key},{"translate-model","offline"}},null);
   Assert.False(settings.UseLocalLlama);
   using(var h=new Handler{Reply=(body,n)=>Reply(id.EndsWith("-advanced",StringComparison.Ordinal)?"{\"1\":\"こんにちは\"}":"こんにちは")})
   using(var engine=new ClassicNewTranslator(id,h))
   {
    engine.Initialize(settings);
    Assert.Equal("こんにちは",await engine.Translate("Hello","en","ja",CancellationToken.None));
    Assert.Equal(key.Length==0?null:"Bearer "+key,h.Authorization[0]);
   }
  }
  [Fact] public void SynopsisFitsSmallContextsAndModelCatalogIsPinned()
  {
   Assert.Equal(3000,AiReviewContextGenerator.TokensPerPartForContextSize(8192));
   Assert.True(AiReviewContextGenerator.TokensPerPartForContextSize(4096)+AiReviewContextGenerator.MaxAnswerTokens+300<4096);
   Assert.Equal("b13494",ClassicLlamaServer.Release);
   Assert.Contains(ClassicLlamaCatalog.TranslateModels,m=>m.FileName=="Index-Nailong-9B.Q4_K_M.gguf");
   Assert.Contains("gemini-4-carbon",GeminiTranslate.Models);
  }
  [Fact] public void MiniCpm5ReviewModelStartsLlamaWithModelSamplingDefaults()
  {
   var model = ClassicLlamaCatalog.ReviewModels.Single(m => m.FileName == "MiniCPM5-15B-A2.5B-Q4_K_M.gguf");
   var args = ClassicLlamaServer.Arguments(new ClassicLlamaSettings { Model = model.FileName, Variant = "cpu" }, 9021);
   Assert.Contains(model.FileName, args);
   Assert.Contains("--reasoning off", args);
   Assert.Contains("--min-p 0", args);
  }
  [Fact] public async Task CliInfoReportsChineseScriptAndHelpDescribesBooleanValues()
  {
   var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cli55-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
   try
   {
    foreach(var pair in new[]{new[]{"简体中文字幕：这是我们的国家，我们学习语言。","zh-Hans"},new[]{"繁體中文字幕：這是我們的國家，我們學習語言。","zh-Hant"}})
    {
     var file=Path.Combine(folder,pair[1]+".srt");File.WriteAllText(file,"1\r\n00:00:00,000 --> 00:00:01,000\r\n"+pair[0]+"\r\n",new UTF8Encoding(false));
     var result=await RunCli(new[]{file,"--info","--json"});Assert.Equal(0,result.Item1);Assert.Equal(pair[1],(string)JObject.Parse(result.Item2)["results"][0]["language"]);
    }
    var help=await RunCli(new[]{"--help-json"});Assert.Equal(0,help.Item1);Assert.Equal(new[]{"true","false"},JObject.Parse(help.Item2)["booleanValues"]["translate-keep-line-breaks"].Values<string>());
   }
   finally{Directory.Delete(folder,true);}
  }
  private static async Task<Tuple<int,string>> RunCli(string[] args)
  {
   var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"seconv.exe");
   using(var process=new Process{StartInfo=new ProcessStartInfo(file,string.Join(" ",args.Select(ClassicSpeechRunner.Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory}})
   {
    process.Start();var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
    var finished=await Task.Run(()=>process.WaitForExit(15000));if(!finished){process.Kill();throw new Exception("CLI fixture timed out");}
    await Task.WhenAll(stdout,stderr);Assert.True(process.ExitCode==0,stderr.Result);return Tuple.Create(process.ExitCode,stdout.Result);
   }
  }
  [Theory]
  [InlineData("LmStudioTranslate","LmStudioApiKey")]
  [InlineData("OllamaTranslate","OllamaApiKey")]
  [InlineData("KoboldCppTranslate","KoboldCppApiKey")]
  public void LegacyLocalEnginesApplyOptionalBearerHeader(string typeName,string property)
  {
   var tools=Configuration.Settings.Tools;var key=tools.GetType().GetProperty(property);var previous=key.GetValue(tools);
   var url=tools.GetType().GetProperty(property.Replace("ApiKey", "ApiUrl")); if(typeName=="KoboldCppTranslate")url=tools.GetType().GetProperty("KoboldCppUrl");
   var previousUrl=url.GetValue(tools);url.SetValue(tools,"http://localhost:1234/");
   var type=typeof(LmStudioTranslate).Assembly.GetType("Nikse.SubtitleEdit.Core.AutoTranslate."+typeName);
   try
   {
    foreach(var value in new[]{"test-bearer",""})
    {
     key.SetValue(tools,value);using(var engine=(IDisposable)Activator.CreateInstance(type))
     {
      type.GetMethod("Initialize").Invoke(engine,null);
      var client=(HttpClient)type.GetField("_httpClient",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(engine);
      Assert.Equal(value.Length==0?null:"Bearer "+value,client.DefaultRequestHeaders.Authorization?.ToString());
     }
    }
   }
   finally{key.SetValue(tools,previous);url.SetValue(tools,previousUrl);}
  }
 }
}
