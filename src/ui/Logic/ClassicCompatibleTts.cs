using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic
{
    public sealed class ClassicCompatibleProvider
    {
        public string Url {get;set;}
        public string Model {get;set;}="gpt-4o-mini-tts";
        public string Voice {get;set;}="alloy";
        public string Format {get;set;}="auto";
        public string Instructions {get;set;}="";
        public double Speed {get;set;}=1;
        public string ProtectedApiKey {get;set;}="";
        [JsonIgnore] internal string Provider { get; set; }
        [JsonIgnore] internal bool UsesOpenAiService => IsOpenAiService(Provider, Url);

        internal static bool IsOpenAiService(string provider, string url) =>
            provider == "OpenAI" && Uri.TryCreate(url, UriKind.Absolute, out var endpoint) &&
            IsOpenAiSpeechEndpoint(endpoint);

        internal static bool IsOpenAiSpeechEndpoint(Uri endpoint) =>
            endpoint.Scheme == Uri.UriSchemeHttps && endpoint.IsDefaultPort &&
            endpoint.Host.Equals("api.openai.com", StringComparison.OrdinalIgnoreCase) &&
            endpoint.UserInfo.Length == 0 && endpoint.Query.Length == 0 && endpoint.Fragment.Length == 0 &&
            endpoint.AbsolutePath.TrimEnd('/') == "/v1/audio/speech";
        [JsonIgnore] public string ApiKey
        {
            get{try{return string.IsNullOrEmpty(ProtectedApiKey) ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedApiKey),null,DataProtectionScope.CurrentUser));}catch(CryptographicException){return "";}catch(FormatException){return "";}}
            set{ProtectedApiKey=string.IsNullOrEmpty(value) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));}
        }
    }
    public sealed class ClassicCompatibleTtsSettings
    {
        public string Provider {get;set;}="OpenAI";
        public Dictionary<string,ClassicCompatibleProvider> Providers {get;set;}=new Dictionary<string,ClassicCompatibleProvider>();
        public static string Root=>Path.Combine(Configuration.DataDirectory,"TextToSpeech","ClassicCompatible");
        public ClassicCompatibleProvider Selected()
        {
            if(!new[]{"OpenAI","OpenRouter","Custom"}.Contains(Provider))Provider="OpenAI";
            if(Providers==null)Providers=new Dictionary<string,ClassicCompatibleProvider>();
            if(!Providers.TryGetValue(Provider,out var settings) || settings==null)
            {
                Providers[Provider]=settings=new ClassicCompatibleProvider{Url=Provider=="OpenRouter" ? "https://openrouter.ai/api/v1/audio/speech" : Provider=="Custom" ? "http://127.0.0.1:8000/v1/audio/speech" : "https://api.openai.com/v1/audio/speech",Model=Provider=="Custom" ? "tts" : ClassicCompatibleTts.Models(Provider).FirstOrDefault() ?? ""};
                settings.Voice=ClassicCompatibleTts.Voices(Provider,settings.Model).FirstOrDefault() ?? "alloy";
            }

            settings.Provider = Provider;
            if (settings.UsesOpenAiService)
            {
                settings.Model = ClassicCompatibleTts.MigrateOpenAiModel(settings.Model, DateTime.UtcNow);
                if (ClassicOpenAiRealtimeTts.IsRealtimeModel(settings.Model) &&
                    !ClassicOpenAiRealtimeTts.Voices.Contains(settings.Voice, StringComparer.OrdinalIgnoreCase))
                {
                    settings.Voice = ClassicOpenAiRealtimeTts.DefaultVoice;
                }
            }

            return settings;
        }
        public static ClassicCompatibleTtsSettings Load(){try{return JsonConvert.DeserializeObject<ClassicCompatibleTtsSettings>(File.ReadAllText(Path.Combine(Root,"settings.json"))) ?? new ClassicCompatibleTtsSettings();}catch(IOException){return new ClassicCompatibleTtsSettings();}catch(JsonException){return new ClassicCompatibleTtsSettings();}}
        public void Save(){Directory.CreateDirectory(Root);File.WriteAllText(Path.Combine(Root,"settings.json"),JsonConvert.SerializeObject(this,Formatting.Indented));}
    }
    // Stable v5.3.0 OpenAiCompatibleSpeech: provider-specific settings, mp3/pcm fallback,
    // preset voices and a custom endpoint. WAV normalization uses the existing classic pipeline.
    public sealed class ClassicCompatibleTts : IDisposable
    {
        private static readonly ConcurrentDictionary<string,bool> PcmOnly=new ConcurrentDictionary<string,bool>();
        private readonly ClassicCompatibleProvider _settings;
        private readonly HttpClient _client;
        private readonly Func<Uri, string, CancellationToken, Task<WebSocket>> _connectRealtime;
        private static readonly string[] OpenAiVoices={"alloy","ash","coral","echo","fable","onyx","nova","sage","shimmer"};
        private static readonly DateTime OpenAiSpeechShutdownUtc = new DateTime(2027, 1, 6, 0, 0, 0, DateTimeKind.Utc);
        private static readonly string[] OpenAiSpeechModels = { "gpt-4o-mini-tts", "tts-1", "tts-1-hd" };
        private static readonly string[] OpenAiRealtimeModels = { "gpt-realtime-2.1-mini", "gpt-realtime-2.1" };

        public ClassicCompatibleTts(ClassicCompatibleProvider settings, HttpMessageHandler handler = null,
            Func<Uri, string, CancellationToken, Task<WebSocket>> connectRealtime = null)
        {
            _settings = settings;
            _client = handler == null ? new HttpClient() : new HttpClient(handler);
            _client.Timeout = TimeSpan.FromMinutes(5);
            _connectRealtime = connectRealtime ?? ClassicOpenAiRealtimeTts.ConnectAsync;
        }

        public static string[] OpenAiModels(DateTime utcNow) => utcNow < OpenAiSpeechShutdownUtc
            ? OpenAiSpeechModels.Concat(OpenAiRealtimeModels).ToArray()
            : OpenAiRealtimeModels.ToArray();

        public static string MigrateOpenAiModel(string model, DateTime utcNow)
        {
            if (model == null || utcNow < OpenAiSpeechShutdownUtc)
            {
                return model;
            }

            var name = model.Trim();
            return OpenAiSpeechModels.Any(legacy => name.Equals(legacy, StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith(legacy + "-", StringComparison.OrdinalIgnoreCase)) ? OpenAiRealtimeModels[0] : model;
        }

        public static string[] Models(string provider, bool officialOpenAi = true) => provider == "OpenAI"
            ? officialOpenAi ? OpenAiModels(DateTime.UtcNow) : OpenAiSpeechModels.ToArray()
            : provider == "OpenRouter" ? RouterCatalog().Select(x => (string)x["id"]).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray() : Array.Empty<string>();

        public static string[] Voices(string provider,string model, bool officialOpenAi = true)
        {
            if (provider == "OpenAI")
            {
                if (officialOpenAi && ClassicOpenAiRealtimeTts.IsRealtimeModel(model))
                {
                    return ClassicOpenAiRealtimeTts.Voices.ToArray();
                }

                return model?.StartsWith("tts-1", StringComparison.OrdinalIgnoreCase) == true ? OpenAiVoices.ToArray() : OpenAiVoices.Concat(new[] { "ballad", "verse", "marin", "cedar" }).ToArray();
            }
            if(provider!="OpenRouter")return Array.Empty<string>();
            var found=RouterCatalog().FirstOrDefault(x=>(string)x["id"]==model);
            return found?["supported_voices"] is JArray voices ? voices.Select(x=>(string)x).Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray() : Array.Empty<string>();
        }
        private static IEnumerable<JToken> RouterCatalog()
        {
            using(var stream=typeof(ClassicCompatibleTts).Assembly.GetManifestResourceStream("ClassicOpenRouterTtsModels.json"))
            using(var reader=new StreamReader(stream))return ((JArray)JObject.Parse(reader.ReadToEnd())["data"]).ToArray();
        }
        public static string BuildRequestJson(string text,string model,string voice,string format,double speed=1,string instructions="")
        {
            var body=new Dictionary<string,object>{{"model",model},{"input",text},{"voice",voice},{"response_format",format}};
            if(Math.Abs(speed-1)>0.001 && speed>0)body["speed"]=Math.Round(speed,2);
            if(!string.IsNullOrWhiteSpace(instructions) && !model.StartsWith("tts-1",StringComparison.OrdinalIgnoreCase))body["instructions"]=instructions.Trim();
            return JsonConvert.SerializeObject(body);
        }
        public Task SpeakAsync(string text,string voice,string output,CancellationToken cancel)=>SpeakAsync(text,voice,output,cancel,null);
        public async Task SpeakAsync(string text,string voice,string output,CancellationToken cancel,string instructions)
        {
            if(!Uri.TryCreate(_settings.Url,UriKind.Absolute,out var uri) || uri.Scheme!="https" && uri.Scheme!="http")throw new ArgumentException("Enter the full HTTP(S) speech endpoint");
            var official = _settings.Provider == "OpenAI" && ClassicCompatibleProvider.IsOpenAiSpeechEndpoint(uri);
            var model = official ? MigrateOpenAiModel(_settings.Model, DateTime.UtcNow)?.Trim() : _settings.Model;
            if(string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(voice))throw new ArgumentException("Select a model and voice");
            if (official && ClassicOpenAiRealtimeTts.IsRealtimeModel(model))
            {
                var realtimeVoice = ClassicOpenAiRealtimeTts.Voices.FirstOrDefault(name => name.Equals(voice.Trim(), StringComparison.OrdinalIgnoreCase)) ??
                    ClassicOpenAiRealtimeTts.DefaultVoice;
                var pcm = await ClassicOpenAiRealtimeTts.SpeakAsync(_connectRealtime, _settings.ApiKey, model,
                    realtimeVoice, text, instructions ?? _settings.Instructions, _settings.Speed, cancel).ConfigureAwait(false);
                var wav = PcmToWav(pcm, ClassicOpenAiRealtimeTts.SampleRate, 1);
                var temporary = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    cancel.ThrowIfCancellationRequested();
                    File.WriteAllBytes(temporary, wav);
                    cancel.ThrowIfCancellationRequested();
                    if (File.Exists(output))
                    {
                        File.Replace(temporary, output, null);
                    }
                    else
                    {
                        File.Move(temporary, output);
                    }
                }
                finally
                {
                    File.Delete(temporary);
                }

                return;
            }

            var key=_settings.Url+"|"+model;
            var format=_settings.Format=="auto" ? PcmOnly.ContainsKey(key) ? "pcm" : "mp3" : _settings.Format;
            for(int attempt=0;attempt<2;attempt++)
            {
                using(var request=new HttpRequestMessage(HttpMethod.Post,uri))
                {
                    if(!string.IsNullOrEmpty(_settings.ApiKey))request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",_settings.ApiKey);
                    request.Content=new StringContent(BuildRequestJson(text,model,voice,format,_settings.Speed,instructions ?? _settings.Instructions),Encoding.UTF8,"application/json");
                    using(var response=await _client.SendAsync(request,HttpCompletionOption.ResponseContentRead,cancel).ConfigureAwait(false))
                    {
                        if(!response.IsSuccessStatusCode)
                        {
                            var error=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                            if(attempt==0 && _settings.Format=="auto" && error.IndexOf("response_format",StringComparison.OrdinalIgnoreCase)>=0 && error.IndexOf("pcm",StringComparison.OrdinalIgnoreCase)>=0){PcmOnly[key]=true;format="pcm";continue;}
                            throw new InvalidOperationException("TTS HTTP "+(int)response.StatusCode+": "+error);
                        }
                        var audio=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        var normalized=ToAudioFile(audio,format,response.Content.Headers.ContentType?.ToString());
                        var temporary=output+"."+Guid.NewGuid().ToString("N")+normalized.Item2;
                        try
                        {
                            cancel.ThrowIfCancellationRequested();File.WriteAllBytes(temporary,normalized.Item1);
                            await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation,"-nostdin -y -i "+ClassicSpeechRunner.Quote(temporary)+" -ar 24000 -ac 1 -c:a pcm_s16le "+ClassicSpeechRunner.Quote(output)),cancel,null).ConfigureAwait(false);
                        }
                        finally{if(File.Exists(temporary))File.Delete(temporary);}
                        return;
                    }
                }
            }
        }
        public static Tuple<byte[],string> ToAudioFile(byte[] audio,string requested,string contentType)
        {
            if(audio==null || audio.Length==0)throw new InvalidDataException("TTS returned empty audio");
            if(audio.Length>=12 && Encoding.ASCII.GetString(audio,0,4)=="RIFF" && Encoding.ASCII.GetString(audio,8,4)=="WAVE")return Tuple.Create(audio,".wav");
            var mp3=audio.Length>=3 && (Encoding.ASCII.GetString(audio,0,3)=="ID3" || audio[0]==255 && (audio[1]&224)==224);
            if(mp3 || requested!="pcm" && (contentType==null || contentType.IndexOf("pcm",StringComparison.OrdinalIgnoreCase)<0))return Tuple.Create(audio,".mp3");
            int rate=24000,channels=1;
            foreach(var part in (contentType ?? "").Split(';')){var pieces=part.Split('=');if(pieces.Length!=2 || !int.TryParse(pieces[1].Trim().Trim('"'),out var value) || value<=0)continue;var name=pieces[0].Trim();if(name=="rate" || name=="sample_rate" || name=="samplerate")rate=value;else if(name=="channels")channels=value;}
            if(channels>8 || rate>384000)throw new InvalidDataException("Unsupported PCM audio header");
            return Tuple.Create(PcmToWav(audio, rate, channels), ".wav");
        }

        private static byte[] PcmToWav(byte[] audio, int rate, int channels)
        {
            int length=audio.Length/(2*channels)*(2*channels);
            using(var stream=new MemoryStream(44+length))using(var writer=new BinaryWriter(stream))
            {writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(length+36);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)channels);writer.Write(rate);writer.Write(rate*channels*2);writer.Write((short)(channels*2));writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(length);writer.Write(audio,0,length);writer.Flush();return stream.ToArray();}
        }
        public void Dispose(){_client.Dispose();}
    }
}
