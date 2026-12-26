using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.AudioToText;
using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nikse.SubtitleEdit.Logic.SpeechToText
{
    public sealed class SpeechModel
    {
        public string Name { get; set; }
        public string Size { get; set; }
        public string[] Urls { get; set; }
        public bool Aligner { get; set; }
        public ClassicLocalTtsFile[] Assets { get; set; }
        public override string ToString() => Name + (string.IsNullOrEmpty(Size) ? "" : "  (" + Size + ")");
    }

    public sealed class SpeechLanguage
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }

    public sealed class SpeechEngine
    {
        public string Name { get; set; }
        public string Family { get; set; }
        public string Backend { get; set; }
        public bool NativeTimings { get; set; }
        public List<SpeechLanguage> Languages { get; set; }
        public List<SpeechModel> Models { get; set; }
        public override string ToString() => Name.Replace("Crisp ASR ", "");
    }

    public static class ClassicSpeechCatalog
    {
        public const string Crisp = "Crisp ASR";
        public const string Qwen = "Qwen3 ASR CPP";
        public const string WhisperX = "WhisperX";
        public const string CppVulkan = "Whisper CPP Vulkan";
        public const string CompatibleApi = "OpenAI-compatible / vLLM";
        public const string DefaultCrispBackend = "cohere_v2";
        public const string AzureSpeech = "Azure Speech (MAI-Transcribe)";
        public static readonly string[] CloudNames = { "OpenRouter ASR", "DashScope Qwen3 ASR", "Google Cloud ASR v2", AzureSpeech };
        public static string CloudId(string name) => name switch
        {
            "OpenRouter ASR" => "openrouter",
            "DashScope Qwen3 ASR" => "dashscope",
            AzureSpeech => ClassicAzureAsr.Backend,
            _ => "google",
        };
        public static readonly List<SpeechEngine> Engines = Load();
        public static string Root => Path.Combine(Configuration.DataDirectory, "ClassicSpeechToText");
        internal static string OptionsFile => Path.Combine(Root, "settings.json");

        private static List<SpeechEngine> Load()
        {
            using (var stream = typeof(ClassicSpeechCatalog).Assembly.GetManifestResourceStream("ClassicSpeechModels.json"))
            {
                if (stream == null) throw new InvalidOperationException("Speech-to-text model catalog is missing.");
                using (var reader = new StreamReader(stream))
                {
                    var engines = JsonConvert.DeserializeObject<List<SpeechEngine>>(reader.ReadToEnd());
                    var qualityOrder = new[]
                    {
                        DefaultCrispBackend, "parakeet", "qwen3", "gigaam", "kyutai-stt", "canary", "granite-4.1", "voxtral",
                        "firered-asr", "funasr", "sensevoice", "glm-asr", "jais-asr", "mega-asr", "omniasr",
                        "moss-diarize", "index-echo"
                    };
                    return engines.OrderBy(engine =>
                    {
                        var index = engine.Family == "crisp" ? Array.IndexOf(qualityOrder, engine.Backend) : -1;
                        return index >= 0 ? index : qualityOrder.Length;
                    }).ToList();
                }
            }
        }

        public static SpeechEngine Get(string selection, string backend)
        {
            if (selection == AzureSpeech)
            {
                var settings = ClassicCloudAsrSettings.Load(ClassicAzureAsr.Backend);
                return new SpeechEngine
                {
                    Name = AzureSpeech,
                    Family = "compatible-api",
                    Backend = ClassicAzureAsr.Backend,
                    NativeTimings = true,
                    Languages = ClassicAzureAsr.Languages(),
                    Models = new List<SpeechModel> { new SpeechModel { Name = settings.Api.Model } },
                };
            }

            if(CloudNames.Contains(selection))return new SpeechEngine{Name=selection,Family="compatible-api",Backend=CloudId(selection),NativeTimings=true,Languages=new[]{new SpeechLanguage{Code="auto",Name="Auto detect"}}.Concat(WhisperLanguage.Languages.Select(l=>new SpeechLanguage{Code=l.Code,Name=l.Name})).ToList(),Models=new List<SpeechModel>{new SpeechModel{Name=ClassicCloudAsrSettings.Load(CloudId(selection)).Api.Model}}};
            if(selection==CompatibleApi)return new SpeechEngine{Name=CompatibleApi,Family="compatible-api",Backend="api",NativeTimings=true,Languages=new[]{new SpeechLanguage{Code="auto",Name="Auto detect"}}.Concat(WhisperLanguage.Languages.Select(l=>new SpeechLanguage{Code=l.Code,Name=l.Name})).ToList(),Models=new List<SpeechModel>{new SpeechModel{Name=ClassicCompatibleAsrSettings.Load().Model}}};
            if (selection == Crisp)
            {
                backend = backend == "cohere" ? DefaultCrispBackend : backend;
                return Engines.First(e => e.Family == "crisp" && (e.Backend == backend || e.Name == backend));
            }
            if (selection == Qwen) return Engines.First(e => e.Family == "qwen");
            if (selection == WhisperX || selection == CppVulkan)
            {
                var cpp = selection == CppVulkan;
                var sourceModels = cpp ? new WhisperCppModel().Models : new WhisperPurfviewFasterWhisperModel().Models.Concat(new[]{ClassicLegacyAsr.AnimeModel()}).ToArray();
                return new SpeechEngine
                {
                    Name = selection, Family = cpp ? "cpp" : "whisperx", Backend = "", NativeTimings = true,
                    Languages = new[] { new SpeechLanguage { Code = "auto", Name = "Auto detect" } }.Concat(
                        WhisperLanguage.Languages.Select(l => new SpeechLanguage { Code = l.Code, Name = l.Name })).ToList(),
                    Models = sourceModels.Where(m => !m.Name.EndsWith(".nb", StringComparison.Ordinal)).Select(m => new SpeechModel
                    {
                        Name = cpp ? "ggml-" + m.Name + ".bin" : m.Name,
                        Size = m.Size, Urls = m.Urls
                    }).ToList()
                };
            }
            return null;
        }

        public static string ModelPath(SpeechEngine engine, SpeechModel model) =>
            Path.Combine(Root, "Models", engine.Family == "crisp" ? "crisp" : engine.Family, Path.GetFileName(model.Name));

        public static IEnumerable<SpeechLanguage> ModelLanguages(SpeechEngine engine, SpeechModel model)
        {
            if (model.Name.StartsWith("haas-ja-v1.0-dialogue-", StringComparison.Ordinal))
                return engine.Languages.Where(l => l.Code == "ja");
            if (engine.Backend != "gigaam") return engine.Languages;
            if (model.Name.StartsWith("gigaam-v4-", StringComparison.OrdinalIgnoreCase))
                return engine.Languages.Where(l => l.Code == "auto" || l.Code == "en" || l.Code == "ru");
            if (model.Name.StartsWith("gigaam-v3-", StringComparison.OrdinalIgnoreCase))
                return engine.Languages.Where(l => l.Code == "ru");
            return engine.Languages;
        }

        internal static string RuntimeLanguage(SpeechEngine engine, SpeechModel model, string language)
        {
            if (engine.Backend != "gigaam") return language;
            if (model.Name.StartsWith("gigaam-v3-", StringComparison.OrdinalIgnoreCase)) return "ru";
            // Auto uses GigaAM v4's bilingual model for English.
            if (model.Name.StartsWith("gigaam-v4-", StringComparison.OrdinalIgnoreCase) && language != "ru") return "auto";
            return language;
        }

        public static string WhisperXModelFolder(SpeechModel model)
        {
            if (model.Name == ClassicLegacyAsr.AnimeName) return ClassicLegacyAsr.AnimeFolder;
            var repository = WhisperXRepository(model);
            return Path.Combine(new WhisperPurfviewFasterWhisperModel().ModelFolder, repository.Split('/').Last());
        }

        public static string WhisperXRepository(SpeechModel model)
        {
            if (model.Name == "distil-large-v3.5") return "distil-whisper/distil-large-v3.5-ct2";
            var url = model.Urls?.FirstOrDefault() ?? throw new InvalidDataException("No WhisperX model URL.");
            var uri = new Uri(url);
            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (!uri.Host.Equals("huggingface.co", StringComparison.OrdinalIgnoreCase) || parts.Length < 4)
                throw new InvalidDataException("Expected a Hugging Face WhisperX model URL.");
            return parts[0] + "/" + parts[1];
        }

        public static string InstalledWhisperXModel(SpeechModel model)
        {
            var folder = WhisperXModelFolder(model);
            if (CompleteWhisperXModel(folder)) return folder;
            var cache = Environment.GetEnvironmentVariable("HF_HUB_CACHE") ?? Environment.GetEnvironmentVariable("HUGGINGFACE_HUB_CACHE");
            if (string.IsNullOrWhiteSpace(cache))
            {
                var home = Environment.GetEnvironmentVariable("HF_HOME");
                if (string.IsNullOrWhiteSpace(home))
                {
                    var xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
                    home = Path.Combine(string.IsNullOrWhiteSpace(xdg) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache") : xdg, "huggingface");
                }
                cache = Path.Combine(home, "hub");
            }
            if (cache.StartsWith("~", StringComparison.Ordinal)) cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), cache.Substring(1).TrimStart('/', '\\'));
            foreach (var hub in new[] { cache, Path.Combine(Root, "Models", "hf-cache", "hub") }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var snapshots = Path.Combine(hub, "models--" + WhisperXRepository(model).Replace("/", "--"), "snapshots");
                if (!Directory.Exists(snapshots)) continue;
                var snapshot = Directory.EnumerateDirectories(snapshots).FirstOrDefault(CompleteWhisperXModel);
                if (snapshot != null) return snapshot;
            }
            return null;
        }

        private static bool CompleteWhisperXModel(string folder) => File.Exists(Path.Combine(folder, "config.json")) &&
            File.Exists(Path.Combine(folder, "model.bin")) && new FileInfo(Path.Combine(folder, "model.bin")).Length > 10000000;

        public static string WhisperXRussianAligner => Path.Combine(Root, "Models", "whisperx-russian-aligner", "2329100508896c6d9b157019803ab5601e6f3406");

        public static string EngineDirectory(SpeechEngine engine, string variant) =>
            Path.Combine(Root, "Engines", engine.Family, PinnedVersion(engine), variant);

        public static string PinnedVersion(SpeechEngine engine) => engine.Family == "crisp" ? "0.8.61" :
            engine.Family == "qwen" ? "0.1.11" : engine.Family == "cpp" ? "1.9.6-vulkan197" : "1.0.1-build103";

        public static string RuntimeUrl(SpeechEngine engine, string variant)
        {
            if (engine.Family == "crisp")
            {
                if (!new[] { "cpu", "cpu-legacy", "vulkan", "cuda", "cuda13" }.Contains(variant)) throw new ArgumentException("Unsupported Crisp ASR build");
                return "https://github.com/CrispStrobe/CrispASR/releases/download/v" + PinnedVersion(engine) + "/crispasr-windows-x86_64-" + variant + ".zip";
            }
            if (engine.Family == "qwen")
                return "https://github.com/niksedk/qwen3-asr.cpp/releases/download/v0.1.11/qwen3-asr-cpp-win64" + (variant == "vulkan" ? "-vulkan" : "") + ".zip";
            if (engine.Family == "cpp") return "https://github.com/SubtitleEdit/support-files/releases/download/whispercpp-197/whisper-vulkan-x64.zip";
            if (engine.Family == "whisperx") return "https://github.com/SubtitleEdit/support-files/releases/download/whisperx-standalone-103/whisperx-standalone-windows-x64.7z";
            throw new ArgumentException("Unknown speech engine");
        }

        public static string Executable(SpeechEngine engine, string variant)
        {
            return ExecutableInDirectory(engine, EngineDirectory(engine, variant));
        }

        internal static string ExecutableInDirectory(SpeechEngine engine, string directory)
        {
            var names = engine.Family == "crisp" ? new[] { "crispasr.exe" } : engine.Family == "qwen" ?
                new[] { "qwen3-asr-cli.exe", "qwen3-asr.exe", "main.exe" } : engine.Family == "cpp" ?
                new[] { "whisper-cli.exe", "main.exe" } : new[] { "whisperx.exe", "whisperx-standalone.exe" };
            if (Directory.Exists(directory))
                foreach (var name in names)
                {
                    var found = Directory.GetFiles(directory, name, SearchOption.AllDirectories).FirstOrDefault();
                    if (found != null) return found;
                }
            return Path.Combine(directory, names[0]);
        }
    }

    public sealed class ClassicSpeechOptions
    {
        public string Engine { get; set; } = ClassicSpeechCatalog.Crisp;
        public string Backend { get; set; } = ClassicSpeechCatalog.DefaultCrispBackend;
        public string Variant { get; set; } = "vulkan";
        public string Language { get; set; } = "auto";
        public string PreferredLanguage { get; set; }
        public string CustomQwenModel {get;set;} = "";
        public string Model { get; set; } = "";
        public string Aligner { get; set; } = "";
        public bool UseVad { get; set; }
        public string Vad { get; set; } = "auto";
        public bool IsolateSpeech { get; set; }
        public bool DetectSpeakers { get; set; }
        public bool WhisperXAlignWords { get; set; } = true;
        public bool TranslateToEnglish { get; set; }
        public bool RetryWithoutVad { get; set; } = true;
        public bool RemoveNonSpeech { get; set; }
        public bool RemoveRepeats { get; set; }
        public bool HighlightWords { get; set; }
        public bool SingleWords { get; set; }
        public Dictionary<string, bool> VadEnabledByEngine { get; set; } = new Dictionary<string, bool>();
        public Dictionary<string, string> ExtraArguments { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, string> LastModels { get; set; } = new Dictionary<string, string>();

        public static ClassicSpeechOptions Load()
        {
            var path = ClassicSpeechCatalog.OptionsFile;
            try
            {
                var options = File.Exists(path) ? JsonConvert.DeserializeObject<ClassicSpeechOptions>(File.ReadAllText(path)) ?? new ClassicSpeechOptions() : new ClassicSpeechOptions();
                options.VadEnabledByEngine = options.VadEnabledByEngine ?? new Dictionary<string, bool>();
                // An older saved Qwen setting is an explicit preference. New Qwen users get VAD on.
                if (File.Exists(path) && options.Engine == ClassicSpeechCatalog.Crisp && options.Backend == "qwen3" && !options.VadEnabledByEngine.ContainsKey("crisp:qwen3"))
                    options.VadEnabledByEngine["crisp:qwen3"] = options.UseVad;
                options.ExtraArguments = options.ExtraArguments ?? new Dictionary<string, string>();
                options.LastModels = options.LastModels ?? new Dictionary<string, string>();
                var cohere = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, ClassicSpeechCatalog.DefaultCrispBackend);
                if (options.LastModels.TryGetValue(cohere.Name, out var savedCohereModel) &&
                    !cohere.Models.Any(model => model.Name == savedCohereModel))
                {
                    options.LastModels[cohere.Name] = cohere.Models[0].Name;
                }

                if (options.Backend is "cohere" or "ark-asr")
                {
                    options.Backend = cohere.Backend;
                    if (options.Engine == ClassicSpeechCatalog.Crisp)
                    {
                        options.Model = options.LastModels.TryGetValue(cohere.Name, out var model)
                            ? model : cohere.Models[0].Name;
                    }
                }

                return options;
            }
            catch (IOException) { return new ClassicSpeechOptions(); }
            catch (JsonException) { return new ClassicSpeechOptions(); }
        }

        public void Save()
        {
            if (Engine == ClassicSpeechCatalog.Crisp && Backend == "qwen3" && !VadEnabledByEngine.ContainsKey("crisp:qwen3"))
                VadEnabledByEngine["crisp:qwen3"] = true;
            Directory.CreateDirectory(ClassicSpeechCatalog.Root);
            var path = ClassicSpeechCatalog.OptionsFile;
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonConvert.SerializeObject(this, Formatting.Indented));
                // Keep replacement atomic when a Modify-only directory permits file writes but
                // not copying the existing file's security metadata (for example, a sandbox).
                if (File.Exists(path)) File.Replace(temporary, path, null, true); else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
