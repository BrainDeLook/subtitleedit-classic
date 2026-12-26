using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Logic.ClassicTiming
{
    public sealed class ClassicRetimingJob : ClassicAlignerContracts.IRunner, ClassicAlignerContracts.IAudioSource
    {
        private static readonly SpeechEngine Engine=new SpeechEngine{Family="crisp"};
        private string _executable,_model,_audio,_folder;
        private int _window;
        public double TotalSeconds { get; private set; }
        internal WavePeakData SpeechPeaks { get; private set; }
        internal bool SpeechIsolationFailed { get; private set; }
        private IProgress<SpeechProgress> _progress;
        public sealed class Preparation
        {
            public string Variant { get; }
            public SpeechModel Aligner { get; }
            public SpeechModel SpeechCheck { get; }
            internal ClassicSpeechExtras.SpeechIsolationModel Isolation { get; set; }
            internal Preparation(string variant, SpeechModel aligner, SpeechModel speechCheck)
            { Variant=variant;Aligner=aligner;SpeechCheck=speechCheck; }
            public string[] MissingAssets()
            {
                var missing=new List<string>();
                if(!File.Exists(ClassicSpeechCatalog.Executable(Engine,Variant)))missing.Add("CrispASR ("+Variant+")");
                foreach(var model in new[]{Aligner,SpeechCheck}.Where(item=>item!=null))
                {
                    missing.AddRange(MissingModelAssets(model));
                }
                if (Isolation != null && !ClassicSpeechExtras.IsIsolationModelInstalled(Isolation))
                {
                    missing.Add(Isolation.ToString());
                }

                return missing.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        private static IEnumerable<string> MissingModelAssets(SpeechModel model)
        {
            var path = ClassicSpeechCatalog.ModelPath(Engine, model);
            if (model.Assets == null || model.Assets.Length == 0)
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length <= 1_000_000)
                {
                    yield return model.Name;
                }

                yield break;
            }

            var folder = Path.GetDirectoryName(path);
            foreach (var asset in model.Assets)
            {
                var file = new FileInfo(Path.Combine(folder, asset.File));
                if (!file.Exists || file.Length != asset.Bytes)
                {
                    yield return asset.File;
                }
            }
        }

        public static Preparation Prepare(string variant,string alignerChoice,bool checkSpeech,string language)
        {
            if(!new[]{"cpu","cpu-legacy","vulkan","cuda","cuda13"}.Contains(variant))throw new ArgumentException("Select a supported compute build.");
            var selected=ClassicSpeechExtras.Catalog.Aligners.FirstOrDefault(a=>a.Choice==alignerChoice) ?? throw new ArgumentException("Unknown forced aligner: "+alignerChoice);
            if(!string.IsNullOrEmpty(selected.Language) && language!="auto" && selected.Language!=language)throw new ArgumentException("The selected wav2vec2 aligner is for "+selected.Language+", not "+language);
            SpeechModel speechCheck=null;
            if(checkSpeech)
            {
                var speech = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
                var ultra = speech.Models.Where(model => model.Name.StartsWith("parakeet-ultra-", StringComparison.Ordinal));
                var candidates = ultra.Concat(speech.Models.Where(model =>
                    model.Name.StartsWith("parakeet-tdt-0.6b-v3", StringComparison.Ordinal)));
                if (ClassicSpeechExtras.NormalizeLanguage(language) == "en")
                {
                    candidates = candidates
                        .Concat(speech.Models.Where(model => model.Name.StartsWith("phonon2-", StringComparison.Ordinal)))
                        .Concat(speech.Models.Where(model => model.Name.StartsWith("parakeet-tdt-1.1b", StringComparison.Ordinal) ||
                            model.Name.StartsWith("parakeet-rnnt-", StringComparison.Ordinal)));
                }

                speechCheck = candidates.FirstOrDefault(model => !MissingModelAssets(model).Any())
                    ?? ultra.First(model => model.Name == "parakeet-ultra-f16.gguf");
            }
            return new Preparation(variant,selected.Model,speechCheck);
        }
        public async Task<SubtitleRetimer.LineResult[]> RunAsync(Subtitle subtitle,string video,double seconds,string variant,bool qwen,bool checkSpeech,string language,SubtitleRetimer.Options options,CancellationToken cancel,IProgress<SpeechProgress> progress,int audioTrack=0)
            => await RunAsync(subtitle,video,seconds,variant,qwen ? "qwen3-forced" : "canary-ctc",checkSpeech,language,options,cancel,progress,audioTrack).ConfigureAwait(false);
        public async Task<SubtitleRetimer.LineResult[]> RunAsync(Subtitle subtitle,string video,double seconds,string variant,string alignerChoice,bool checkSpeech,string language,SubtitleRetimer.Options options,CancellationToken cancel,IProgress<SpeechProgress> progress,int audioTrack=0,Preparation preparation=null,string localExecutable=null,string localModel=null)
        {
            if(seconds<=0 || !File.Exists(video))throw new ArgumentException("Open a local video or audio file first");
            preparation = preparation ?? (localExecutable == null
                ? Prepare(variant, alignerChoice, checkSpeech, language)
                : new Preparation(variant, null, null));
            variant=preparation.Variant;
            _folder=Path.Combine(Path.GetTempPath(),"se-retime-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);
            _progress=progress;TotalSeconds=seconds;
            SpeechPeaks = null;
            SpeechIsolationFailed = false;
            try
            {
                if (localExecutable == null)
                {
                    await ClassicSpeechDownload.EnsureRuntimeAsync(Engine, variant, cancel, progress).ConfigureAwait(false);
                    await ClassicSpeechDownload.EnsureModelAsync(Engine, preparation.Aligner, cancel, progress).ConfigureAwait(false);
                    if (preparation.SpeechCheck != null)
                    {
                        await ClassicSpeechDownload.EnsureModelAsync(Engine, preparation.SpeechCheck, cancel, progress).ConfigureAwait(false);
                    }
                }

                _executable = localExecutable ?? ClassicSpeechCatalog.Executable(Engine, variant);
                _model = localModel ?? ClassicSpeechCatalog.ModelPath(Engine, preparation.Aligner);
                _audio = Path.Combine(_folder, "source.wav");
                await Ffmpeg("-nostdin -y -i "+Q(video)+" -map 0:a:"+Math.Max(0,audioTrack)+" -vn -af aresample=async=1:first_pts=0"+MediaTimeline.ForFile(video).PadFilter+" -ar 16000 -ac 1 -c:a pcm_s16le "+Q(_audio),cancel).ConfigureAwait(false);
                if (preparation.Isolation != null)
                {
                    var sourceAudio = _audio;
                    try
                    {
                        _audio = await ClassicSpeechExtras.IsolateAsync(_audio, _folder, variant, preparation.Isolation, cancel, progress)
                            .ConfigureAwait(false);
                        SpeechPeaks = await Task.Run(() =>
                        {
                            using var generator = new WavePeakGenerator(_audio);
                            // The PCM fed to the separator is already padded to the editor timeline.
                            return generator.GeneratePeaks(0, null);
                        }, cancel).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is SpeechEngineProcessException or IOException or InvalidDataException)
                    {
                        SeLogger.Error(error, "Speech isolation for timing");
                        SpeechIsolationFailed = _audio == sourceAudio;
                    }
                }
                List<SpeechToTextCheck.HeardWord> heard=null;
                IReadOnlyList<double> restarts = null;
                if (preparation.SpeechCheck != null)
                {
                    var speechEngine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
                    var vadPath = ClassicSpeechExtras.VadPath(speechEngine, ClassicSpeechOptions.Load());
                    if (vadPath != "webrtc" && !File.Exists(vadPath))
                    {
                        vadPath = ClassicSpeechExtras.VadPath(speechEngine, new ClassicSpeechOptions { Vad = "silero" });
                        if (!File.Exists(vadPath)) vadPath = null;
                    }

                    heard = await HearAsync(preparation.SpeechCheck, language, _audio, Path.Combine(_folder, "heard"), cancel, progress, vadPath).ConfigureAwait(false);
                    if (options.AdjustStart && heard?.Count > 0 && vadPath != null)
                    {
                        var vadOutput = Path.Combine(_folder, "speech-restarts.json");
                        try
                        {
                            var args = SpeechArguments(preparation.SpeechCheck, language, _audio, vadPath);
                            await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(_executable,
                                args + " --vad-export-raw " + Q(vadOutput)) { WorkingDirectory = Path.GetDirectoryName(_executable) },
                                cancel, null).ConfigureAwait(false);
                            restarts = ParseSpeechRestarts(File.ReadAllText(vadOutput));
                        }
                        catch (Exception error) when (error is SpeechEngineProcessException or IOException or JsonException)
                        {
                            SeLogger.Error(error, "Speech restart timing check");
                        }
                    }
                }
                var lines=subtitle.Paragraphs.Select(p=>new SubtitleRetimer.Line(p.IsComment ? string.Empty : p.Text,p.StartTime.TotalSeconds,p.EndTime.TotalSeconds)).ToList();
                var synced=lines;RoughSync.Result sync=null;
                if(heard!=null)
                {
                    sync=RoughSync.Measure(lines,heard);
                    if(sync!=null && sync.MaxAbsOffset>options.MaxShiftSeconds)synced=RoughSync.Apply(lines,sync);else sync=null;
                }
                var alignmentProgress=new Progress<SubtitleRetimer.Progress>(p=>progress?.Report(new SpeechProgress{Message="Aligning batch "+p.BatchIndex+" / "+p.BatchCount,Percent=(int)p.Percent}));
                SpeechStartRefiner.Context refiner = null;
                if (heard != null && options.RefineStartsWithAudioLevel && options.AdjustStart)
                {
                    var refineProgress = new Progress<(int Done, int Total)>(state => progress?.Report(new SpeechProgress
                    {
                        Message = ClassicLocalization.Text("Уточнение начала реплик", "Refining cue starts") + " " + state.Done + " / " + state.Total,
                        Percent = state.Done * 100 / Math.Max(1, state.Total),
                    }));
                    refiner = new SpeechStartRefiner.Context(_audio, _folder,
                        async (clip, token) => await HearAsync(preparation.SpeechCheck, language, clip,
                            Path.Combine(_folder, Path.GetFileNameWithoutExtension(clip) + "-words"), token, null).ConfigureAwait(false),
                        Progress: refineProgress);
                }
                var result = (await new SubtitleRetimer(this, this, options)
                    .RetimeAsync(synced, alignmentProgress, cancel, heard, refiner, restarts).ConfigureAwait(false)).ToArray();
                if(sync!=null)RoughSync.Merge(lines,synced,result);
                return result;
            }
            finally{if(Directory.Exists(_folder))Directory.Delete(_folder,true);}
        }
        private static string SpeechArguments(SpeechModel model, string language, string audio, string vadPath)
        {
            var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
            return "--backend " + Q(engine.Backend) + " -l " + Q(language) + " -m " + Q(ClassicSpeechCatalog.ModelPath(engine, model)) +
                " -f " + Q(audio) + (vadPath == null ? "" : " --vad --vad-model " + Q(vadPath));
        }

        private async Task<List<SpeechToTextCheck.HeardWord>> HearAsync(SpeechModel model, string language, string audio,
            string output, CancellationToken cancel, IProgress<SpeechProgress> progress, string vadPath = null)
        {
            var args = SpeechArguments(model, language, audio, vadPath) + " --output-srt -of " + Q(output) + " -ml 1 -sow";
            if (progress != null) args += " --print-progress";
            try
            {
                await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(_executable, args)
                    { WorkingDirectory = Path.GetDirectoryName(_executable) }, cancel, progress).ConfigureAwait(false);
                return File.Exists(output + ".srt") ? ParseHeardWords(File.ReadAllText(output + ".srt")) : null;
            }
            catch (SpeechEngineProcessException error)
            {
                SeLogger.Error(error, "Speech-to-text timing check");
                return null;
            }
        }

        public static IReadOnlyList<double> ParseSpeechRestarts(string json)
        {
            var vad = JsonConvert.DeserializeObject<RawVadResult>(json)?.Vad;
            if (vad == null || vad.SampleRate <= 0 || vad.Slices == null) return Array.Empty<double>();
            var restarts = new List<double>();
            long previousEnd = 0;
            foreach (var slice in vad.Slices)
            {
                if (slice.Start < 0 || slice.End <= slice.Start) continue;
                if (slice.Start - previousEnd >= vad.SampleRate) restarts.Add((double)slice.Start / vad.SampleRate);
                previousEnd = Math.Max(previousEnd, slice.End);
            }

            return restarts;
        }

        private sealed class RawVadResult
        {
            [JsonProperty("crispasr_vad")] public RawVad Vad { get; set; }
        }

        private sealed class RawVad
        {
            [JsonProperty("sample_rate")] public int SampleRate { get; set; }
            public RawVadSlice[] Slices { get; set; }
        }

        private sealed class RawVadSlice
        {
            public long Start { get; set; }
            public long End { get; set; }
        }
        public static List<SpeechToTextCheck.HeardWord> ParseHeardWords(string srt)
        {
            var result=new List<SpeechToTextCheck.HeardWord>();
            foreach(var paragraph in ClassicSpeechRunner.ParseSrt(srt).Paragraphs)
            {
                var parts=HtmlUtil.RemoveHtmlTags(paragraph.Text,true).Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                var chars=parts.Sum(p=>p.Length);var start=paragraph.StartTime.TotalSeconds;
                foreach(var part in parts){var length=chars>0 ? paragraph.Duration.TotalSeconds*part.Length/chars : 0;result.Add(new SpeechToTextCheck.HeardWord(part,start,start+length));start+=length;}
            }
            return result;
        }
        public async Task<string> AlignAsync(string audioFileName,string textFileName,CancellationToken cancellationToken)
        {
            var output=Path.ChangeExtension(audioFileName,".aligned.srt");
            var args="--align-only -am "+Q(_model)+" -f "+Q(audioFileName)+" --text-file "+Q(textFileName)+" --align-granularity segment --align-output "+Q(output)+" --no-prints";
            try
            {
                await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(_executable,args){WorkingDirectory=Path.GetDirectoryName(_executable)},cancellationToken,_progress).ConfigureAwait(false);
            }
            catch(SpeechEngineProcessException error)
            {
                throw new ForcedAlignerException(error.Message,error.Diagnostics,error.ExitCode);
            }
            if(!File.Exists(output))throw new ForcedAlignerException("The aligner finished without producing a transcript.");
            return File.ReadAllText(output);
        }
        public async Task<string> ExtractWindowAsync(double startSeconds,double durationSeconds,CancellationToken cancellationToken)
        {
            var output=Path.Combine(_folder,"window-"+(++_window)+".wav");
            await Ffmpeg("-nostdin -y -ss "+startSeconds.ToString(CultureInfo.InvariantCulture)+" -i "+Q(_audio)+" -t "+durationSeconds.ToString(CultureInfo.InvariantCulture)+" -ar 16000 -ac 1 -c:a pcm_s16le "+Q(output),cancellationToken).ConfigureAwait(false);
            return output;
        }
        private Task Ffmpeg(string args,CancellationToken cancel)=>ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation,args),cancel,_progress);
        private static string Q(string value)=>ClassicSpeechRunner.Quote(value);
    }
}
