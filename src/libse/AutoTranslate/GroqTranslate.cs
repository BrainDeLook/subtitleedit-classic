using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Translate;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Settings;

namespace Nikse.SubtitleEdit.Core.AutoTranslate
{
    public class GroqTranslate : IAutoTranslator, IDisposable
    {
        private HttpClient _httpClient;

        public static string StaticName { get; set; } = "Groq";
        public override string ToString() => StaticName;
        public string Name => StaticName;
        public string Url => "https://groq.com/";
        public string Error { get; set; }
        public int MaxCharacters => 1500;

        /// <summary>
        /// See https://console.groq.com/docs/models
        /// </summary>
        public static string[] Models => new[]
        {
            // High-Performance / Frontier Multilingual
            "openai/gpt-oss-120b",                          // Extreme reasoning & nuance (Production)

            // Medium / Efficient Multilingual
            "openai/gpt-oss-20b",                           // High-speed reasoning model (Production)
            "qwen/qwen3.8-27b",                             // Strong multilingual mid-size model (Preview)

            // Enterprise only
            "minimaxai/minimax-m2.7",
            "meta-models/muse-spark-open",
        };

        private static readonly HashSet<string> RetiredModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "llama-3.3-70b-versatile",                      // shut down 2026-08-16
            "llama-3.1-8b-instant",                         // shut down 2026-08-16
            "groq/compound",                                // shut down 2026-09-21
            "groq/compound-mini",                           // shut down 2026-09-21
            "qwen/qwen3.6-27b",                             // shut down 2026-09-14
            "qwen/qwen3-32b",                               // shut down 2026-07-17
            "meta-llama/llama-4-scout-17b-16e-instruct",    // shut down 2026-07-17
            "meta-llama/llama-4-maverick-17b-128e-instruct",// shut down 2026-03-09
            "moonshotai/kimi-k2-instruct-0905",             // shut down 2026-04-15
        };

        public static string ResolveModel(string model, string url)
        {
            if (string.IsNullOrWhiteSpace(model) ||
                (RetiredModels.Contains(model) && AutoTranslateUrl.UsesDefaultHost(url, DefaultUrl)))
            {
                return Models[0];
            }

            return model;
        }

        public const string DefaultUrl = "https://api.groq.com/openai/v1/chat/completions";

        public void Initialize()
        {
            _httpClient?.Dispose();
            _httpClient = HttpClientFactoryWithProxy.CreateHttpClientWithProxy();
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Content-Type", "application/json");
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("accept", "application/json");
            _httpClient.BaseAddress = new Uri(AutoTranslateUrl.Complete(Configuration.Settings.Tools.GroqUrl, DefaultUrl));
            _httpClient.Timeout = TimeSpan.FromMinutes(15);

            if (!string.IsNullOrEmpty(Configuration.Settings.Tools.GroqApiKey))
            {
                _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + Configuration.Settings.Tools.GroqApiKey);
            }
        }

        public List<TranslationPair> GetSupportedSourceLanguages()
        {
            return ListLanguages();
        }

        public List<TranslationPair> GetSupportedTargetLanguages()
        {
            return ListLanguages();
        }

        //curl -X POST "https://api.groq.com/openai/v1/chat/completions" \
        //-H "Authorization: Bearer $GROQ_API_KEY" \
        //-H "Content-Type: application/json" \
        //-d '{"messages": [{"role": "user", "content": "Explain the importance of fast language models"}], "model": "llama3-8b-8192"}

        public async Task<string> Translate(string text, string sourceLanguageCode, string targetLanguageCode, CancellationToken cancellationToken)
        {
            var tools = Configuration.Settings.Tools;
            var model = ResolveModel(tools.GroqModel, tools.GroqUrl);
            tools.GroqModel = model;

            if (string.IsNullOrEmpty(Configuration.Settings.Tools.GroqPrompt))
            {
                Configuration.Settings.Tools.GroqPrompt = new ToolsSettings().GroqPrompt;
            }
            var prompt = string.Format(Configuration.Settings.Tools.GroqPrompt, sourceLanguageCode, targetLanguageCode);
            var input = "{\"model\": \"" + model + "\",\"messages\": [{ \"role\": \"user\", \"content\": \"" + Json.EncodeJsonText(prompt) + "\\n\\n" + Json.EncodeJsonText(text.Trim()) + "\" }]}";
            var content = new StringContent(input, Encoding.UTF8);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");
            var result = await ClassicHttpRetry.PostAsync(_httpClient, string.Empty, content, cancellationToken);
            var bytes = await result.Content.ReadAsByteArrayAsync();
            var json = Encoding.UTF8.GetString(bytes).Trim();
            if (!result.IsSuccessStatusCode)
            {
                Error = json;
                SeLogger.Error("Groq Translate failed calling API: Status code=" + result.StatusCode + Environment.NewLine + json);
            }

            result.EnsureSuccessStatusCode();

            var parser = new SeJsonParser();
            var resultText = parser.GetFirstObject(json, "content");
            if (resultText == null)
            {
                return string.Empty;
            }

            var outputText = Json.DecodeJsonText(resultText).Trim();
            if (outputText.StartsWith('"') && outputText.EndsWith('"') && !text.StartsWith('"'))
            {
                outputText = outputText.Trim('"').Trim();
            }

            outputText = ChatGptTranslate.FixNewLines(outputText);
            outputText = ChatGptTranslate.RemovePreamble(text, outputText);
            outputText = ChatGptTranslate.DecodeUnicodeEscapes(outputText);
            return outputText.Trim();
        }

        public static List<TranslationPair> ListLanguages()
        {
            return ChatGptTranslate.ListLanguages();
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }
}
