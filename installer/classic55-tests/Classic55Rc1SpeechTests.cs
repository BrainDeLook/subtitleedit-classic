using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Logic.ClassicTiming;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Classic54Tests;

public sealed class Classic55Rc1SpeechTests
{
    [Fact]
    public void Cohere2IsTheNewDefaultAndCohere1SettingsRestoreTheRightModel()
    {
        var path = Path.Combine(ClassicSpeechCatalog.Root, "settings.json");
        var previous = File.Exists(path) ? File.ReadAllText(path) : null;
        try
        {
            Directory.CreateDirectory(ClassicSpeechCatalog.Root);
            File.Delete(path);
            var fresh = ClassicSpeechOptions.Load();
            Assert.Equal("cohere_v2", fresh.Backend);
            var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, fresh.Backend);
            Assert.Equal(engine, ClassicSpeechCatalog.Engines.First(item => item.Family == "crisp"));
            Assert.Equal("cohere-transcribe-2-q8_0.gguf", engine.Models[0].Name);
            Assert.Equal(5, engine.Models.Count);
            Assert.True(engine.Models.All(model => model.Name.StartsWith("cohere-transcribe-2", StringComparison.Ordinal)));
            Assert.True(ClassicSpeechExtras.UseVad(engine, fresh));
            var args = ClassicSpeechRunner.Arguments(engine, engine.Models[0], new ClassicSpeechOptions { Vad = "webrtc" },
                "clip.wav", "out", null, false);
            Assert.Equal("cohere_v2", args[args.IndexOf("--backend") + 1]);
            Assert.Equal("webrtc", args[args.IndexOf("--vad-model") + 1]);

            var old = new ClassicSpeechOptions { Backend = "cohere", Model = "cohere-asr-ja-f16.gguf", Language = "ja" };
            old.LastModels[engine.Name] = old.Model;
            old.Save();
            var migrated = ClassicSpeechOptions.Load();
            Assert.Equal("cohere_v2", migrated.Backend);
            Assert.Equal("ja", migrated.Language);
            Assert.Equal(engine.Models[0].Name, migrated.Model);
            Assert.Equal(engine.Models[0].Name, migrated.LastModels[engine.Name]);

            using var dialog = new WhisperAudioToText("", new Subtitle(), 0, null, null);
            var models = (NikseComboBox)typeof(WhisperAudioToText).GetField("comboBoxModels",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialog);
            Assert.Equal(engine.Models[0].Name, ((SpeechModel)models.SelectedItem).Name);
            var engineChoices = (NikseComboBox)typeof(WhisperAudioToText).GetField("comboBoxWhisperEngine",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialog);
            Assert.Equal(ClassicSpeechCatalog.Crisp, engineChoices.Items[0]);
            Assert.DoesNotContain(ClassicSpeechCatalog.Engines, item => item.Backend == "ark-asr");
            old.Backend = "ark-asr";
            old.Model = "ark-asr-3b-q8_0.gguf";
            old.Save();
            Assert.Equal(engine.Models[0].Name, ClassicSpeechOptions.Load().Model);
        }
        finally
        {
            if (previous == null) File.Delete(path);
            else File.WriteAllText(path, previous);
        }
    }

    [Theory]
    [InlineData(" EastUs ", "https://eastus.api.cognitive.microsoft.com/speechtotext/transcriptions:transcribe?api-version=2025-10-15")]
    [InlineData("https://speech.cognitiveservices.azure.com/", "https://speech.cognitiveservices.azure.com/speechtotext/transcriptions:transcribe?api-version=2025-10-15")]
    [InlineData("https://speech.cognitiveservices.azure.com/speechtotext/transcriptions:transcribe?api-version=old", "https://speech.cognitiveservices.azure.com/speechtotext/transcriptions:transcribe?api-version=2025-10-15")]
    public void AzureBuildsTheResourceEndpoint(string input, string expected)
    {
        Assert.Equal(expected, ClassicAzureAsr.Endpoint(input).AbsoluteUri);
    }

    [Fact]
    public void AzureSupportsStoredTtsCredentialsAndTheStandardFastModel()
    {
        var tools = Configuration.Settings.Tools;
        var previousKey = tools.TextToSpeechAzureApiKey;
        var previousRegion = tools.TextToSpeechAzureRegion;
        try
        {
            var settings = ClassicCloudAsrSettings.Load(ClassicAzureAsr.Backend);
            settings.Api.ApiKey = "";
            settings.Region = "";
            tools.TextToSpeechAzureApiKey = "fixture-fallback-key";
            tools.TextToSpeechAzureRegion = "northeurope";
            Assert.Equal("fixture-fallback-key", ClassicAzureAsr.ResolveKey(settings));
            Assert.Equal("northeurope.api.cognitive.microsoft.com", ClassicAzureAsr.Validate(settings).Host);
            Assert.Throws<ArgumentException>(() => ClassicAzureAsr.Endpoint("http://speech.cognitiveservices.azure.com"));
            Assert.Throws<ArgumentException>(() => ClassicAzureAsr.Endpoint("https://name:password@speech.cognitiveservices.azure.com"));
            settings.Api.Model = "standard";
            settings.AzureLocale = "";
            var definition = ClassicAzureAsr.BuildDefinition(settings, "auto");
            Assert.Null(definition["enhancedMode"]);
            Assert.Null(definition["locales"]);
            var selected = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.AzureSpeech, "");
            Assert.True(selected.NativeTimings);
            Assert.Contains(selected.Languages, language => language.Code == "auto");
        }
        finally
        {
            tools.TextToSpeechAzureApiKey = previousKey;
            tools.TextToSpeechAzureRegion = previousRegion;
        }
    }

    [Fact]
    public async Task AzureMultipartRequestAndSpeakerTimingsUseTheSharedTranscriptionPipeline()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "azure-fixture-" + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        try
        {
            var settings = ClassicCloudAsrSettings.Load(ClassicAzureAsr.Backend);
            settings.Region = "eastus";
            settings.Api.ApiKey = "fixture-azure-key";
            settings.Api.Model = ClassicAzureAsr.DefaultModel;
            settings.AzureLocale = "ja-JP";
            settings.AzureDiarization = true;
            settings.AzurePhraseList = "  fixture series name  \r\n\r\n  久遠 \nfixture series name";
            var log = new List<string>();
            using var service = new ClassicAzureAsr(settings, new AzureHandler());
            var json = await service.TranscribeChunkAsync(path, "en", CancellationToken.None, new CaptureProgress(log));
            var result = ClassicCompatibleAsr.Parse(json, 3, 10, out var estimated);
            Assert.False(estimated);
            Assert.Equal(2, result.Paragraphs.Count);
            Assert.Equal("こんにちは。", result.Paragraphs[0].Text);
            Assert.Equal("Speaker 1", result.Paragraphs[0].Actor);
            Assert.Equal(10500.0, result.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.Equal(11200.0, result.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.Equal("Speaker 2", result.Paragraphs[1].Actor);
            Assert.Equal(11500.0, result.Paragraphs[1].StartTime.TotalMilliseconds);
            Assert.Equal(12000.0, result.Paragraphs[1].EndTime.TotalMilliseconds);
            Assert.Contains(log, message => message.Contains("2 phrase hint(s)"));
            Assert.Contains(log, message => message.Contains("HTTP 200"));
            Assert.Contains(log, message => message.Contains("received 2 segment(s)"));
            Assert.DoesNotContain(log, message => message.Contains("fixture-azure-key") || message.Contains("fixture series name"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class AzureHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("eastus.api.cognitive.microsoft.com", request.RequestUri.Host);
            Assert.Equal("fixture-azure-key", Assert.Single(request.Headers.GetValues("Ocp-Apim-Subscription-Key")));
            var multipart = (MultipartFormDataContent)request.Content;
            var audio = multipart.Single(part => part.Headers.ContentDisposition.Name.Trim('"') == "audio");
            Assert.Equal("audio/wav", audio.Headers.ContentType.MediaType);
            Assert.Equal(new byte[] { 1, 2, 3 }, await audio.ReadAsByteArrayAsync());
            var definition = JObject.Parse(await multipart.Single(part => part.Headers.ContentDisposition.Name.Trim('"') == "definition").ReadAsStringAsync());
            Assert.Equal("word", (string)definition["enhancedMode"]["modelOptions"]["timestamps"]);
            Assert.Equal(ClassicAzureAsr.DefaultModel, (string)definition["enhancedMode"]["model"]);
            Assert.Equal("ja-JP", (string)definition["locales"][0]);
            Assert.True((bool)definition["diarization"]["enabled"]);
            Assert.Equal(new[] { "fixture series name", "久遠" }, definition["phraseList"]["phrases"].ToObject<string[]>());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"phrases":[
                        {"text":"こんにちは。","offsetMilliseconds":400,"durationMilliseconds":900,"speaker":1,
                         "words":[{"text":"こんにちは","offsetMilliseconds":500,"durationMilliseconds":700},
                                  {"text":"。","offsetMilliseconds":1200,"durationMilliseconds":0}]},
                        {"text":"また。","offsetMilliseconds":1500,"durationMilliseconds":500,"speaker":2}
                    ]}
                    """, System.Text.Encoding.UTF8),
            };
        }
    }

    private sealed class CaptureProgress : IProgress<SpeechProgress>
    {
        private readonly List<string> _messages;
        public CaptureProgress(List<string> messages) => _messages = messages;
        public void Report(SpeechProgress value) => _messages.Add(value.Message);
    }

    [Theory]
    [InlineData("大", "家", "好", "。", "大家好。")]
    [InlineData("さ", "よ", "うなら", "。", "さようなら。")]
    [InlineData("안녕", "친구", "여러분", ".", "안녕 친구 여러분.")]
    public void OnlineWordTimingsUseChineseJapaneseAndKoreanSpacing(string first, string second, string third, string punctuation, string expected)
    {
        var tokens = new[] { first, second, third, punctuation };
        var azureWords = new JArray(tokens.Select((text, index) => new JObject
        {
            ["text"] = text, ["offsetMilliseconds"] = 100 + 150 * index, ["durationMilliseconds"] = 150,
        }));
        var azure = new JObject { ["phrases"] = new JArray(new JObject { ["words"] = azureWords }) };
        var normalized = ClassicAzureAsr.NormalizeResult(azure.ToString(), false);
        Assert.Equal(expected, (string)JObject.Parse(normalized)["segments"][0]["text"]);

        var standard = new JObject { ["words"] = new JArray(tokens.Select((text, index) => new JObject
        {
            ["word"] = text, ["start"] = 0.1 + 0.15 * index, ["end"] = 0.1 + 0.15 * (index + 1),
        })) };
        var result = ClassicCompatibleAsr.Parse(standard.ToString(), 2, 0, out _);
        Assert.Equal(expected, Assert.Single(result.Paragraphs).Text);
    }

    [Fact]
    public void CrispSingleWordOutputUsesRawWordFlagsAndKeepsSelectedCueMode()
    {
        var engine = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "parakeet");
        var options = new ClassicSpeechOptions { SingleWords = true, HighlightWords = true };
        Assert.True(ClassicSpeechRunner.SingleWordsRequested(engine, options));
        Assert.False(ClassicSpeechRunner.HighlightWordsRequested(engine, options));
        var args = ClassicSpeechRunner.Arguments(engine, engine.Models[0], options, "clip.wav", "out", null, false);
        Assert.Equal("1", args[args.IndexOf("--max-len") + 1]);
        Assert.Contains("--split-on-word", args);
        Assert.DoesNotContain("--split-on-punct", args);
        var selectedArgs = ClassicSpeechRunner.Arguments(engine, engine.Models[0], options,
            "clip.wav", "out", null, false, allowSingleWords: false);
        Assert.NotEqual("1", selectedArgs[selectedArgs.IndexOf("--max-len") + 1]);
        Assert.Contains("--split-on-punct", selectedArgs);
        var indexEcho = ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "index-echo");
        Assert.False(ClassicSpeechRunner.SingleWordsRequested(indexEcho, options));
    }

    [Fact]
    public void SpeechPostProcessingUsesTheChosenClassicRulesAndPreservesActors()
    {
        var tools = Configuration.Settings.Tools;
        var commonErrors = Configuration.Settings.CommonErrors;
        var previousRuleState = typeof(Nikse.SubtitleEdit.Core.Settings.FixCommonErrorsSettings).GetProperties()
            .Where(property => property.PropertyType == typeof(bool))
            .ToDictionary(property => property, property => property.GetValue(commonErrors));
        var enabled = tools.WhisperPostProcessingFixCommonErrors;
        var builtIn = tools.WhisperPostProcessingUseBuiltInFixes;
        var fix = typeof(WhisperAudioToText).GetMethod("FixSpeechCommonErrors", BindingFlags.Static | BindingFlags.NonPublic);
        var source = new Subtitle();
        source.Paragraphs.Add(new Paragraph("Hello  there", 0, 1000) { Actor = "Alice" });
        source.Paragraphs.Add(new Paragraph("How  are you?", 1500, 2500) { Actor = "Bob" });
        try
        {
            tools.WhisperPostProcessingFixCommonErrors = true;
            tools.WhisperPostProcessingUseBuiltInFixes = false;
            commonErrors.LoadUserDefaultFixes("");
            Assert.Same(source, fix.Invoke(null, new object[] { source, false, "en" }));
            var selectedRules = (Subtitle)fix.Invoke(null, new object[] { source, true, "en" });
            Assert.Equal("Hello  there", selectedRules.Paragraphs[0].Text);
            tools.WhisperPostProcessingUseBuiltInFixes = true;
            var factoryRules = (Subtitle)fix.Invoke(null, new object[] { source, true, "en" });
            Assert.Equal(new[] { "Hello there", "How are you?" }, factoryRules.Paragraphs.Select(cue => cue.Text));
            Assert.Equal(new[] { "Alice", "Bob" }, factoryRules.Paragraphs.Select(cue => cue.Actor));
            const string profile = "Follow-up regression";
            var oldProfile = tools.WhisperPostProcessingFixProfile;
            var oldProfiles = tools.WhisperPostProcessingFixProfiles;
            try
            {
                tools.WhisperPostProcessingUseBuiltInFixes = false;
                tools.WhisperPostProcessingFixProfiles = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [profile] = "UnneededSpacesTicked;",
                    ["Other"] = "",
                };
                tools.WhisperPostProcessingFixProfile = profile;
                Configuration.Settings.Save();
                var fromDisk = Nikse.SubtitleEdit.Core.Settings.Settings.GetSettings().Tools;
                Assert.Equal(profile, fromDisk.WhisperPostProcessingFixProfile);
                Assert.Equal("UnneededSpacesTicked;", fromDisk.WhisperPostProcessingFixProfiles[profile.ToUpperInvariant()]);
                var named = (Subtitle)fix.Invoke(null, new object[] { source, true, "en" });
                Assert.Equal(new[] { "Hello there", "How are you?" }, named.Paragraphs.Select(cue => cue.Text));
                tools.WhisperPostProcessingFixProfile = "Other";
                var empty = (Subtitle)fix.Invoke(null, new object[] { source, true, "en" });
                Assert.Equal("Hello  there", empty.Paragraphs[0].Text);
            }
            finally
            {
                tools.WhisperPostProcessingFixProfile = oldProfile;
                tools.WhisperPostProcessingFixProfiles = oldProfiles;
            }
            Assert.Equal("Hello  there", source.Paragraphs[0].Text);
        }
        finally
        {
            foreach (var previous in previousRuleState) previous.Key.SetValue(commonErrors, previous.Value);
            tools.WhisperPostProcessingFixCommonErrors = enabled;
            tools.WhisperPostProcessingUseBuiltInFixes = builtIn;
        }
    }

    [Fact]
    public void VadRestartDetectionUsesOneSecondOfSilenceAndOverlappingSlices()
    {
        var restarts = ClassicRetimingJob.ParseSpeechRestarts("""
            {"crispasr_vad":{"sample_rate":16000,"slices":[
                {"start":16000,"end":32000},
                {"start":36000,"end":48000},
                {"start":64000,"end":88000},
                {"start":80000,"end":100000},
                {"start":115999,"end":130000}
            ]}}
            """);
        Assert.Equal(new[] { 1.0, 4.0 }, restarts);
        Assert.Empty(ClassicRetimingJob.ParseSpeechRestarts("""{"crispasr_vad":{"sample_rate":0,"slices":[]}}"""));
    }

    [Theory]
    [InlineData(0, 0, 0, true, true)]
    [InlineData(0.02, 0, 0, false, true)]
    [InlineData(0, 0.02, 0, false, true)]
    [InlineData(0, 0, -0.07, false, true)]
    [InlineData(0, 0, 0.15, false, true)]
    [InlineData(0, 0, 0, false, false)]
    public async Task TimingConfirmsOnlyLateStartsThatMatchVadAndLeaveAdjacentCuesIntact(
        double previousOverlap, double nextGap, double retryOffset, bool confirmed, bool withSpeechRestart)
    {
        var lines = new[]
        {
            new SubtitleRetimer.Line("First exchange", 10, 12),
            new SubtitleRetimer.Line("Second exchange", 13, 15),
            new SubtitleRetimer.Line("Third exchange", 16, 18),
            new SubtitleRetimer.Line("", 18.5, previousOverlap > 0 ? 20 + previousOverlap : 19),
            new SubtitleRetimer.Line("Columbia Houston over", 20.95, 22.95),
            new SubtitleRetimer.Line("", nextGap > 0 ? 22 + nextGap : 24, 26),
        };
        var heard = new[]
        {
            new SpeechToTextCheck.HeardWord("Columbia", 20.38, 20.8),
            new SpeechToTextCheck.HeardWord("Houston", 20.9, 21.3),
            new SpeechToTextCheck.HeardWord("over", 21.4, 21.7),
        };
        using var oracle = new TimingOracle(retryOffset);
        var retimer = new SubtitleRetimer(oracle, oracle, new SubtitleRetimer.Options
        {
            MaxShiftSeconds = 1, MinGapSeconds = 0.04, RefineStartsWithAudioLevel = false,
        });
        var result = await retimer.RetimeAsync(lines, heardWords: heard,
            speechRestarts: withSpeechRestart ? new[] { 20.16 } : null);
        Assert.Equal(withSpeechRestart ? 2 : 1, oracle.Calls);
        Assert.Equal(confirmed ? SubtitleRetimer.LineStatus.ConfirmedBySpeech : SubtitleRetimer.LineStatus.LargeMoveUnconfirmed,
            result[4].Status);
        if (confirmed)
        {
            Assert.Equal(20, result[4].StartSeconds, 0.001);
            Assert.Equal(22, result[4].EndSeconds, 0.001);
        }
    }

    private sealed class TimingOracle : ClassicAlignerContracts.IRunner, ClassicAlignerContracts.IAudioSource, IDisposable
    {
        private readonly string _folder =
            Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rc1-timing-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly double _retryOffset;
        private double _start;
        public int Calls { get; private set; }
        public double TotalSeconds => 90;

        public TimingOracle(double retryOffset) => _retryOffset = retryOffset;

        public Task<string> ExtractWindowAsync(double startSeconds, double durationSeconds, CancellationToken cancellationToken)
        {
            _start = startSeconds;
            return Task.FromResult(Path.Combine(_folder, Calls + ".wav"));
        }

        public Task<string> AlignAsync(string audioFileName, string textFileName, CancellationToken cancellationToken)
        {
            var cues = File.ReadAllLines(textFileName).Select((text, index) =>
            {
                var (start, end) = text switch
                {
                    "First exchange" => (10.0, 11.7),
                    "Second exchange" => (13.0, 14.7),
                    "Third exchange" => (16.0, 17.7),
                    _ => (20 + (Calls > 0 ? _retryOffset : 0), 21.6),
                };
                string Stamp(double seconds) => TimeSpan.FromSeconds(seconds - _start).ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);
                return (index + 1) + "\n" + Stamp(start) + " --> " + Stamp(end) + "\n" + text + "\n";
            }).ToArray();
            Calls++;
            return Task.FromResult(string.Join("\n", cues));
        }

        public void Dispose() => Directory.Delete(_folder, true);
    }
}
