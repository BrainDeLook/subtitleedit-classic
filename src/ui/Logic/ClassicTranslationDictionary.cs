using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;

namespace Nikse.SubtitleEdit.Logic
{
    internal static class ClassicTranslationDictionary
    {
        internal sealed class Rule
        {
            [JsonProperty("source", Required = Required.Always)] public string Source { get; set; }
            [JsonProperty("draft", Required = Required.Always)] public string Draft { get; set; }
            [JsonProperty("replacement")] public string Replacement { get; set; }
            [JsonProperty("suggestions")] public string[] Suggestions { get; set; }
            [JsonProperty("note")] public string Note { get; set; }
            [JsonIgnore] public IReadOnlyList<string> Choices => Replacement == null ? Suggestions : new[] { Replacement };
        }

        internal sealed class DictionaryFile
        {
            [JsonProperty("target_language", Required = Required.Always)] public string Target { get; set; }
            [JsonProperty("rules", Required = Required.Always)] public Dictionary<string, List<Rule>> Rules { get; set; }
        }

        internal sealed class CueRules
        {
            public CueRules(string source, string target, IEnumerable<Rule> rules)
            {
                UnspacedSource = TranslationCueFormatter.UsesUnspacedCjk(source);
                Formatter = new TranslationCueFormatter(target.ToLowerInvariant());
                Rules = rules.ToDictionary(rule => (Normalize(rule.Source), Normalize(rule.Draft)));
            }

            public bool UnspacedSource { get; }
            public TranslationCueFormatter Formatter { get; }
            public IReadOnlyDictionary<(string Source, string Draft), Rule> Rules { get; }
        }

        private const string ResourcePrefix = "TranslationPostProcess/";
        private static readonly Regex Decorated = new(@"[<>\[\]{}♪♫\r\n\u2028\u2029]|^\s*[-–—−]", RegexOptions.CultureInvariant);
        private static readonly Regex LiteralRuleDelimiters = new(@"[\[\]]|\\[{}]|<(?= )|(?<= )>");
        private static readonly char[] LineBreaks = { '\r', '\n', '\u2028', '\u2029' };
        private static readonly Lazy<Dictionary<string, string>> Resources = new(() => typeof(ClassicTranslationDictionary).Assembly
            .GetManifestResourceNames().Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .ToDictionary(name => Path.GetFileNameWithoutExtension(name.Substring(ResourcePrefix.Length)), StringComparer.OrdinalIgnoreCase));
        private static readonly JsonSerializerSettings JsonSettings = new()
        {
            DateParseHandling = DateParseHandling.None,
            NullValueHandling = NullValueHandling.Ignore,
        };

        public static IEnumerable<string> Languages => Resources.Value.Keys.OrderBy(code => code, StringComparer.Ordinal);
        public static string UserFolder => Path.Combine(Configuration.DictionariesDirectory, "TranslationPostProcess");

        public static string Language(TranslationPair language)
        {
            var code = language.Code.Replace('_', '-').ToLowerInvariant();
            var iso = language.TwoLetterIsoLanguageName.Replace('_', '-').ToLowerInvariant();
            if (code is "pt-br" or "pt-pt") return code;
            if (iso is "pt-br" or "pt-pt") return iso;

            var neutral = TranslationLineBreaks.LanguageCode(iso.Length > 5 ? language.Code : language.TwoLetterIsoLanguageName);
            if (neutral == "zh")
            {
                if (code is "zh-hans" or "zho-hans" or "zh-cn" or "zh-sg" || iso is "zh-hans" or "zh-cn" or "zh-sg" ||
                    language.Name.IndexOf("Simplified", StringComparison.OrdinalIgnoreCase) >= 0) return "zh-Hans";
                if (code is "zh-hant" or "zho-hant" or "zh-tw" or "zh-hk" || iso is "zh-hant" or "zh-tw" or "zh-hk" ||
                    language.Name.IndexOf("Traditional", StringComparison.OrdinalIgnoreCase) >= 0) return "zh-Hant";
            }

            if (IsShahmukhiPunjabi(code) || IsShahmukhiPunjabi(iso)) return "pa-arab";
            if (code is "fa-af" or "prs" || iso is "fa-af" or "prs" || code.StartsWith("prs-", StringComparison.Ordinal) ||
                iso.StartsWith("prs-", StringComparison.Ordinal)) return "prs";

            var preferred = (iso.Length == 0 ? code : iso).Split('-')[0];
            if (preferred is "ms" or "msa" or "may" or "zsm" && (code.Split('-').Contains("arab") || iso.Split('-').Contains("arab")))
                return "ms-arab";

            return preferred switch
            {
                "no" => "nb",
                "hin" => "hi",
                "ben" => "bn",
                "urd" => "ur",
                "pan" => "pa",
                "fas" or "pes" => "fa",
                "iw" or "heb" => "he",
                "tha" => "th",
                "tam" => "ta",
                "tel" => "te",
                "mar" => "mr",
                "mal" => "ml",
                "kan" => "kn",
                "guj" => "gu",
                "msa" or "may" or "zsm" => "ms",
                "swa" or "swh" => "sw",
                _ => neutral,
            };
        }

