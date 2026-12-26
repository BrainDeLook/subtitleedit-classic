using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Logic.SpeechToText
{
    public sealed class ClassicSpeechAssetOption
    {
        public string Choice { get; set; }
        public string Language { get; set; }
        public string Display { get; set; }
        public SpeechModel Model { get; set; }
        public override string ToString() => Display ?? Choice;
    }
    public sealed class ClassicSpeechExtras
    {
        public List<ClassicSpeechAssetOption> Aligners { get; set; }
        public List<ClassicSpeechAssetOption> Auxiliary { get; set; }
        public static readonly ClassicSpeechExtras Catalog = Load();
        public static readonly string[] VadChoices = {"auto", "silero", "firered", "whisper-vad", "webrtc"};
        public static readonly string[] VadNames = {"Auto (backend default)", "Silero", "FireRedVAD", "Whisper-VAD", "WebRTC"};
        private static readonly SpeechEngine Crisp = new SpeechEngine {Family = "crisp"};
        private static readonly HashSet<string> CanaryLanguages = new HashSet<string>("bg hr cs da nl en et fi fr de el hu it lv lt mt pl pt ro sk sl es sv ru uk".Split(' '));
        private static readonly HashSet<string> QwenLanguages = new HashSet<string>("zh en fr de it ja ko pt ru es".Split(' '));
        internal sealed record SpeechIsolationModel(string Name, SpeechModel Model, string Stem, bool CpuOnly)
        {
            public override string ToString() => Name + " (" + Model.Size + ")";
        }

        internal static IReadOnlyList<SpeechIsolationModel> IsolationModels { get; } = new[]
        {
            new SpeechIsolationModel("Mel-Band RoFormer", Catalog.Auxiliary.Single(a => a.Choice == "roformer").Model, "vocals", false),
            new SpeechIsolationModel("HTDemucs", Catalog.Auxiliary.Single(a => a.Choice == "htdemucs").Model, "vocals", false),
            new SpeechIsolationModel("Inworld Voice Isolator", Catalog.Auxiliary.Single(a => a.Choice == "inworld").Model, "voice", true),
        };
        private static ClassicSpeechExtras Load()
        {
            using (var stream = typeof(ClassicSpeechExtras).Assembly.GetManifestResourceStream("ClassicSpeechExtras.json"))
            using (var reader = new StreamReader(stream)) return JsonConvert.DeserializeObject<ClassicSpeechExtras>(reader.ReadToEnd());
        }
        public static bool RequiresVad(SpeechEngine engine) => engine.Backend == "gigaam" || engine.Backend == "jais-asr" ||
            engine.Backend == ClassicSpeechCatalog.DefaultCrispBackend;
        public static bool NeedsVad(SpeechEngine engine) => engine.Family == "crisp" &&
            (RequiresVad(engine) || engine.Backend == "mega-asr" || engine.Backend == "index-echo" || engine.Backend == "granite-4.1");
        private static readonly System.Text.RegularExpressions.Regex ExplicitVad = new System.Text.RegularExpressions.Regex(@"(^|\s)(--vad|-vm|--vad-model|--chunk-seconds|-ck)\b", System.Text.RegularExpressions.RegexOptions.Compiled);
        public static bool VadEnabled(SpeechEngine engine, ClassicSpeechOptions options) =>
            options.VadEnabledByEngine.TryGetValue(engine.Family + ":" + engine.Backend, out var enabled)
                ? enabled : engine.Family == "crisp" && engine.Backend == "qwen3" || options.UseVad;
        public static bool UseVad(SpeechEngine engine, ClassicSpeechOptions options)
        {
            if (RequiresVad(engine)) return true;
            if (engine.Family != "crisp" || !(VadEnabled(engine, options) || NeedsVad(engine))) return false;
            options.ExtraArguments.TryGetValue(engine.Name, out var extra);
            return !ExplicitVad.IsMatch(extra ?? "");
        }
        public static bool CanDiarize(SpeechEngine engine) => engine.Family == "crisp" && engine.Backend != "moss-diarize";
        public static string EffectiveVad(SpeechEngine engine, ClassicSpeechOptions options)
        {
            if (engine.Backend == "index-echo") return "silero";
            if (string.IsNullOrEmpty(options.Vad) || options.Vad == "auto")
                return engine.Backend == "qwen3" ? "firered" : "silero";
            if (!VadChoices.Contains(options.Vad)) throw new ArgumentException("Unknown VAD: " + options.Vad);
            return options.Vad;
        }
        public static string VadPath(SpeechEngine engine, ClassicSpeechOptions options)
        {
            var choice = EffectiveVad(engine, options);
            return choice == "webrtc" ? "webrtc" : ClassicSpeechCatalog.ModelPath(Crisp, Catalog.Auxiliary.First(a => a.Choice == choice).Model);
        }
        public static string DiarizationPath => ClassicSpeechCatalog.ModelPath(Crisp, Catalog.Auxiliary.First(a => a.Choice == "sortformer").Model);
        public static async Task EnsureAsync(SpeechEngine engine, ClassicSpeechOptions options, CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            if (engine.Family != "crisp") return;
            var required = new List<string>();
            if (UseVad(engine, options)) {var choice = EffectiveVad(engine, options); if (choice != "webrtc") required.Add(choice);}
            if (options.DetectSpeakers && CanDiarize(engine)) required.Add("sortformer");
            if (options.IsolateSpeech) required.Add("roformer");
            foreach (var choice in required)
            {
                var model = Catalog.Auxiliary.First(a => a.Choice == choice).Model;
                if (choice == "roformer")
                {
                    var previous = Path.Combine(ClassicDubbingSettings.Root, "models", model.Name); var target = ClassicSpeechCatalog.ModelPath(Crisp, model);
                    if (!File.Exists(target) && File.Exists(previous) && new FileInfo(previous).Length == model.Assets[0].Bytes)
                    {
                        await Nikse.SubtitleEdit.Logic.ClassicCast.ClassicVoiceAssets.CheckHashAsync(previous,model.Assets[0].Hash,cancel).ConfigureAwait(false);
                        await Task.Run(() => {cancel.ThrowIfCancellationRequested(); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(previous,target);},cancel).ConfigureAwait(false);
                    }
                }
                await ClassicSpeechDownload.EnsureModelAsync(Crisp, model, cancel, progress).ConfigureAwait(false);
            }
        }
        public static Task<string> IsolateAsync(string wave, string job, string variant, CancellationToken cancel, IProgress<SpeechProgress> progress) =>
            IsolateAsync(wave, job, variant, IsolationModels[0], cancel, progress);

        internal static bool IsIsolationModelInstalled(SpeechIsolationModel isolation)
        {
            var model = isolation.Model;
            var asset = model.Assets[0];
            var existing = Path.Combine(ClassicDubbingSettings.Root, "models", model.Name);
            var path = ClassicSpeechCatalog.ModelPath(Crisp, model);
            return HasIsolationAsset(path, asset.Bytes) || HasIsolationAsset(existing, asset.Bytes);
        }

        private static bool HasIsolationAsset(string path, long size) => File.Exists(path) && new FileInfo(path).Length == size;

        internal static async Task<string> IsolateAsync(string wave, string job, string variant, SpeechIsolationModel isolation,
            CancellationToken cancel, IProgress<SpeechProgress> progress)
        {
            var model = isolation.Model;
            var asset = model.Assets[0];
            await ClassicSpeechDownload.EnsureRuntimeAsync(Crisp, variant, cancel, progress).ConfigureAwait(false);
            var modelPath = ClassicSpeechCatalog.ModelPath(Crisp, model);
            var existing = Path.Combine(ClassicDubbingSettings.Root, "models", model.Name);
            if (!HasIsolationAsset(modelPath, asset.Bytes) && HasIsolationAsset(existing, asset.Bytes))
            {
                await Nikse.SubtitleEdit.Logic.ClassicCast.ClassicVoiceAssets.CheckHashAsync(existing, asset.Hash, cancel).ConfigureAwait(false);
                modelPath = existing;
            }
            else
            {
                await ClassicSpeechDownload.EnsureModelAsync(Crisp, model, cancel, progress).ConfigureAwait(false);
            }

            var folder = Path.Combine(job, "isolated");
            Directory.CreateDirectory(folder);
            var exe = ClassicSpeechCatalog.Executable(Crisp, variant);
            var arguments = BuildIsolationArguments(isolation, modelPath, Path.GetFullPath(wave), folder);
            progress?.Report(new SpeechProgress { Message = ClassicLocalization.Text("Выделение речи…", "Isolating speech…") });
            await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(exe, arguments) { WorkingDirectory = Path.GetDirectoryName(exe) },
                cancel, progress).ConfigureAwait(false);
            var stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(wave) + "_" + isolation.Stem + ".wav");
            if (!File.Exists(stem)) throw new InvalidDataException("Speech isolation produced no speech stem.");
            var output = Path.Combine(job, "speech.wav");
            await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, "-nostdin -y -i " + ClassicSpeechRunner.Quote(stem) + " -vn -ar 16000 -ac 1 -c:a pcm_s16le " + ClassicSpeechRunner.Quote(output)), cancel, progress).ConfigureAwait(false);
            if (!File.Exists(output) || new FileInfo(output).Length <= 44) throw new InvalidDataException("Speech isolation produced empty audio.");
            return output;
        }

        internal static string BuildIsolationArguments(SpeechIsolationModel isolation, string modelPath, string wave, string folder) =>
            "-m " + ClassicSpeechRunner.Quote(modelPath) + " -f " + ClassicSpeechRunner.Quote(wave) +
            " --separate --stems " + isolation.Stem + " --sep-output-dir " + ClassicSpeechRunner.Quote(folder) +
            (isolation.CpuOnly ? " --no-gpu" : "");
        public static IEnumerable<ClassicSpeechAssetOption> RankedAligners(string language)
        {
            language = NormalizeLanguage(language);
            return Catalog.Aligners.OrderBy(a => a.Language == language ? (language == "en" ? 1.5 : 0) : a.Choice == "canary-ctc" ? (CanaryLanguages.Contains(language) || language == "auto" ? 1 : 3) : a.Choice.StartsWith("qwen3-forced", StringComparison.Ordinal) ? (QwenLanguages.Contains(language) ? 2 : 4) : 5);
        }
        public static bool CanCheckSpeech(string language) => string.IsNullOrEmpty(language) || language == "auto" || CanaryLanguages.Contains(language);
        public static string NormalizeLanguage(string language){var code=(language??"auto").Split('_')[0].ToLowerInvariant();if(code.Length==3){var culture=System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.NeutralCultures).FirstOrDefault(c=>c.ThreeLetterISOLanguageName==code);if(culture!=null)code=culture.TwoLetterISOLanguageName;}return code;}
        public static bool SupportsAligner(ClassicSpeechAssetOption aligner, string language){language=NormalizeLanguage(language);return string.IsNullOrEmpty(language) || language == "auto" || (!string.IsNullOrEmpty(aligner.Language) ? aligner.Language == language : aligner.Choice == "canary-ctc" ? CanaryLanguages.Contains(language) : QwenLanguages.Contains(language));}
        public static Subtitle ProcessByActor(Subtitle source, Func<Subtitle, Subtitle> process)
        {
            if (source.Paragraphs.All(p => string.IsNullOrEmpty(p.Actor))) return process(source);
            var result = new Subtitle(source); result.Paragraphs.Clear();
            for (var i = 0; i < source.Paragraphs.Count;)
            {
                var actor = source.Paragraphs[i].Actor ?? ""; var group = new Subtitle(source); group.Paragraphs.Clear();
                do {group.Paragraphs.Add(new Paragraph(source.Paragraphs[i++], false));}
                while (i < source.Paragraphs.Count && (source.Paragraphs[i].Actor ?? "") == actor);
                var processed = process(group); foreach (var p in processed.Paragraphs) p.Actor = actor;
                result.Paragraphs.AddRange(processed.Paragraphs);
            }
            return result;
        }
    }
}
