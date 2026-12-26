using Nikse.SubtitleEdit.UiLogic.SpellCheck;
using Nikse.SubtitleEdit.UiLogic.Ocr.FixEngine;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.BluRaySup;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.ContainerFormats.Matroska;
using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4;
using Nikse.SubtitleEdit.Core.Interfaces;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Core.VobSub;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicFormats;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using Nikse.SubtitleEdit.Logic.Ocr;
using Nikse.SubtitleEdit.Logic.VideoOcr;
using Nikse.SubtitleEdit.Logic.Ocr.Tesseract;

namespace Nikse.SubtitleEdit.ClassicConsole
{
    public static class Program
    {
        private sealed class RetryNotice : IProgress<TimeSpan>
        {
            private readonly string _operation;

            public RetryNotice(string operation) => _operation = operation;

            public void Report(TimeSpan delay)
            {
                Console.Error.WriteLine($"{_operation}: retrying in {Math.Ceiling(delay.TotalSeconds)} s.");
            }
        }

        public static readonly string[] Options = { "change-speed", "info", "verbose", "translate-retries", "translate-retry-delay", "ocr-retries", "ocr-retry-delay", "translate-engine", "translate-url", "translate-model", "translate-api-key", "translate-keep-line-breaks", "translate-batch-size", "translate-history", "translate-following", "translate-max-context-characters", "translate-whole-subtitle-context", "translate-synopsis", "translate-glossary", "translate-formality", "translate-request-json", "translate-context-size", "json", "help-json", "help", "output-folder", "output-filename", "output-filename-append", "overwrite", "encoding", "remove-unicode-control-chars", "fps", "translate", "translate-from", "translate-to", "translate-prompt", "api-url", "ollama-url", "api-key", "model", "ocr-engine", "ocr-language", "ocr-variant", "ocr-mode", "ocr-prompt", "ocr-db", "dictionary-folder", "fix-common-ocr-errors", "ocr-auto-detect-assa-alignment", "no-vobsub-isolate-colors", "forced-cues", "track-number", "nocr-optimize", "resolution", "full-frame", "override-position", "right-to-left", "box-type", "box-padding", "background-color", "alignment", "content-alignment", "pixel-aspect", "layout-resolution", "use-assa-styles", "settings", "merge-continuation-lines", "burn-in-video", "burn-in-ffmpeg-args", "burn-in-effects", "assa-style-file", "legacy" };
        private static readonly string[] ImageFormats = { "imsc-image", "bdn-image", "bdn-8bit", "dvd-sup", "dcinema-mxf-image", "dcinema-png", "sup", "vobsub" };
        private static readonly string[] BitmapExtensions = { ".sup", ".sub", ".png", ".jpg", ".bmp" };