        private static bool IsShahmukhiPunjabi(string tag)
        {
            var parts = tag.Split('-');
            return parts[0] == "pnb" ||
                (parts[0] is "pa" or "pan" && (parts.Contains("arab") || (parts.Contains("pk") && !parts.Contains("guru"))));
        }

        public static CueRules ForPair(TranslationPair source, TranslationPair target)
        {
            var sourceCode = Language(source);
            var targetCode = Language(target);
            if (!Resources.Value.ContainsKey(targetCode)) return null;

            Dictionary<string, List<Rule>> rules;
            try
            {
                rules = Read(targetCode, UserFolder);
            }
            catch (Exception error) when (IsFileError(error))
            {
                System.Diagnostics.Debug.WriteLine(error.Message);
                rules = Read(targetCode);
            }

            return rules.TryGetValue(sourceCode, out var entries) && entries.Count > 0
                ? new CueRules(sourceCode.ToLowerInvariant(), targetCode, entries)
                : null;
        }

        public static Rule Match(CueRules rules, string source, string draft)
        {
            var sourceHasLabel = SpeakerLabelPrefix.TrySplit(source, out _, out var sourceDialogue);
            var draftHasLabel = SpeakerLabelPrefix.TrySplit(draft, out var draftLabel, out var draftDialogue);
            if (sourceHasLabel != draftHasLabel ||
                !TryUnwrapDialogue(sourceDialogue, rules.UnspacedSource, out var sourceText, out var compactSource) ||
                !TryUnwrapDialogue(draftDialogue, rules.Formatter.CjkTarget, out var draftText, out var compactDraft))
            {
                return null;
            }

            if (!rules.Rules.TryGetValue((Normalize(sourceText), Normalize(draftText)), out var rule) &&
                !rules.Rules.TryGetValue((Normalize(compactSource), Normalize(compactDraft)), out rule))
            {
                return null;
            }

            string RestoreLayout(string text) => draftHasLabel ? rules.Formatter.FormatLabeled(draftLabel, draftDialogue, text) : rules.Formatter.Format(draftDialogue, text);

            return new Rule
            {
                Source = rule.Source,
                Draft = rule.Draft,
                Replacement = rule.Replacement == null ? null : RestoreLayout(rule.Replacement),
                Suggestions = rule.Suggestions?.Select(RestoreLayout).ToArray(),
                Note = rule.Note,
            };
        }

        private static bool TryUnwrapDialogue(string dialogue, bool unspacedCjk, out string text, out string compact)
        {
            if (!HasLineBreak(dialogue))
            {
                compact = text = dialogue;
                return IsSingleDialogue(dialogue);
            }

            var lines = dialogue.Replace("\r\n", "\n").Split(LineBreaks).Select(line => line.Trim()).ToArray();
            if (lines.Any(line => !IsSingleDialogue(line)))
            {
                compact = text = string.Empty;
                return false;
            }

            compact = text = string.Join(" ", lines);
            if (unspacedCjk)
            {
                var joined = new StringBuilder(lines[0]);
                for (var i = 1; i < lines.Length; i++)
                {
                    var previous = lines[i - 1];
                    var last = previous.Length - (previous.Length > 1 && char.IsLowSurrogate(previous[previous.Length - 1]) ? 2 : 1);
                    if (!TranslationCueFormatter.IsCjkAt(previous, last) && !TranslationCueFormatter.IsCjkAt(lines[i], 0))
                        joined.Append(' ');
                    joined.Append(lines[i]);
                }
                compact = joined.ToString();
            }

            return true;
        }

