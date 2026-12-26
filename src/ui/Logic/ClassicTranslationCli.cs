using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>One settings boundary shared by the console and its offline regression checks.</summary>
    public static class ClassicTranslationCli
    {
        public sealed class TargetLanguage
        {
            public string EngineCode { get; }
            public string OutputCode { get; }
            internal TargetLanguage(string engineCode, string outputCode) { EngineCode = engineCode; OutputCode = outputCode; }
        }

        public static TargetLanguage ResolveTargetLanguage(IEnumerable<TranslationPair> supported, string requested)
        {
            // The console accepts codes or English names; requests retain the GUI engine's own value.
            var value = requested.Trim().Replace('_', '-');
            var languages = supported.ToList();
            var match = languages.FirstOrDefault(l => l.Code.Replace('_', '-').Equals(value, StringComparison.OrdinalIgnoreCase)) ??
                languages.FirstOrDefault(l => l.TwoLetterIsoLanguageName.Equals(value, StringComparison.OrdinalIgnoreCase)) ??
                languages.FirstOrDefault(l => l.Name.Equals(value, StringComparison.OrdinalIgnoreCase));
            var compact = new string(value.Where(char.IsLetterOrDigit).ToArray());
            if (match == null && value.Length > 0)
                match = languages.FirstOrDefault(l => new string(l.Name.Where(char.IsLetterOrDigit).ToArray()).Equals(compact, StringComparison.OrdinalIgnoreCase));
            bool traditional = value.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) || value.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase);
            bool simplified = value.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) || value.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) || value.Equals("zho-Hans", StringComparison.OrdinalIgnoreCase);
            if (match == null && (traditional || simplified))
                match = languages.FirstOrDefault(l => l.Name.IndexOf(traditional ? "traditional" : "simplified", StringComparison.OrdinalIgnoreCase) >= 0);
            if (match == null || value.Length == 0)
                throw new ArgumentException("Unknown target language: " + requested + ". Use a language code or an English name supported by the selected engine.");
            var output = (match.Code == match.Name ? match.TwoLetterIsoLanguageName : match.Code).Replace('_', '-');
            if (output.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase) || output.Equals("zho-Hant", StringComparison.OrdinalIgnoreCase)) output = "zh-TW";
            if (output.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) || output.Equals("zho-Hans", StringComparison.OrdinalIgnoreCase)) output = "zh-CN";
            if (output.Any(c => !char.IsLetterOrDigit(c) && c != '-')) throw new ArgumentException("Invalid target language code in the selected engine's language catalog.");
            return new TargetLanguage(match.Code, output);
        }

        public static string NormalizeEngine(string engine, bool classicShorthand = true)
        {
            switch (engine.ToLowerInvariant())
            {
                case "llamacpp": return "llama";
                case "llamacpp-advanced": return "llama-advanced";
                case "openai-compatible": return "compatible";
                case "openai-compatible-advanced": return "compatible-advanced";
                case "opencode": return "opencode-go";
                case "ollama": return classicShorthand ? "ollama-advanced" : "ollama";
                case "lmstudio": return classicShorthand ? "lmstudio-advanced" : "lmstudio";
                default: return engine.ToLowerInvariant();
            }
        }
        public static ClassicTranslationSettings Settings(string engine, IDictionary<string, string> flags, JObject document)
        {
            var regularLocal = engine == "ollama" || engine == "lmstudio";
            var settings = regularLocal ? new ClassicTranslationSettings() : ClassicTranslationSettings.Load(engine);
            if (regularLocal)
            {
                var tools = Configuration.Settings.Tools;
                settings.Api.Url = engine == "ollama" ? tools.OllamaApiUrl : tools.LmStudioApiUrl;
                if (string.IsNullOrWhiteSpace(settings.Api.Url)) settings.Api.Url = engine == "ollama" ? "http://localhost:11434/api/generate" : "http://localhost:1234/v1/chat/completions";
                settings.Api.ApiKey = engine == "ollama" ? tools.OllamaApiKey : tools.LmStudioApiKey;
                settings.Api.Model = engine == "ollama" ? tools.OllamaModel : tools.LmStudioModel;
                settings.Prompt = engine == "ollama" ? tools.OllamaPrompt : tools.LmStudioPrompt;
            }
            if (document != null)
            {
                var section = document["translation"] ?? document["Translation"];
                // Direct ClassicTranslationSettings JSON remains useful independently of image settings.
                if (section == null && (document["Api"] != null || document["Prompt"] != null || document["RequestJson"] != null)) section = document;
                if (section != null)
                {
                    if (section.Type != JTokenType.Object) throw new ArgumentException("The translation settings section must be a JSON object.");
                    JsonConvert.PopulateObject(section.ToString(Newtonsoft.Json.Formatting.None), settings);
                    // Persisted keys are protected; CLI settings may also supply an explicit plain key.
                    var api = ((JObject)section).GetValue("Api", StringComparison.OrdinalIgnoreCase) as JObject;
                    var key = api?.GetValue("ApiKey", StringComparison.OrdinalIgnoreCase);
                    if (key != null)
                    {
                        if (key.Type != JTokenType.String && key.Type != JTokenType.Null) throw new ArgumentException("Translation ApiKey must be a string.");
                        if (settings.Api == null) throw new ArgumentException("Translation API settings cannot be null.");
                        settings.Api.ApiKey = (string)key ?? "";
                    }
                }
            }
            string Get(string key, string fallback) => flags.TryGetValue(key, out var value) ? value : fallback;
            string Text(string key, string fallback)
            {
                if (!flags.TryGetValue(key, out var value)) return fallback;
                return File.Exists(value) ? File.ReadAllText(value) : value.Replace("\\n", Environment.NewLine);
            }
            if (settings.Api == null) throw new ArgumentException("Translation API settings cannot be null.");
            settings.Prompt = Text("translate-prompt", settings.Prompt);
            settings.Context = Text("translate-synopsis", settings.Context);
            settings.Glossary = Text("translate-glossary", settings.Glossary);
            if (flags.TryGetValue("translate-request-json", out var requestJson))
            {
                // JSON string escapes belong to the JSON parser, not prompt newline expansion.
                settings.RequestJson = requestJson.TrimStart().StartsWith("{", StringComparison.Ordinal) ? requestJson : File.ReadAllText(requestJson);
            }
            settings.Formality = Get("translate-formality", settings.Formality);
            settings.Api.Url = Get("translate-url", Get("api-url", settings.Api.Url));
            settings.Api.Model = Get("translate-model", Get("model", settings.Api.Model));
            settings.Api.ApiKey = Get("translate-api-key", Get("api-key", settings.Api.ApiKey));
            if (flags.ContainsKey("translate-url") || flags.ContainsKey("api-url")) settings.UseLocalLlama = false;
            if (flags.TryGetValue("translate-keep-line-breaks", out var keep)) settings.KeepLineBreaks = bool.Parse(keep);
            if (flags.TryGetValue("translate-batch-size", out var batch)) settings.BatchSize = int.Parse(batch, CultureInfo.InvariantCulture);
            if (flags.TryGetValue("translate-history", out var history)) settings.HistoryLines = int.Parse(history, CultureInfo.InvariantCulture);
            if (flags.TryGetValue("translate-following", out var following)) settings.FollowingLines = int.Parse(following, CultureInfo.InvariantCulture);
            if (flags.TryGetValue("translate-max-context-characters", out var characters)) settings.MaxContextCharacters = int.Parse(characters, CultureInfo.InvariantCulture);
            if (flags.TryGetValue("translate-whole-subtitle-context", out var whole)) settings.WholeSubtitleAsContext = bool.Parse(whole);
            if (flags.TryGetValue("translate-context-size", out var context)) settings.ContextSize = int.Parse(context, CultureInfo.InvariantCulture);
            if (settings.BatchSize < 1 || settings.BatchSize > 32 || settings.HistoryLines < 0 || settings.HistoryLines > 100) throw new ArgumentException("Use 1–32 cues per request and 0–100 history cues.");
            if (settings.Formality != "default" && settings.Formality != "formal" && settings.Formality != "informal") throw new ArgumentException("Formality must be default, formal or informal.");
            settings.Validate();
            return settings;
        }
    }
}
