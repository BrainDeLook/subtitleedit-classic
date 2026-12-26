using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.AudioToText;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic.SpeechToText
{
    public sealed class ClassicAzureAsr : IDisposable
    {
        public const string Backend = "azure";
        public const string DefaultModel = "MAI-Transcribe-2.5";
        private const string TranscriptionPath = "/speechtotext/transcriptions:transcribe";
        private readonly ClassicCloudAsrSettings _settings;
        private readonly HttpClient _http;
        private readonly Uri _endpoint;
        private readonly string _key;

        public ClassicAzureAsr(ClassicCloudAsrSettings settings, HttpMessageHandler handler = null)
        {
            _settings = settings;
            _endpoint = Validate(settings);
            _key = ResolveKey(settings);
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new ArgumentException("Enter an Azure Speech resource key in the advanced settings.");
            }

            _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
            {
                Timeout = TimeSpan.FromSeconds(settings.Api.TimeoutSeconds),
            };
        }

        public static Uri Validate(ClassicCloudAsrSettings settings)
        {
            settings.Api.Validate();
            return Endpoint(string.IsNullOrWhiteSpace(settings.Region)
                ? Configuration.Settings.Tools.TextToSpeechAzureRegion : settings.Region);
        }

        public static string ResolveKey(ClassicCloudAsrSettings settings)
        {
            var key = settings.Api.ApiKey;
            return (string.IsNullOrWhiteSpace(key) ? Configuration.Settings.Tools.TextToSpeechAzureApiKey : key)?.Trim();
        }

        public static Uri Endpoint(string regionOrUrl)
        {
            var value = string.IsNullOrWhiteSpace(regionOrUrl) ? "eastus" : regionOrUrl.Trim();
            if (Regex.IsMatch(value, @"\A[A-Za-z][A-Za-z0-9-]*\z"))
            {
                value = $"https://{value.ToLowerInvariant()}.api.cognitive.microsoft.com";
            }

            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
                (uri.AbsolutePath.TrimEnd('/') != string.Empty &&
                 !string.Equals(uri.AbsolutePath.TrimEnd('/'), TranscriptionPath, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Enter an Azure region or its HTTPS Speech resource endpoint.");
            }

            return new UriBuilder(uri)
            {
                Path = TranscriptionPath,
                Query = "api-version=2025-10-15",
            }.Uri;
        }

        public static List<SpeechLanguage> Languages() =>
            new[] { new SpeechLanguage { Code = "auto", Name = "Auto detect" } }.Concat(
                WhisperLanguage.Languages.Select(language => new SpeechLanguage { Code = language.Code, Name = language.Name })).ToList();

        public static JObject BuildDefinition(ClassicCloudAsrSettings settings, string language)
        {
            var result = new JObject();
            if (!string.Equals(settings.Api.Model, "standard", StringComparison.OrdinalIgnoreCase))
            {
                result["enhancedMode"] = new JObject
                {
                    ["enabled"] = true,
                    ["model"] = settings.Api.Model,
                    ["modelOptions"] = new JObject { ["timestamps"] = "word" },
                };
            }

            var locale = (string.IsNullOrWhiteSpace(settings.AzureLocale) ? language : settings.AzureLocale)?.Trim();
            if (!string.IsNullOrEmpty(locale) && !string.Equals(locale, "auto", StringComparison.OrdinalIgnoreCase))
            {
                result["locales"] = new JArray(locale);
            }

            if (settings.AzureDiarization)
            {
                result["diarization"] = new JObject { ["enabled"] = true };
            }

            var phrases = (settings.AzurePhraseList ?? "").Split('\n').Select(phrase => phrase.Trim())
                .Where(phrase => phrase.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
            if (phrases.Length > 0)
            {
                result["phraseList"] = new JObject { ["phrases"] = new JArray(phrases) };
            }

            return result;
        }

        public Task<string> TranscribeChunkAsync(string wavFile, string language, CancellationToken cancellationToken) =>
            TranscribeChunkAsync(wavFile, language, cancellationToken, null);

        public async Task<string> TranscribeChunkAsync(string wavFile, string language, CancellationToken cancellationToken,
            IProgress<SpeechProgress> progress)
        {
            var definition = BuildDefinition(_settings, language);
            var locale = definition["locales"]?.First?.Value<string>();
            using var form = new MultipartFormDataContent();
            var file = File.OpenRead(wavFile);
            var audio = new StreamContent(file);
            audio.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            form.Add(audio, "audio", "audio.wav");
            form.Add(new StringContent(definition.ToString(Formatting.None), Encoding.UTF8, "application/json"), "definition");
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint) { Content = form };
            request.Headers.Add("Ocp-Apim-Subscription-Key", _key);
            progress?.Report(new SpeechProgress
            {
                Message = $"Azure Speech: {_endpoint.Host}, model {_settings.Api.Model}, language {locale ?? "auto"}, " +
                          $"{file.Length} bytes, {definition["phraseList"]?["phrases"]?.Count() ?? 0} phrase hint(s), " +
                          $"diarization {(_settings.AzureDiarization ? "on" : "off")}",
            });
            try
            {
                using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                progress?.Report(new SpeechProgress { Message = $"Azure Speech: HTTP {(int)response.StatusCode}" });
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException($"Azure Speech returned HTTP {(int)response.StatusCode}. Check the Speech resource region, key and model.");
                }

                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                var normalized = NormalizeResult(json, _settings.AzureDiarization, out var segmentCount);
                progress?.Report(new SpeechProgress { Message = $"Azure Speech: received {segmentCount} segment(s)" });
                return normalized;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Azure Speech transcription timed out.");
            }
        }

        public static string NormalizeResult(string json, bool includeSpeakers) =>
            NormalizeResult(json, includeSpeakers, out _);

        private static string NormalizeResult(string json, bool includeSpeakers, out int segmentCount)
        {
            var data = JsonConvert.DeserializeObject<AzureResponse>(json)
                ?? throw new InvalidDataException("Azure Speech returned no transcription result.");
            var segments = new JArray();
            foreach (var phrase in data.Phrases ?? Array.Empty<AzurePhrase>())
            {
                var actor = includeSpeakers && !string.IsNullOrWhiteSpace(phrase.Speaker) ? "Speaker " + phrase.Speaker : null;
                var words = (phrase.Words ?? Array.Empty<AzureSpan>()).Where(word => !string.IsNullOrWhiteSpace(word.Text) &&
                        word.OffsetMilliseconds >= 0 && word.DurationMilliseconds >= 0)
                    .OrderBy(word => word.OffsetMilliseconds)
                    .Select(word => new Qwen3AsrWord(word.Text, word.OffsetMilliseconds / 1000,
                        (word.OffsetMilliseconds + word.DurationMilliseconds) / 1000)).ToList();
                var spoken = Qwen3AsrWordSegmenter.BuildSubtitle(words).Paragraphs;
                foreach (var cue in spoken.Where(cue => cue.EndTime.TotalSeconds > cue.StartTime.TotalSeconds))
                {
                    segments.Add(new JObject
                    {
                        ["start"] = cue.StartTime.TotalSeconds, ["end"] = cue.EndTime.TotalSeconds,
                        ["text"] = cue.Text, ["actor"] = actor,
                    });
                }

                if (!spoken.Any(cue => cue.EndTime.TotalSeconds > cue.StartTime.TotalSeconds) &&
                    !string.IsNullOrWhiteSpace(phrase.Text) && phrase.OffsetMilliseconds >= 0 && phrase.DurationMilliseconds > 0)
                {
                    segments.Add(new JObject
                    {
                        ["start"] = phrase.OffsetMilliseconds / 1000,
                        ["end"] = (phrase.OffsetMilliseconds + phrase.DurationMilliseconds) / 1000,
                        ["text"] = phrase.Text, ["actor"] = actor,
                    });
                }
            }

            segmentCount = segments.Count;
            return new JObject
            {
                ["segments"] = segments,
                ["text"] = string.Join(" ", (data.CombinedPhrases ?? Array.Empty<AzureSpan>()).Select(phrase => phrase.Text)),
            }.ToString(Formatting.None);
        }

        public void Dispose() => _http.Dispose();

        private class AzureResponse
        {
            public AzurePhrase[] Phrases { get; set; }
            public AzureSpan[] CombinedPhrases { get; set; }
        }

        private class AzureSpan
        {
            public string Text { get; set; }
            public double OffsetMilliseconds { get; set; }
            public double DurationMilliseconds { get; set; }
        }

        private sealed class AzurePhrase : AzureSpan
        {
            public string Speaker { get; set; }
            public AzureSpan[] Words { get; set; }
        }
    }
}