        public static Dictionary<string, List<Rule>> Read(string target, string userFolder = null)
        {
            var resource = Resources.Value[target];
            var file = userFolder == null ? null : Path.Combine(userFolder, resource.Substring(ResourcePrefix.Length));
            using var stream = File.Exists(file) ? File.OpenRead(file) : typeof(ClassicTranslationDictionary).Assembly.GetManifestResourceStream(resource);
            var data = ReadFile(stream);
            if (!string.Equals(data.Target, target, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The dictionary target does not match the selected language.");

            Validate(target, data.Rules);
            return new Dictionary<string, List<Rule>>(data.Rules, StringComparer.OrdinalIgnoreCase);
        }

        public static void Save(string target, Dictionary<string, List<Rule>> rules, string userFolder)
        {
            var resource = Resources.Value[target];
            Validate(target, rules);
            Directory.CreateDirectory(userFolder);
            var file = Path.Combine(userFolder, resource.Substring(ResourcePrefix.Length));
            var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                WriteFile(temporary, target, rules);
                if (File.Exists(file)) File.Replace(temporary, file, null);
                else File.Move(temporary, file);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        internal static DictionaryFile ReadFile(Stream stream)
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
            using var json = new JsonTextReader(reader) { DateParseHandling = DateParseHandling.None };
            var data = JsonSerializer.Create(JsonSettings).Deserialize<DictionaryFile>(json);
            if (data == null || string.IsNullOrWhiteSpace(data.Target) || data.Rules == null || data.Rules.Values.Any(rules => rules == null))
                throw new InvalidDataException("The file does not contain a translation dictionary.");
            return data;
        }

        internal static void WriteFile(string fileName, string target, Dictionary<string, List<Rule>> rules)
        {
            var data = new DictionaryFile { Target = target, Rules = rules };
            File.WriteAllText(fileName, JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented, JsonSettings));
        }

        internal static void Validate(string target, Dictionary<string, List<Rule>> rules)
        {
            var keys = new HashSet<(string, string, string)>();
            foreach (var group in rules)
            {
                if (!Resources.Value.ContainsKey(group.Key) || group.Key.Equals(target, StringComparison.OrdinalIgnoreCase) || group.Value == null)
                    throw new InvalidDataException("Choose a different supported source language.");

                foreach (var rule in group.Value)
                {
                    if (!IsValidRuleContent(target, rule))
                        throw new InvalidDataException("Enter single-line source text and draft, with a replacement or one or more suggestions.");

                    if (!keys.Add(RuleKey(group.Key, rule)))
                        throw new InvalidDataException("A rule already exists for this source cue and engine draft.");
                }
            }
        }

        internal static bool IsValidRuleContent(string target, Rule rule)
        {
            var targetCode = target.ToLowerInvariant();
            var allowLiteralBrackets = targetCode == "he" || TranslationCueFormatter.IsArabicScriptLanguage(targetCode);
            return rule != null && IsSingleDialogue(rule.Source) && IsSingleDialogue(rule.Draft) &&
                (rule.Replacement != null
                    ? IsValidRuleOutput(rule.Replacement, allowLiteralBrackets) && (rule.Suggestions == null || rule.Suggestions.Length == 0)
                    : rule.Suggestions != null && rule.Suggestions.Length > 0 && rule.Suggestions.All(text => IsValidRuleOutput(text, allowLiteralBrackets)));
        }

        internal static (string Language, string Source, string Draft) RuleKey(string source, Rule rule) =>
            (source.ToLowerInvariant(), Normalize(rule.Source), Normalize(rule.Draft));

        private static bool IsValidRuleOutput(string text, bool allowLiteralBrackets)
        {
            if (string.IsNullOrWhiteSpace(text) || SpeakerLabelPrefix.TrySplit(text, out _, out _)) return false;

            return !Decorated.IsMatch(text) || allowLiteralBrackets && IsPlain(LiteralRuleDelimiters.Replace(text, string.Empty)) &&
                TranslationCueFormatter.GetBalancedBracketPairs(text) is { Count: > 0 } pairs &&
                !pairs.Any(pair => SpeakerLabelPrefix.TrySplit(text.Substring(pair.Start), out _, out _) ||
                    text[pair.Start] == '\\' && text.Substring(pair.Start + 2, pair.End - pair.Start - 2).TrimStart().StartsWith("\\", StringComparison.Ordinal));
        }

        public static bool IsFileError(Exception error) => error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;
        internal static bool HasLineBreak(string text) => text.IndexOfAny(LineBreaks) >= 0;
        private static bool IsSingleDialogue(string text) => IsPlain(text) && !SpeakerLabelPrefix.TrySplit(text, out _, out _);
        private static bool IsPlain(string text) => !string.IsNullOrWhiteSpace(text) && !Decorated.IsMatch(text);
        private static string Normalize(string text) => text.Normalize(NormalizationForm.FormC).Replace('’', '\'');
    }
}
