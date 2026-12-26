using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.ClassicCast;
using Nikse.SubtitleEdit.Logic.SpeechToText;
namespace Nikse.SubtitleEdit.Logic
{
    // Shared audio.cpp v0.9.8, support-files build at upstream commit d6b1e19f.
    public static class ClassicAudioCpp
    {
        public const string RuntimeVersion = "0.9.8-mr3-acemusic";
        public const string RuntimeRelease = "audiocpp-indextts25-2026-12-14";
        public const string KugelReferenceEncoder = "kugelaudio-0-open-acoustic-encoder.safetensors";
        public const string KugelModelSpec = "kugelaudio-model-spec.json";
        public static ClassicTtsRuntimeArchive GetRuntimeArchive(string variant)
        {
            string hash;
            long bytes;
            switch (variant)
            {
                case "cpu": hash = "35cded35f79e3268d6db2c9e7e95cab7820c69aa4bb3ad5a079cd0b91e6da7d6"; bytes = 10878971; break;
                case "cuda": hash = "ad216cd48cc96448f1d6aa2854b6f9250e4c568de7efc56d10d21deb791c46d6"; bytes = 843616333; break;
                case "vulkan": hash = "62769001ed931fd93b221c73404a5cc03ae54a9697ef118f7da8d28537067ef1"; bytes = 37940045; break;
                default: throw new ArgumentException("audio.cpp supports CPU, Vulkan or CUDA (not CUDA13).", nameof(variant));
            }
            return new ClassicTtsRuntimeArchive
            {
                Variant = variant, Hash = hash, Bytes = bytes,
                Url = "https://github.com/SubtitleEdit/support-files/releases/download/" + RuntimeRelease + "/audiocpp-indextts25-windows-x86_64-" + variant + ".zip"
            };
        }
        public static string Root(string variant) => Path.Combine(Configuration.DataDirectory, "audio.cpp", RuntimeRelease, variant);
        public static string Executable(string variant) => Path.Combine(Root(variant), "audiocpp_server.exe");
        private static readonly SemaphoreSlim InstallLock = new SemaphoreSlim(1, 1);
        public static async Task EnsureAsync(string variant, CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            var package = GetRuntimeArchive(variant);
            await InstallLock.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                if (File.Exists(Executable(variant)) && File.Exists(Path.Combine(Root(variant), "audiocpp_cli.exe"))) return;
                var root = Root(variant);
                var staging = root + "." + Guid.NewGuid().ToString("N") + ".staging";
                var archive = staging + ".zip";
                try
                {
                    await ClassicVoiceAssets.EnsureFileAsync(package.Url, archive, package.Bytes, package.Hash, false, cancel, progress).ConfigureAwait(false);
                    await Task.Run(() => ClassicSpeechDownload.Extract(archive, staging, cancel), cancel).ConfigureAwait(false);
                    var exe = Directory.GetFiles(staging, "audiocpp_server.exe", SearchOption.AllDirectories).SingleOrDefault();
                    if (exe == null || !File.Exists(Path.Combine(Path.GetDirectoryName(exe), "audiocpp_cli.exe")))
                        throw new InvalidDataException("The audio.cpp archive must contain both the server and CLI.");
                    cancel.ThrowIfCancellationRequested();
                    Directory.CreateDirectory(Path.GetDirectoryName(root));
                    var source = Path.GetDirectoryName(exe);
                    if (!Directory.Exists(root)) Directory.Move(source, root);
                    else foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                    {
                        var destination = ClassicSpeechDownload.SafeArchivePath(root, file.Substring(source.Length + 1));
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        File.Copy(file, destination, true);
                    }
                }
                finally
                {
                    if (File.Exists(archive)) File.Delete(archive);
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                }
            }
            finally { InstallLock.Release(); }
        }
        public static string[] License(string id)
        {
            if(id=="voxtraltts")return new[]{"cc-by-nc-4.0","Voxtral TTS weights and preset voices are CC BY-NC 4.0. Commercial use requires separate permission. Read the complete model license before accepting.","https://creativecommons.org/licenses/by-nc/4.0/"};
            if(id=="fish")return new[]{"fish-audio-research-license-2026-09","Fish Audio S2 Pro weights: Fish Audio Research License. Research and non-commercial use; commercial use requires a separate written license. Preserve the license notice when redistributing derivatives. Read the full license before accepting.","https://huggingface.co/fishaudio/s2-pro/blob/main/LICENSE.md"};
            if(id=="higgs")return new[]{"boson-higgs-tts3-nc-license-2026-09","Higgs Audio v3 weights: Boson AI Research and Non-Commercial License. Production deployment, hosted APIs, embedding in a product or reselling models/fine-tunes requires a separate commercial license. Read the full license before accepting.","https://huggingface.co/bosonai/higgs-tts-3-4b/blob/main/LICENSE"};
            if(id=="breeze")return new[]{"breezeblue-research-non-commercial-1.1","Breeze TTS 2: BreezeBlue Research and Non-Commercial License. The non-commercial restriction applies to the weights and generated audio. Read the full license before accepting.","https://huggingface.co/BreezeBlue/Breeze-TTS-2/blob/main/LICENSE"};
            if(id=="index25")return new[]{"bilibili-model-use-license-2026-08","IndexTTS 2.5 weights use the bilibili Model Use License. These terms are separate from the audio.cpp runtime license and include usage and redistribution conditions. Read the full license before accepting.","https://huggingface.co/IndexTeam/IndexTTS-2.5/blob/main/LICENSE"};
            return null;
        }
        public static string FireRedLanguage(string language)
        {
            var codes="en|English,ar|Arabic,yue|Cantonese,zh|Chinese,cs|Czech,nl|Dutch,fi|Finnish,fr|French,de|German,el|Greek,hi|Hindi,id|Indonesian,it|Italian,ja|Japanese,ko|Korean,pl|Polish,pt|Portuguese,ro|Romanian,ru|Russian,es|Spanish,th|Thai,tr|Turkish,uk|Ukrainian,vi|Vietnamese";
            return codes.Split(',').Select(x=>x.Split('|')).FirstOrDefault(x=>x[0]==language || x[1]==language)?[1] ?? language;
        }
        public static Dictionary<string, object> Config(ClassicLocalTtsDefinition definition, ClassicLocalTtsSettings settings, int port)
        {
            var folder = Path.Combine(ClassicLocalTtsSettings.Root(definition.Id), "models");
            var model = new Dictionary<string, object>
            {
                {"id", definition.Id}, {"family", definition.Backend},
                {"path", Path.Combine(folder, definition.Model(settings.Model).Files[0].File)},
                {"task", definition.Id == "firered" ? "clon" : "tts"}, {"mode", "offline"}
            };
            if (definition.Id == "kugel")
            {
                var modelFolder = Path.GetDirectoryName((string)model["path"]);
                model["model_spec_override"] = Path.Combine(modelFolder, KugelModelSpec);
                model["session_options"] = new Dictionary<string, object>
                {
                    {"kugelaudio.reference_encoder_path", Path.Combine(modelFolder, KugelReferenceEncoder)}
                };
            }
            return new Dictionary<string, object>
            {
                {"host", "127.0.0.1"}, {"port", port}, {"backend", settings.Variant},
                {"threads", Math.Max(1, Math.Min(8, Environment.ProcessorCount / 2))},
                {"lazy_load", true}, {"models", new[] {model}}
            };
        }
        public static Dictionary<string,object> Payload(ClassicLocalTtsDefinition definition, ClassicLocalTtsSettings settings, string text, string voice, string transcript, string referenceFolder)
        {
            var options = new Dictionary<string,object>();
            var body = new Dictionary<string,object>{{"model",definition.Id},{"input",text},{"response_format","wav"}};
            if(definition.Presets.Contains(voice) && (definition.Id=="kugel" || definition.Id=="voxtraltts")) {
                options["voice_id"]=voice;
            } else if(!definition.Presets.Contains(voice)) {
                if (definition.Id == "voxtraltts") throw new ArgumentException("Voxtral TTS supports preset voices only.");
                if(definition.Id=="firered" && string.IsNullOrWhiteSpace(transcript))throw new ArgumentException("FireRedTTS3 requires the exact reference transcript.");
                body["voice_ref"]=new Dictionary<string,object>{{"type","path"},{"path",Path.Combine(referenceFolder,voice+".wav")}};
                if(definition.Id != "kugel" && !string.IsNullOrWhiteSpace(transcript))options["reference_text"]=transcript;
                else if(definition.Id=="fish" || definition.Id=="breeze")options["reference_text"]=" ";
            }
            if(definition.Id=="firered") {
                if(!definition.Languages.Any(x=>x.Split('|')[0]==FireRedLanguage(settings.Language)))throw new ArgumentException("Select a supported FireRedTTS3 language.");
                options["language"]=FireRedLanguage(settings.Language);
            }
            if(definition.Id=="index25" && !definition.Languages.Any(x=>x.Split('|')[0]==settings.Language))throw new ArgumentException("IndexTTS 2.5 supports Auto, Chinese, English, Japanese, Spanish or Arabic. Use Fish/Higgs for Russian.");
            if(definition.Id=="index25" && settings.Language!="auto")options["language"]=settings.Language;
            if(definition.Id=="index25" && Math.Abs(settings.Speed-1)>0.001)options["duration_factor"]=Math.Max(0.5,Math.Min(2,1/settings.Speed));
            if(definition.Id=="index25" && settings.Emotion!="neutral") {
                var emotions=new[]{"happy","angry","sad","afraid","disgusted","melancholic","surprised","calm"};var index=Array.IndexOf(emotions,settings.Emotion);if(index>=0){var vector=new double[8];vector[index]=1;options["emotion_vector"]=vector;options["emotion_alpha"]=1.0;}
            }
            if(definition.Id=="breeze" && !string.IsNullOrWhiteSpace(settings.Instructions))options["instruction"]=settings.Instructions;
            if(options.Count>0)body["options"]=options;
            return body;
        }
    }
}