        private static bool RequiresUpstream(string[] args)
        {
            if (args.Length == 0 || args.Any(a => a.Equals("--legacy", StringComparison.OrdinalIgnoreCase))) return false;
            switch (args[0].ToLowerInvariant())
            {
                case "--upstream":
                case "--version":
                case "-v" when args.Length == 1:
                case "--optimize-nocr":
                case "/optimize-nocr":
                case "formats":
                case "--formats":
                case "info" when !File.Exists(args[0]):
                case "lint":
                case "optimize-nocr":
                case "dump-settings":
                case "default-settings":
                    return true;
                case "improve-time-codes":
                    return false;
            }

            if (args[0].TrimStart('-', '/').StartsWith("list-", StringComparison.OrdinalIgnoreCase)) return true;
            foreach (var arg in args)
            {
                if (arg == "-f" || arg == "-q" || arg == "-v" || arg == "-h") return true;
                if (!arg.StartsWith("--", StringComparison.Ordinal)) continue;
                var end = arg.IndexOfAny(new[] { ':', '=' });
                var name = (end < 0 ? arg.Substring(2) : arg.Substring(2, end - 2)).Replace("-", "");
                if (!Options.Any(option => option.Replace("-", "").Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        // .NET Framework has no ProcessStartInfo.ArgumentList. Double backslashes only
        // before a quote or the end of the argument according to Windows argv rules.
        private static string QuoteWindowsArgument(string arg)
        {
            var result = new StringBuilder("\"");
            int slashes = 0;
            foreach (char ch in arg)
            {
                if (ch == '\\')
                {
                    slashes++;
                    continue;
                }

                result.Append('\\', ch == '"' ? 2 * slashes + 1 : slashes).Append(ch);
                slashes = 0;
            }

            return result.Append('\\', 2 * slashes).Append('"').ToString();
        }

        [STAThread] public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Console.InputEncoding = new UTF8Encoding(false);
            using (var cancel = new CancellationTokenSource())
            {
                ConsoleCancelEventHandler stop = (sender, e) => { e.Cancel = true; cancel.Cancel(); };
                Console.CancelKeyPress += stop;
                try
                {
                    if (RequiresUpstream(args))
                    {
                        var engine = Path.Combine(AppContext.BaseDirectory, "seconv55.exe");
                        if (!File.Exists(engine)) throw new FileNotFoundException("Missing seconv55.exe. Install the complete Classic CLI package.");
                        var skip = args[0].Equals("--upstream", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                        var start = new System.Diagnostics.ProcessStartInfo(engine, string.Join(" ", args.Skip(skip).Select(QuoteWindowsArgument)))
                        {
                            UseShellExecute = false
                        };
                        using (var child = System.Diagnostics.Process.Start(start))
                        {
                            child.WaitForExit();
                            return child.ExitCode;
                        }
                    }

                    return Run(args, cancel.Token).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled."); return 130; }
                catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
                finally { Console.CancelKeyPress -= stop; }
            }
        }
        public static async Task<int> Run(string[] args, CancellationToken token)
        {
            if (args.Length != 0 && args[0].Equals("improve-time-codes", StringComparison.OrdinalIgnoreCase))
            {
                return await ImproveTimeCodes.RunAsync(args.Skip(1).ToArray(), token).ConfigureAwait(false);
            }

            var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var positional = new List<string>();
            var booleanOptions = new[] { "fix-common-ocr-errors", "json", "help-json", "help", "info", "verbose", "overwrite", "full-frame", "ocr-auto-detect-assa-alignment", "no-vobsub-isolate-colors", "merge-continuation-lines", "remove-unicode-control-chars", "legacy", "translate-whole-subtitle-context", "translate-keep-line-breaks", "right-to-left", "use-assa-styles" };
            for (int i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (!arg.StartsWith("--", StringComparison.Ordinal)) { positional.Add(arg); continue; }
                int colon = arg.IndexOfAny(new[] { ':', '=' });
                string key = colon < 0 ? arg.Substring(2) : arg.Substring(2, colon - 2);
                var canonical = Options.FirstOrDefault(option => option.Replace("-", "").Equals(key.Replace("-", ""), StringComparison.OrdinalIgnoreCase));
                if (canonical != null) key = canonical;
                if (!Options.Contains(key, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("Unknown option --" + key);
                if (colon >= 0)
                {
                    flags[key] = arg.Substring(colon + 1);
                }
                else if (booleanOptions.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    flags[key] = i + 1 < args.Length && bool.TryParse(args[i + 1], out _) ? args[++i] : "true";
                }
                else
                {
                    flags[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "true";
                }
            }
            string Get(string key, string fallback = null) => flags.TryGetValue(key, out var value) ? value : fallback;
            var forcedCues = Get("forced-cues", "all").Trim().ToLowerInvariant() switch
            {
                "" or "all" or "full" => ForcedCuesMode.All,
                "only" or "forced" or "forced-only" => ForcedCuesMode.Only,
                "both" => ForcedCuesMode.Both,
                _ => throw new ArgumentException("--forced-cues accepts all, only or both."),
            };
            int? imageTrackNumber = null;
            if (flags.TryGetValue("track-number", out var trackNumber))
            {
                if (!int.TryParse(trackNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
                {
                    throw new ArgumentException("--track-number expects a positive Matroska track number.");
                }

                imageTrackNumber = number;
            }

            foreach (var option in booleanOptions)
                if (flags.TryGetValue(option, out var enabled) && !bool.TryParse(enabled, out _)) throw new ArgumentException("--" + option + " accepts true or false.");
            if (flags.TryGetValue("translate-engine", out var translateEngine))
            {
                if (flags.TryGetValue("translate", out var translatedTo) && translatedTo != "true" && !flags.ContainsKey("translate-to")) flags["translate-to"] = translatedTo;
                flags["translate"] = translateEngine;
            }
            foreach (var pair in new[] { new[] { "translate-api-key", "api-key" }, new[] { "translate-url", "api-url" }, new[] { "translate-model", "model" } })
                if (flags.ContainsKey(pair[0]) && flags.ContainsKey(pair[1]) && Get(pair[0]) != Get(pair[1])) throw new ArgumentException("Conflicting --" + pair[0] + " and --" + pair[1] + ".");
            JObject settingsDocument = null;
            if (flags.TryGetValue("settings", out var settingsFile)) settingsDocument = JObject.Parse(File.ReadAllText(settingsFile));

            if (flags.TryGetValue("ollama-url", out var ollamaUrl))
            {
                if (flags.ContainsKey("api-url")) throw new ArgumentException("Use either --ollama-url or --api-url.");
                flags["api-url"] = ClassicAiClient.ChatUrl(ollamaUrl);
            }
            bool Has(string key) => flags.ContainsKey(key) && !Get(key).Equals("false", StringComparison.OrdinalIgnoreCase);
            Nikse.SubtitleEdit.Core.Common.TextLengthCalculator.CalcFactory.SetIgnoreTagsPattern(ClassicEditorPreferences.Load().IgnoreCustomTagsPattern);
            ClassicFormatRegistry.Register();
            if (args.Length == 0 || Has("help") || Has("help-json"))
            {
                if (Has("help-json")) Console.WriteLine(JsonConvert.SerializeObject(new { tool = "seconv-classic", upstream = new { tag = "v5.5.0", help = "seconv --upstream --help-json", executable = "seconv55.exe" }, commands = new[] { new { name = "improve-time-codes", json = true, usage = ImproveTimeCodes.Usage } }, options = Options, translationEngines = ClassicNewTranslator.Ids.Concat(new[] { "openai-compatible", "openai-compatible-advanced", "llamacpp", "llamacpp-advanced", "ollama", "lmstudio", "libretranslate", "nllb-serve", "nllb-api", "deepl" }).Distinct(), booleanValues = booleanOptions.ToDictionary(option => option, option => new[] { "true", "false" }), settings = new { translation = "ClassicTranslationSettings object", image = "ClassicImageOptions object", precedence = "saved settings < --settings < explicit command options" }, formats = SubtitleFormat.AllSubtitleFormats.Select(f => f.Name).Concat(ImageFormats.Concat(new[] { "bluray-sup" })) }));
                else Console.WriteLine(ImproveTimeCodes.Usage + "\nseconv <file-or-pattern> <format> [--output-folder:path] [--json]\nOptions use --name:value. --translate:compatible --translate-to:ru,en --translate-prompt:text; --translate-engine:openai-compatible-advanced --translate-url:http://localhost:8000/v1 --translate-to:ru (numbered batches, history, synopsis and glossary; --translate-following:N, --translate-max-context-characters:N, --translate-whole-subtitle-context; model/key optional); completion prompt placeholders: {0}=source language, {1}=target language, {2}=text, {3}=source language code, {4}=target language code; --ocr-engine:tesseract|nocr|compatible|crispembed|mistral|lens|paddle|ollama|llama|llamacpp|lmstudio; --forced-cues:all|only|both for image-to-text OCR; --translate-retries:N --translate-retry-delay:seconds; --ocr-retries:N --ocr-retry-delay:seconds for llama.cpp/Ollama; --track-number:N for Matroska image tracks; --nocr-optimize:db; --dictionary-folder:path; --fix-common-ocr-errors; --remove-unicode-control-chars; image formats include sup and vobsub; --help-json");
                return 0;
            }
            int ReadRetryOption(string key, int fallback, int maximum)
            {
                if (!flags.TryGetValue(key, out var value)) return fallback;
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed > maximum)
                    throw new ArgumentException($"--{key} must be between 0 and {maximum}.");
                return parsed;
            }

            var translationOptions = Configuration.Settings.Tools;
            var translateRetries = ReadRetryOption("translate-retries", translationOptions.AutoTranslateRetryCount, 100);
            var translateRetryDelay = ReadRetryOption("translate-retry-delay", translationOptions.AutoTranslateRetryDelaySeconds, 3600);
            var ocrEngine = Get("ocr-engine", "").ToLowerInvariant();
            var serverOcr = ocrEngine == "llama" || ocrEngine == "llamacpp" || ocrEngine == "ollama";
            if ((flags.ContainsKey("ocr-retries") || flags.ContainsKey("ocr-retry-delay")) && !serverOcr)
                throw new ArgumentException("--ocr-retries/--ocr-retry-delay require llama.cpp or Ollama OCR.");
            if ((flags.ContainsKey("translate-retries") || flags.ContainsKey("translate-retry-delay")) && !Has("translate"))
                throw new ArgumentException("--translate-retries/--translate-retry-delay require translation.");
            var ocrRetries = ReadRetryOption("ocr-retries", serverOcr ? 3 : 5, 100);
            var ocrRetryDelay = ReadRetryOption("ocr-retry-delay", serverOcr ? 10 : 60, 3600);

            if (Has("legacy"))
            {
                // Legacy SE4 operations stay available, rather than being silently dropped.
                var method = typeof(Nikse.SubtitleEdit.Logic.CommandLineConvert.CommandLineConverter).GetMethod("Convert", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                return (int)method.Invoke(null, new object[] { new[] { "seconv", "/convert" }.Concat(positional).ToArray() });
            }
            var speed = 100.0;
            if (Has("change-speed") && (!double.TryParse(Get("change-speed"), NumberStyles.Float, CultureInfo.InvariantCulture, out speed) ||
                !(speed > 0) || double.IsInfinity(speed) || double.IsInfinity(100.0 / speed)))
            {
                throw new ArgumentException("--change-speed must be a positive finite percentage.");
            }

            if (Has("fps")) Configuration.Settings.General.CurrentFrameRate = double.Parse(Get("fps"), CultureInfo.InvariantCulture);
            if (Has("nocr-optimize"))
            {
                var file = Path.GetFullPath(Get("nocr-optimize")); var db = new NOcrDb(file); var stage = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try { var candidate = new NOcrDb(db, stage); var report = await Task.Run(() => NOcrDbOptimizer.Optimize(candidate, new NOcrDbOptimizerSettings(), () => token.IsCancellationRequested), token); token.ThrowIfCancellationRequested(); candidate.Save(); File.Copy(file, NOcrDbOptimizer.GetFreeBackupFileName(file)); File.Replace(stage, file, null); Console.WriteLine(JsonConvert.SerializeObject(new { file, optimized = report != null })); return 0; }
                finally { if (File.Exists(stage)) File.Delete(stage); }
            }
            if (positional.Count != (Has("info") ? 1 : 2)) throw new ArgumentException(Has("info") ? "Specify an input file/pattern for --info." : "Specify an input file/pattern and output format.");
            var input = positional[0]; var targetName = Has("info") ? null : positional[1];
            var inputs = input.IndexOfAny(new[] { '*', '?' }) < 0 ? new[] { Path.GetFullPath(input) } : Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(input)), Path.GetFileName(input));
            if (inputs.Length == 0) throw new FileNotFoundException("No input files matched.");
            if (Has("output-filename") && inputs.Length != 1) throw new ArgumentException("--output-filename requires one input.");
            var burnEffects=ClassicBurnInRunner.ParseEffects(Get("burn-in-effects"));
            var results = new List<object>();
            var warnings = new List<string>();
            var translationOutputs = Has("translate") ? new BatchOutputNames(inputs) : null;
            var inputPaths = translationOutputs == null ? null : new HashSet<string>(inputs.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            int failures = 0;
            void Warn(string message)
            {
                warnings.Add(message);
                if (!Has("json")) Console.Error.WriteLine(message);
            }
            foreach (var file in inputs)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    List<(Subtitle Subtitle, bool ImageSource, string TrackSuffix)> sources;
                    using (Nikse.SubtitleEdit.Core.Http.ClassicHttpRetry.Configure(ocrRetries, ocrRetryDelay, new RetryNotice("OCR")))
                    {
                        sources = await ReadSources(file, flags, imageTrackNumber, token);
                    }
                    if (sources.Count > 1 && Has("output-filename"))
                    {
                        throw new ArgumentException("Use --output-folder or select one image track with --track-number.");
                    }

                    foreach (var (sourceSubtitle, imageSource, trackSuffix) in sources)
                    {
                        var subtitle = sourceSubtitle;
                        if (Has("info"))
                        {
                            var detectedLanguage = LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle, detectChineseScript: true);
                            results.Add(new { input = file, cues = subtitle.Paragraphs.Count, language = detectedLanguage, success = true });
                            if (!Has("json")) Console.WriteLine(file + ": " + subtitle.Paragraphs.Count + " cues; language=" + detectedLanguage);
                            continue;
                        }
                        if (Math.Abs(speed - 100.0) > 0.0001)
                        {
                            var factor = 100.0 / speed;
                            foreach (var cue in subtitle.Paragraphs) cue.ScaleTimes(factor);
                        }

                        if (Has("fix-common-ocr-errors"))
                        {
                            var folder = Get("dictionary-folder") ?? SeConv.Core.BundledDictionaries.GetFolder();
                            var code = Get("ocr-language", "eng").ToLowerInvariant().Split('-', '_')[0];
                            if (code.Length == 2) code = Iso639Dash2LanguageCode.GetThreeLetterCodeFromTwoLetterCode(code);
                            if (code?.Length != 3 || !code.All(char.IsLetter)) throw new ArgumentException("Expected an ISO language for OCR corrections.");
                            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
                            SpellCheckConfig.DictionariesFolder = () => folder;
                            var checker = new SpellChecker();
                            var dictionary = checker.GetDictionaryLanguages(folder).FirstOrDefault(d => d.GetThreeLetterCode() == code)
                                ?? new SpellCheckDictionaryDisplay();
                            IOcrFixEngine corrector = new Nikse.SubtitleEdit.UiLogic.Ocr.FixEngine.OcrFixEngine(checker);
                            corrector.Initialize(subtitle, code, dictionary);
                            for (var i = 0; i < subtitle.Paragraphs.Count; i++)
                            {
                                var line = subtitle.Paragraphs[i];
                                line.Text = corrector.FixOcrErrors(i, line.Text, true).GetText();
                            }
                            corrector.Unload();
                        }
                        if (Has("remove-unicode-control-chars"))
                            foreach (var cue in subtitle.Paragraphs) cue.Text = Utilities.RemoveUnicodeControlChars(cue.Text);

                        if (Has("merge-continuation-lines"))
                        {
                            var settings = ClassicTextToolSettings.Load(); var lang = LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle);
                            var selected = new HashSet<int>(ClassicTextTools.DetectMerges(subtitle, lang, settings.MaxGap, settings.MaxCharacters)
                                .Select(c => c.Index).Where(i => !imageSource || forcedCues == ForcedCuesMode.All ||
                                    subtitle.Paragraphs[i].Forced == subtitle.Paragraphs[i + 1].Forced));
                            subtitle = ClassicTextTools.Merge(subtitle, selected, lang);
                        }
                        var languages = Get("translate-to", "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                        if (!Has("translate")) languages = new[] { "" };
                        if (languages.Length > 1 && Has("output-filename")) throw new ArgumentException("Use --output-folder for multiple translation targets; each target needs its own filename.");
                        if (languages.Length == 0) throw new ArgumentException("--translate-to is required with --translate.");
                        foreach (var language in languages)
                        {
                            var format = SubtitleFormat.AllSubtitleFormats.Concat(ClassicFormatRegistry.Other()).FirstOrDefault(f => string.Equals(f.Name.Replace(" ", ""), targetName.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) || string.Equals(f.Extension.TrimStart('.'), targetName, StringComparison.OrdinalIgnoreCase));
                            int image = Array.IndexOf(ImageFormats, targetName.Equals("bluray-sup", StringComparison.OrdinalIgnoreCase) ? "sup" : targetName.ToLowerInvariant());
                            if (format == null && image < 0) throw new ArgumentException("Unknown output format: " + targetName);
                            var effectiveMode = imageSource && image < 0 && format.IsTextBased ? forcedCues : ForcedCuesMode.All;
                            if (forcedCues != ForcedCuesMode.All && effectiveMode == ForcedCuesMode.All)
                            {
                                Warn(Path.GetFileName(file) + ": --forced-cues is for image subtitles exported to text.");
                            }

                            var working = effectiveMode == ForcedCuesMode.Only
                                ? ForcedCuesOutput.CreateForcedSubtitle(subtitle) : new Subtitle(subtitle, false);
                            if (working == null)
                            {
                                Warn(Path.GetFileName(file) + trackSuffix + ": no embedded forced cues detected. The forced-only file was skipped.");
                                continue;
                            }

                            using var retryPolicy = Nikse.SubtitleEdit.Core.Http.ClassicHttpRetry.Configure(translateRetries, translateRetryDelay, new RetryNotice("Translation"));
                            var outputLanguage = Has("translate") ? await Translate(working, Get("translate"), Get("translate-from", LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle)), language, flags, settingsDocument, token) : "";
                            var sourceStem = Path.GetFileNameWithoutExtension(file);
                            var suffix = trackSuffix + Get("output-filename-append", "");
                            var stem = sourceStem + suffix;
                            string languageSuffix = null;
                            if (!string.IsNullOrEmpty(outputLanguage))
                            {
                                if (trackSuffix.Length == 0)
                                {
                                    var parsed = SubtitleFileNameLanguage.Parse(sourceStem, includeEnglishNames: true);
                                    languageSuffix = parsed.TranslationSuffix(outputLanguage);
                                    stem = parsed.BaseName + suffix + languageSuffix;
                                }
                                else
                                {
                                    languageSuffix = "." + outputLanguage;
                                    stem += languageSuffix;
                                }
                            }
                            if (stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("Invalid output name.");
                            var folder = Path.GetFullPath(Get("output-folder", Path.GetDirectoryName(file))); Directory.CreateDirectory(folder);
                            var baseOutput = Path.GetFullPath(Get("output-filename", Path.Combine(folder, stem + (image == 6 ? ".sup" : image == 7 ? ".sub" : image >= 0 ? "_images" : format.Extension))));
                            var outputs = new List<(Subtitle Subtitle, string Name)>();
                            outputs.Add((working, effectiveMode == ForcedCuesMode.Only && !Has("output-filename")
                                ? ForcedCuesOutput.AddFileSuffix(baseOutput) : baseOutput));
                            if (effectiveMode == ForcedCuesMode.Both)
                            {
                                var forced = ForcedCuesOutput.CreateForcedSubtitle(working);
                                if (forced == null)
                                {
                                    Warn(Path.GetFileName(file) + trackSuffix + ": no embedded forced cues detected. The forced-only file was skipped.");
                                }
                                else
                                {
                                    outputs.Add((forced, ForcedCuesOutput.AddFileSuffix(baseOutput, true)));
                                }
                            }

                            if (translationOutputs != null && !Has("output-filename"))
                            {
                                for (var i = 0; i < outputs.Count; i++)
                                {
                                    var item = outputs[i];
                                    outputs[i] = (item.Subtitle, translationOutputs.Reserve(item.Name, Has("overwrite"), languageSuffix));
                                }
                            }

                            foreach (var (_, name) in outputs)
                            {
                                ClassicMediaJobs.CheckOutput(file, name);
                                if (inputPaths?.Contains(Path.GetFullPath(name)) == true) throw new IOException("Translation output is an input: " + name);
                                if (!Has("overwrite") && (File.Exists(name) || Directory.Exists(name))) throw new IOException("Output exists: " + name);
                            }

                            foreach (var (outputSubtitle, output) in outputs)
                            {
                                if(Has("burn-in-video") || burnEffects.Count>0)
                                {
                                    if(!(format is AdvancedSubStationAlpha))throw new ArgumentException("Burn-in video/effects require the ass output format.");
                                    if(Has("burn-in-video"))
                                    {
                                        var video=Get("burn-in-video");if(!File.Exists(video))throw new FileNotFoundException("Burn-in video not found.",video);
                                        ClassicBurnInRunner.EnsureOutputWritable(output,video,Has("overwrite"));
                                        if(ClassicBurnInRunner.FindFfmpeg()==null)throw new FileNotFoundException("FFmpeg is required for burn-in.");
                                    }
                                }
                                if(format is AdvancedSubStationAlpha)
                                {
                                    if(Has("assa-style-file"))outputSubtitle.Header=File.ReadAllText(Get("assa-style-file"));
                                    if(Has("burn-in-video") && !Has("resolution"))
                                    {
                                        Configuration.Settings.General.FFmpegLocation=ClassicBurnInRunner.FindFfmpeg();
                                        var info=await ClassicMediaJobs.Probe(Get("burn-in-video"),token);
                                        if(info.Width<=0 || info.Height<=0)throw new InvalidDataException("Could not determine the burn-in video size; pass --resolution:WxH.");
                                        flags["resolution"]=info.Width+"x"+info.Height;
                                    }
                                    if(Has("resolution"))
                                    {
                                        var dimensions=Get("resolution").Split('x');
                                        if(dimensions.Length!=2 || !int.TryParse(dimensions[0],out var w) || !int.TryParse(dimensions[1],out var h) || w<=0 || h<=0)throw new ArgumentException("Invalid resolution; use WxH.");
                                        if(string.IsNullOrEmpty(outputSubtitle.Header))
                                        {
                                            var generated=new AdvancedSubStationAlpha().ToText(new Subtitle(),"Subtitle Edit");
                                            outputSubtitle.Header=generated.Substring(0,generated.IndexOf("[Events]",StringComparison.Ordinal)+"[Events]".Length);
                                        }
                                        outputSubtitle.Header=AdvancedSubStationAlpha.AddTagToHeader("PlayResX","PlayResX: "+w,"[Script Info]",outputSubtitle.Header);
                                        outputSubtitle.Header=AdvancedSubStationAlpha.AddTagToHeader("PlayResY","PlayResY: "+h,"[Script Info]",outputSubtitle.Header);
                                    }
                                    if (Has("layout-resolution"))
                                    {
                                        var dimensions = Get("layout-resolution").ToLowerInvariant().Split('x');
                                        if (dimensions.Length != 2 || !int.TryParse(dimensions[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var layoutWidth) ||
                                            !int.TryParse(dimensions[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var layoutHeight) || layoutWidth <= 0 || layoutHeight <= 0)
                                            throw new ArgumentException("Invalid layout resolution; use positive WxH.");
                                        if (string.IsNullOrEmpty(outputSubtitle.Header))
                                        {
                                            var generated = new AdvancedSubStationAlpha().ToText(new Subtitle(), "Subtitle Edit");
                                            outputSubtitle.Header = generated.Substring(0, generated.IndexOf("[Events]", StringComparison.Ordinal) + "[Events]".Length);
                                        }
                                        outputSubtitle.Header = AdvancedSubStationAlpha.SetLayoutResolution(outputSubtitle.Header, layoutWidth, layoutHeight);
                                    }
                                    ClassicBurnInRunner.ApplyEffects(outputSubtitle,burnEffects);
                                }
                                if (image >= 0)
                                {
                                    var settings = settingsDocument == null ? new ClassicImageOptions() : (settingsDocument["image"] ?? settingsDocument["Image"] ?? settingsDocument).ToObject<ClassicImageOptions>();
                                    if (Has("resolution")) { var dimensions = Get("resolution").Split('x'); settings.Width = int.Parse(dimensions[0]); settings.Height = int.Parse(dimensions[1]); }
                                    if ((image == 3 || image == 7) && !Has("resolution")) { settings.Width = 720; settings.Height = 576; settings.FrameRate = 25; }
                                    if (flags.ContainsKey("full-frame")) settings.FullFrame = Has("full-frame");
                                    if (flags.ContainsKey("right-to-left")) settings.IsRightToLeft = Has("right-to-left");
                                    if (flags.ContainsKey("use-assa-styles")) settings.UseAssStyles = Has("use-assa-styles");
                                    if (Has("pixel-aspect")) settings.PixelAspect = Get("pixel-aspect");
                                    if (Has("background-color")) { settings.BoxColor = Get("background-color"); if (!Has("box-type")) settings.BoxType = ExportBoxType.OneBox; }
                                    if (Has("box-type"))
                                    {
                                        if (!Enum.TryParse(Get("box-type").Replace("-", "").Replace("_", ""), true, out ExportBoxType value) || !Enum.IsDefined(typeof(ExportBoxType), value)) throw new ArgumentException("Invalid box type; use none, one-box or box-per-line.");
                                        settings.BoxType = value;
                                    }
                                    if (Has("alignment"))
                                    {
                                        if (!Enum.TryParse(Get("alignment").Replace("-", "").Replace("_", ""), true, out ExportAlignment value) || !Enum.IsDefined(typeof(ExportAlignment), value)) throw new ArgumentException("Invalid image alignment.");
                                        settings.Alignment = value;
                                    }
                                    if (Has("content-alignment"))
                                    {
                                        if (!Enum.TryParse(Get("content-alignment").Replace("-", "").Replace("_", ""), true, out ExportContentAlignment value) || !Enum.IsDefined(typeof(ExportContentAlignment), value)) throw new ArgumentException("Invalid content alignment.");
                                        settings.ContentAlignment = value;
                                    }
                                    if (Has("box-padding"))
                                    {
                                        var parts = Get("box-padding").Split(',');
                                        if (parts.Length != 1 && parts.Length != 4) throw new ArgumentException("Use one box padding value or left,right,top,bottom.");
                                        var padding = new int[parts.Length];
                                        for (var index = 0; index < parts.Length; index++) if (!int.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out padding[index]) || padding[index] < 0 || padding[index] > 1000) throw new ArgumentException("Box padding must be between 0 and 1000.");
                                        settings.BoxPaddingLeft = padding[0]; settings.BoxPaddingRight = padding[parts.Length == 1 ? 0 : 1];
                                        settings.BoxPaddingTop = padding[parts.Length == 1 ? 0 : 2]; settings.BoxPaddingBottom = padding[parts.Length == 1 ? 0 : 3];
                                    }
                                    if (Has("override-position")) { int position = int.Parse(Get("override-position"), CultureInfo.InvariantCulture); if (position < 1 || position > 9) throw new ArgumentException("Position must be between 1 and 9."); foreach (var p in outputSubtitle.Paragraphs) p.Text = "{\\an" + position + "}" + p.Text; }
                                    if (Has("fps")) settings.FrameRate = Configuration.Settings.General.CurrentFrameRate;
                                    if (image >= 6) ClassicBinaryExport.Export(outputSubtitle, settings, file, output, image == 7, Has("overwrite"), token);
                                    else await ExportImages(outputSubtitle, settings, image, file, output, Has("overwrite"), token);
                                }
                                else
                                {
                                    if (!format.IsTextBased) throw new ArgumentException("Use an explicit image output name or --legacy for this binary format.");
                                    var timeCodeError = ClassicFormatSaveValidation.TimeCodeError(outputSubtitle, format);
                                    if (timeCodeError.Length > 0) throw new InvalidDataException(timeCodeError);
                                    var stage = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
                                    var content = format.ToText(outputSubtitle, Path.GetFileNameWithoutExtension(output));
                                    var encoding = Has("encoding") ? Encoding.GetEncoding(Get("encoding")) : new UTF8Encoding(false);
                                    using var staging = new ClassicCliStaging(stage);
                                    using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.Delete))
                                    using (var writer = new StreamWriter(stream, encoding))
                                    {
                                        writer.Write(content);
                                    }

                                    token.ThrowIfCancellationRequested();
                                    ClassicMediaJobs.Commit(stage, output);
                                }
                                if(Has("burn-in-video"))await ClassicBurnInRunner.RunAsync(output,Get("burn-in-video"),Get("burn-in-ffmpeg-args"),Has("overwrite"),token);
                                results.Add(new { input = file, output, cues = outputSubtitle.Paragraphs.Count, language, success = true });
                                if (!Has("json")) Console.WriteLine(output);
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { failures++; results.Add(new { input = file, success = false, error = ex.Message }); if (!Has("json")) Console.Error.WriteLine(file + ": " + ex.Message); }
            }
            if (Has("json")) Console.WriteLine(JsonConvert.SerializeObject(new { results, failures, warnings })); return failures == 0 ? 0 : 1;
        }
        private static async Task ExportImages(Subtitle subtitle, ClassicImageOptions options, int format, string input, string output, bool overwrite, CancellationToken token)
        {
            if (!Directory.Exists(output)) { await ClassicImageJob.Export(subtitle, options, format, output, token, null); return; }
            if (!overwrite) throw new IOException("Output folder exists.");
            if (Path.GetFullPath(input).StartsWith(output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("An image export cannot replace a folder containing its input.");
            // Replace only a recognizable previous image export, never an arbitrary directory.
            if (!File.Exists(Path.Combine(output, "subtitles.ttml")) && !File.Exists(Path.Combine(output, "subtitles.sup")) && !File.Exists(Path.Combine(output, "index.xml")) && !File.Exists(Path.Combine(output, "subtitles.mxf"))) throw new IOException("The output folder is not a recognized image export. Choose a new folder.");
            var stage = output + ".seconv-" + Guid.NewGuid().ToString("N"); var backup = output + ".backup-" + Guid.NewGuid().ToString("N");
            try
            {
                await ClassicImageJob.Export(subtitle, options, format, stage, token, null); token.ThrowIfCancellationRequested();
                Directory.Move(output, backup);
                try { Directory.Move(stage, output); } catch { Directory.Move(backup, output); throw; }
                Directory.Delete(backup, true);
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }
        private static async Task<string> Translate(Subtitle subtitle, string engine, string source, string target, Dictionary<string,string> flags, JObject settingsDocument, CancellationToken token)
        {
            string Get(string k, string fallback = null) => flags.TryGetValue(k, out var v) ? v : fallback;
            engine = ClassicTranslationCli.NormalizeEngine(engine, !flags.ContainsKey("translate-engine"));
            if (engine.Equals("deepl", StringComparison.OrdinalIgnoreCase))
            {
                if (flags.ContainsKey("translate-api-key") || flags.ContainsKey("api-key")) Configuration.Settings.Tools.AutoTranslateDeepLApiKey = Get("translate-api-key", Get("api-key"));
                using (var deepl = new DeepLTranslate())
                {
                    var language = ClassicTranslationCli.ResolveTargetLanguage(deepl.GetSupportedTargetLanguages(), target);
                    deepl.Initialize();
                    await TranslateCues(deepl, source, language.EngineCode, subtitle, token);
                    return language.OutputCode;
                }
            }
            if (engine == "ollama" || engine == "lmstudio")
            {
                var advancedOptions = new[] { "translate-batch-size", "translate-history", "translate-following", "translate-max-context-characters", "translate-whole-subtitle-context", "translate-synopsis", "translate-glossary", "translate-formality", "translate-request-json", "translate-context-size" };
                if (advancedOptions.Any(flags.ContainsKey)) throw new ArgumentException("Use " + engine + "-advanced for advanced translation options.");
                var settings = ClassicTranslationCli.Settings(engine, flags, settingsDocument);
                Action<string> promptLog = flags.TryGetValue("verbose", out var verbose) && bool.Parse(verbose) ? (Action<string>)Console.Error.WriteLine : null;
                IAutoTranslator regular;
                if (engine == "ollama")
                {
                    Configuration.Settings.Tools.OllamaApiUrl = settings.Api.Url; Configuration.Settings.Tools.OllamaApiKey = settings.Api.ApiKey;
                    Configuration.Settings.Tools.OllamaModel = settings.Api.Model; Configuration.Settings.Tools.OllamaPrompt = settings.Prompt;
                    regular = new OllamaTranslate { PromptLog = promptLog };
                }
                else
                {
                    Configuration.Settings.Tools.LmStudioApiUrl = settings.Api.Url; Configuration.Settings.Tools.LmStudioApiKey = settings.Api.ApiKey;
                    Configuration.Settings.Tools.LmStudioModel = settings.Api.Model; Configuration.Settings.Tools.LmStudioPrompt = settings.Prompt;
                    regular = new LmStudioTranslate { PromptLog = promptLog };
                }
                using ((IDisposable)regular)
                {
                    var language = ClassicTranslationCli.ResolveTargetLanguage(regular.GetSupportedTargetLanguages(), target);
                    regular.Initialize();
                    foreach (var cue in subtitle.Paragraphs)
                    {
                        token.ThrowIfCancellationRequested();
                        if (Nikse.SubtitleEdit.Core.Translate.TranslationMusic.IsKeptUntranslated(cue.Text)) continue;
                        var wrapped = StrippedLine.StripForTranslation(cue.Text);
                        if (wrapped.Text.Length == 0) continue;
                        var text = await regular.Translate(wrapped.Text, source, language.EngineCode, token);
                        if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("Translation returned an empty cue.");
                        cue.Text = wrapped.Restore(text);
                        if (!settings.KeepLineBreaks) cue.Text = Utilities.AutoBreakLine(cue.Text);
                    }
                    return language.OutputCode;
                }
            }
            if (engine == "libretranslate" || engine == "nllb-serve" || engine == "nllb-api")
            {
                var apiUrl = Get("translate-url", Get("api-url")); var apiKey = Get("translate-api-key", Get("api-key"));
                if (engine != "libretranslate" && !string.IsNullOrEmpty(apiKey)) throw new ArgumentException("This NLLB engine does not support --translate-api-key.");
                IAutoTranslator legacy;
                if (engine == "libretranslate") { if (apiUrl != null) Configuration.Settings.Tools.AutoTranslateLibreUrl = apiUrl; if (apiKey != null) Configuration.Settings.Tools.AutoTranslateLibreApiKey = apiKey; legacy = new LibreTranslate(); }
                else if (engine == "nllb-serve") { if (apiUrl != null) Configuration.Settings.Tools.AutoTranslateNllbServeUrl = apiUrl; legacy = new NoLanguageLeftBehindServe(); }
                else { if (apiUrl != null) Configuration.Settings.Tools.AutoTranslateNllbApiUrl = apiUrl; legacy = new NoLanguageLeftBehindApi(); }
                using ((IDisposable)legacy)
                {
                    legacy.Initialize();
                    var languages = legacy.GetSupportedSourceLanguages();
                    var sourceCode = languages.FirstOrDefault(l => l.Code == source || l.TwoLetterIsoLanguageName == source)?.Code ?? source;
                    var language = ClassicTranslationCli.ResolveTargetLanguage(legacy.GetSupportedTargetLanguages(), target);
                    await TranslateCues(legacy, sourceCode, language.EngineCode, subtitle, token);
                    return language.OutputCode;
                }
            }
            if (!ClassicNewTranslator.Ids.Contains(engine)) throw new ArgumentException("Unsupported translation engine: " + engine);
            using (var translator = new ClassicNewTranslator(engine))
            {
                var settings = ClassicTranslationCli.Settings(engine, flags, settingsDocument);
                if (flags.TryGetValue("verbose", out var verbose) && bool.Parse(verbose)) translator.PromptLog = Console.Error.WriteLine;
                translator.Initialize(settings);
                var language = ClassicTranslationCli.ResolveTargetLanguage(translator.GetSupportedTargetLanguages(), target);
                if (translator.IsAdvanced)
                {
                    var original = new Subtitle(subtitle, false);
                    for (int offset = 0; offset < original.Paragraphs.Count;)
                    {
                        var count = TranslationBatchBoundary.ChooseCount(original.Paragraphs, offset, translator.AdvancedBatchSize);
                        var translated = await translator.TranslateDocumentBatchAsync(original, subtitle, Enumerable.Range(offset, count).ToArray(),
                            source, language.EngineCode, token);
                        for (var i = 0; i < count; i++) subtitle.Paragraphs[offset + i].Text = translated[i];
                        offset += count;
                    }
                    return language.OutputCode;
                }
                await TranslateCues(translator, source, language.EngineCode, subtitle, token);
                return language.OutputCode;
            }
        }

        private static async Task TranslateCues(IAutoTranslator translator, string source, string target, Subtitle subtitle, CancellationToken token)
        {
            foreach (var cue in subtitle.Paragraphs)
            {
                token.ThrowIfCancellationRequested();
                if (TranslationMusic.IsKeptUntranslated(cue.Text)) continue;
                var wrapped = StrippedLine.StripForTranslation(cue.Text);
                var input = wrapped.HasSpeakerLabel ? wrapped.Text : cue.Text;
                if (wrapped.HasSpeakerLabel && string.IsNullOrWhiteSpace(input)) continue;
                var translated = await translator.Translate(input, source, target, token);
                if (string.IsNullOrWhiteSpace(translated)) throw new InvalidDataException("Translation returned an empty cue.");
                cue.Text = wrapped.HasSpeakerLabel ? wrapped.Restore(translated) : translated;
            }
        }
        private static async Task<List<(Subtitle Subtitle, bool ImageSource, string TrackSuffix)>> ReadSources(
            string file, Dictionary<string, string> flags, int? trackNumber, CancellationToken token)
        {
            if (!File.Exists(file)) throw new FileNotFoundException("Input not found", file);
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext == ".idx")
            {
                file = Path.ChangeExtension(file, ".sub");
                ext = ".sub";
            }

            var sources = new List<(Subtitle, bool, string)>();
            if (ext is ".mkv" or ".mks")
            {
                using var container = new MatroskaFile(file);
                var tracks = container.GetTracks(true).Where(track =>
                    (track.ContentEncodingType != 1) && (!trackNumber.HasValue || track.TrackNumber == trackNumber) &&
                    (track.CodecId == "S_HDMV/PGS" || track.CodecId == "S_VOBSUB" ||
                     track.CodecId.StartsWith("S_DVBSUB", StringComparison.Ordinal) ||
                     !flags.ContainsKey("ocr-engine") && (track.CodecId == "S_TEXT/UTF8" || track.CodecId == "S_TEXT/SSA" || track.CodecId == "S_TEXT/ASS"))).ToList();
                container.ReadSubtitleTracks(tracks.Select(track => track.TrackNumber), (_, __) => token.ThrowIfCancellationRequested());
                foreach (var track in tracks)
                {
                    token.ThrowIfCancellationRequested();
                    var trackSuffix = tracks.Count > 1 ? ".track-" + track.TrackNumber.ToString(CultureInfo.InvariantCulture) : string.Empty;
                    if (track.CodecId.StartsWith("S_TEXT/", StringComparison.Ordinal))
                    {
                        var text = new Subtitle();
                        Utilities.LoadMatroskaTextSubtitle(track, container, container.GetSubtitle(track.TrackNumber, null), text);
                        if (text.Paragraphs.Count > 0) sources.Add((text, false, trackSuffix));
                        continue;
                    }
                    List<IBinaryParagraphWithPosition> images;
                    switch (track.CodecId)
                    {
                        case "S_HDMV/PGS":
                            images = BluRaySupParser.ParseBluRaySupFromMatroska(track, container).Cast<IBinaryParagraphWithPosition>().ToList();
                            break;
                        case "S_VOBSUB":
                            var packs = Nikse.SubtitleEdit.Forms.BatchConvert.LoadVobSubFromMatroska(track, container, out var idx);
                            foreach (var pack in packs) pack.Palette = idx.Palette;
                            images = packs.Cast<IBinaryParagraphWithPosition>().ToList();
                            break;
                        default:
                            var timings = new Subtitle();
                            images = Nikse.SubtitleEdit.Forms.BatchConvert.LoadDvbFromMatroska(track, container, ref timings);
                            break;
                    }

                    if (images.Count > 0)
                    {
                        var subtitle = await Read(file, flags, token, images, track.CodecId == "S_VOBSUB");
                        sources.Add((subtitle, true, trackSuffix));
                    }
                }

                if (sources.Count > 0) return sources;
                throw new InvalidDataException(trackNumber.HasValue ? "The selected Matroska subtitle track has no readable cues."
                    : "No supported readable subtitle tracks in the Matroska file.");
            }

            if (ext == ".sub" && File.Exists(Path.ChangeExtension(file, ".idx")))
            {
                var idxFile = Path.ChangeExtension(file, ".idx");
                var index = new Nikse.SubtitleEdit.Core.VobSub.Idx(idxFile);
                var tracks = index.IdxParagraphs.GroupBy(p => p.TrackIndex).ToArray();
                foreach (var track in tracks.Where(t => !trackNumber.HasValue || t.Key + 1 == trackNumber.Value))
                {
                    token.ThrowIfCancellationRequested();
                    var parser = new VobSubParser(true);
                    parser.OpenSubIdx(file, idxFile, track.Key);
                    var images = parser.MergeVobSubPacks().Cast<IBinaryParagraphWithPosition>().ToList();
                    if (images.Count == 0) continue;
                    foreach (var image in images.Cast<VobSubMergedPack>()) image.Palette = parser.IdxPalette;
                    var language = track.First().LanguageCode;
                    var suffix = tracks.Length > 1 ? ".track-" + (track.Key + 1).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    if (language?.Length == 2 && language.All(char.IsLetter))
                        suffix += "." + language.ToLowerInvariant();
                    var trackFlags = flags;
                    if (!flags.ContainsKey("ocr-language") && language?.Length == 2 && language.All(char.IsLetter))
                        trackFlags = new Dictionary<string, string>(flags, flags.Comparer) { ["ocr-language"] = language };
                    sources.Add((await Read(file, trackFlags, token, images, true), true, suffix));
                }

                if (sources.Count > 0) return sources;
                throw new InvalidDataException("No readable VobSub subtitle tracks in the index.");
            }

            if (trackNumber.HasValue) throw new ArgumentException("--track-number is for Matroska or indexed VobSub image subtitles.");
            if (MP4Parser.SupportsExtension(ext))
            {
                var mp4 = new MP4Parser(file);
                var imageOnly = flags.ContainsKey("ocr-engine");
                var tracks = mp4.GetSubtitleTracks().Where(track => track.Mdia.IsVobSubSubtitle ||
                    !imageOnly && (track.Mdia.IsTextSubtitle || track.Mdia.IsClosedCaption)).ToList();
                var webVtt = !imageOnly && mp4.VttcSubtitle?.Paragraphs.Count > 0;
                var count = tracks.Count + (webVtt ? 1 : 0);
                if (webVtt)
                {
                    sources.Add((mp4.VttcSubtitle, false, count > 1 ? ".track-vtt" : string.Empty));
                }
                for (var index = 0; index < tracks.Count; index++)
                {
                    token.ThrowIfCancellationRequested();
                    var track = tracks[index];
                    var trackSuffix = count > 1 ? ".track-" + (index + 1) : string.Empty;
                    if (!track.Mdia.IsVobSubSubtitle)
                    {
                        var text = new Subtitle();
                        text.Paragraphs.AddRange(track.Mdia.Minf.Stbl.GetParagraphs());
                        text.Renumber();
                        if (text.Paragraphs.Count > 0) sources.Add((text, false, trackSuffix));
                        continue;
                    }

                    var images = VobSubOcr.ReadMp4ImageCues(track)
                        .Select(cue => (IBinaryParagraphWithPosition)new DvdImageCue(cue.Picture, cue.Start, cue.End)).ToList();
                    if (images.Count > 0)
                    {
                        var subtitle = await Read(file, flags, token, images, true);
                        sources.Add((subtitle, true, trackSuffix));
                    }
                }

                if (sources.Count > 0) return sources;
                throw new InvalidDataException("No readable subtitle tracks in the MP4-family file.");
            }

            var isDvdSup = ext is ".sup" or ".sub" && FileUtil.IsSpDvdSup(file);
            if (isDvdSup)
            {
                var images = SpHeader.ReadFile(file).Select(cue => (IBinaryParagraphWithPosition)
                    new DvdImageCue(cue.Picture, cue.StartTime, cue.StartTime + cue.Picture.Delay)).ToList();
                if (images.Count == 0) throw new InvalidDataException("No DVD subtitle images were read.");
                sources.Add((await Read(file, flags, token, images, true), true, string.Empty));
                return sources;
            }

            var imageSource = BitmapExtensions.Contains(ext) && (ext != ".sub" || File.Exists(Path.ChangeExtension(file, ".idx")));
            sources.Add((imageSource ? await Read(file, flags, token) :
                Subtitle.Parse(file) ?? throw new InvalidDataException("Unknown subtitle format."), imageSource, string.Empty));
            return sources;
        }

        private sealed class DvdImageCue : IBinaryParagraphWithPosition
        {
            private readonly SubPicture _picture;
            public DvdImageCue(SubPicture picture, TimeSpan start, TimeSpan end)
            {
                _picture = picture;
                StartTimeCode = new TimeCode(start);
                EndTimeCode = new TimeCode(end);
            }

            public bool IsForced => _picture.Forced;
            public TimeCode StartTimeCode { get; }
            public TimeCode EndTimeCode { get; }
            public Size GetScreenSize() => Size.Empty;
            public Position GetPosition() => new Position(_picture.ImageDisplayArea.Left, _picture.ImageDisplayArea.Top);
            public Bitmap GetBitmap() => _picture.GetDvdSupBitmap();
        }

        private static async Task<Subtitle> Read(string file, Dictionary<string,string> flags, CancellationToken token,
            List<IBinaryParagraphWithPosition> embeddedImages = null, bool vobSubTrack = false)
        {
            string Get(string k, string fallback = null) => flags.TryGetValue(k, out var v) ? v : fallback;
            var ext = Path.GetExtension(file).ToLowerInvariant();
            var result = new Subtitle(); string engine = Get("ocr-engine", "tesseract"), language = Get("ocr-language", "eng");
            var isolateVobSubColors = (ext == ".sub" || vobSubTrack) && !string.Equals(Get("no-vobsub-isolate-colors", "false"), "true", StringComparison.OrdinalIgnoreCase);
            var images = embeddedImages ?? new List<IBinaryParagraphWithPosition>();
            if (embeddedImages == null && ext == ".sup") images.AddRange(BluRaySupParser.ParseBluRaySup(file, new StringBuilder()).Cast<IBinaryParagraphWithPosition>());
            else if (embeddedImages == null && ext == ".sub") { var parser = new VobSubParser(true); parser.OpenSubIdx(file, Path.ChangeExtension(file, ".idx")); foreach (var pack in parser.MergeVobSubPacks()) { pack.Palette = parser.IdxPalette; images.Add(pack); } }
            void AddRecognized(string text,int index)
            {
                var source=images.Count>0?images[index]:null;
                if (source != null && source.GetScreenSize() is { Width: > 0, Height: > 0 } size &&
                    string.Equals(Get("ocr-auto-detect-assa-alignment", "false"), "true", StringComparison.OrdinalIgnoreCase))
                {
                    using(var bitmap=source.GetBitmap())using(var memory=new MemoryStream())
                    {
                        bitmap.Save(memory,System.Drawing.Imaging.ImageFormat.Png);using(var image=SkiaSharp.SKBitmap.Decode(memory.ToArray()))
                        {var point=source.GetPosition();text=OcrAssaAlignment.Detect(image,point.Left,point.Top,size.Width,size.Height,text,true).Text;}
                    }
                }
                foreach (var group in OcrAssaAlignment.SplitTextByAlignmentGroups(text))
                {
                    result.Paragraphs.Add(new Paragraph(group, source?.StartTimeCode.TotalMilliseconds ?? 0,
                        source?.EndTimeCode.TotalMilliseconds ?? 2000) { Forced = source?.IsForced == true });
                }
            }
            if (images.Count == 0 && (ext == ".sup" || ext == ".sub"))
            {
                throw new InvalidDataException("No subtitle images were read.");
            }
            if (engine == "paddle")
            {
                string variant = Get("ocr-variant", "cpu");
                if (!File.Exists(ClassicPaddleOcr.Executable(variant))) throw new FileNotFoundException("Install Paddle OCR from Video OCR first, or use --ocr-variant:cuda12 for an existing GPU installation.");
                var job = Path.Combine(Path.GetTempPath(), "seconv-paddle-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(job);
                try
                {
                    var groups = new List<VideoOcrFrameGroup>();
                    for (int i = 0; i < Math.Max(1, images.Count); i++)
                    {
                        var imageFile = Path.Combine(job, "source" + i + ".png");
                        using (var bitmap = images.Count > 0 ? images[i].GetBitmap() : new Bitmap(file))
                        using (var prepared = isolateVobSubColors ? ClassicVobSubOcrPreparation.Prepare(bitmap, false) : null)
                            (prepared ?? bitmap).Save(imageFile, System.Drawing.Imaging.ImageFormat.Png);
                        groups.Add(new VideoOcrFrameGroup { RepresentativeFileName = imageFile });
                    }
                    await ClassicPaddleOcr.RecognizeAsync(groups, job, language, Get("ocr-mode", "server"), variant, 0, token, null);
                    for(int i=0;i<groups.Count;i++)AddRecognized(groups[i].Text,i);
                    result.Renumber(); return result;
                }
                finally { Directory.Delete(job, true); }
            }
            if (engine == "ollama" || engine == "llama" || engine == "llamacpp" || engine == "lmstudio")
            {
                if (!flags.ContainsKey("api-url")) flags["api-url"] = engine == "ollama" ? "http://localhost:11434/v1/chat/completions" : engine == "lmstudio" ? "http://localhost:1234/v1/chat/completions" : "http://localhost:8080/v1/chat/completions";
                engine = "compatible";
            }
            var database = engine == "nocr"
                ? new NOcrDb(Get("ocr-db") ?? throw new ArgumentException("--ocr-db is required for nOCR."))
                : null;
            database?.SetLanguageHint(language);
            var caseFixer = new NOcrCaseFixer();
            var spaces = new NOcrSpaceDetector();
            var abbreviations = database == null ? null : ItalicTextMerger.LoadAbbreviations(Get("dictionary-folder") ?? SeConv.Core.BundledDictionaries.GetFolder(), language);
            async Task<string> Ocr(Bitmap bitmap)
            {
                token.ThrowIfCancellationRequested();
                if (engine == "nocr")
                {
                    var parent = new NikseBitmap(bitmap);
                    parent.MakeBlackAndWhiteForVobSubOcr();
                    var items = ClassicNOcrBitmap.Split(parent, NOcrSpaceDetector.SplitPixelsAreSpace, false, true, 5, true);
                    items = spaces.RemoveFalseSpaces(items, out var pixelsAreSpace);
                    ClassicNOcrBitmap.SetBaselines(items);
                    var matches = new List<NOcrChar>();
                    for (int i = 0; i < items.Count; i++)
                    {
                        var item = items[i];
                        if (item.NikseBitmap == null)
                        {
                            if (item.SpecialCharacter != null)
                                matches.Add(new NOcrChar { Text = item.SpecialCharacter, ImageSplitterItem = item });
                            continue;
                        }
                        var glyph = database.GetMatch(parent, items, item, item.Top, true, 25, lastDitch: true);
                        matches.Add(new NOcrChar
                        {
                            Text = glyph == null ? "*" : caseFixer.FixUppercaseLowercaseIssues(item, glyph),
                            Italic = glyph?.Italic == true, ExpandCount = glyph?.ExpandCount ?? 0, ImageSplitterItem = item
                        });
                        if (glyph?.ExpandCount > 0) i += glyph.ExpandCount - 1;
                    }
                    matches = NOcrSpaceDetector.FixSpacingAfterRecognition(matches, pixelsAreSpace, items);
                    NOcrCaseFixer.FixUppercaseWords(matches);
                    return ItalicTextMerger.MergeWithItalicTags(matches, abbreviations).Trim();
                }
                if (engine == "tesseract")
                {
                    var temp = Path.Combine(Path.GetTempPath(), "seconv-" + Guid.NewGuid().ToString("N") + ".png");
                    try { if (vobSubTrack) { var prepared = new NikseBitmap(bitmap); prepared.MakeBlackAndWhiteForVobSubOcr(); using var normalized = prepared.GetBitmap(); normalized.Save(temp); } else bitmap.Save(temp); var runner = new TesseractRunner(); var text = await Task.Run(() => runner.Run(language, "6", "1", temp), token); token.ThrowIfCancellationRequested(); if (!string.IsNullOrEmpty(runner.LastError)) throw new InvalidOperationException(runner.LastError); return text; } finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                if (!new[] { "compatible", "crispembed", "mistral", "lens" }.Contains(engine)) throw new ArgumentException("Unsupported OCR engine.");
                var settings = ClassicBitmapSettings.Load(engine); if (flags.ContainsKey("api-url")) settings.Api.Url = Get("api-url"); if (flags.ContainsKey("api-key")) settings.Api.ApiKey = Get("api-key");
                using (var ocr = new ClassicBitmapOcr(engine, settings)) return await ocr.Ocr(bitmap, Get("model", settings.Api.Model), language, token, Get("ocr-prompt"));
            }
            if (images.Count > 0) for (var i = 0; i < images.Count; i++)
            {
                using (var bitmap = images[i].GetBitmap())
                using (var prepared = isolateVobSubColors ? ClassicVobSubOcrPreparation.Prepare(bitmap, engine == "nocr") : null)
                    AddRecognized(await Ocr(prepared ?? bitmap), i);
            }
            else if (ext != ".sup" && ext != ".sub") using (var bitmap = new Bitmap(file)) result.Paragraphs.Add(new Paragraph(await Ocr(bitmap), 0, 2000));
            if (result.Paragraphs.Count == 0) throw new InvalidDataException("No subtitle images were read."); result.Renumber(); return result;
        }
    }
}
