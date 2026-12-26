using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Common
{
    public enum SaveAsLanguageAppendType
    {
        None, TwoLetterLanguageCode, ThreeLetterLanguageCode, ThreeLetterLanguageCodeBibliographic, FullLanguageName
    }

    /// <summary>Language suffix of a subtitle file name, without directory or format extension.</summary>
    public sealed class SubtitleFileNameLanguage
    {
        // Try the optional region lazily so -HI remains a hearing-impaired flag
        // both with and without a region (en-US-HI, fr-HI).
        private static readonly Regex Tag = new Regex(
            @"[._-](?<code>[a-z]{2,3})(?:[-_][a-z]{4})?(?:[-_](?<region>[a-z]{2}|[0-9]{3}))??(?<hi>[-_]HI)?\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Flags = new Regex(@"(?:\.(?:forced|sdh|cc|commentary))+\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public string BaseName { get; }
        public string Separator { get; }
        public string Language { get; }
        public string TrailingFlags { get; }

        private SubtitleFileNameLanguage(string baseName, string separator, string language, string flags)
        {
            BaseName = baseName;
            Separator = separator;
            Language = language;
            TrailingFlags = flags;
        }

        private static Iso639Dash2LanguageCode FindLanguage(string code) =>
            Iso639Dash2LanguageCode.List.FirstOrDefault(l =>
                code.Equals(l.TwoLetterCode, StringComparison.OrdinalIgnoreCase) ||
                code.Equals(l.ThreeLetterCode, StringComparison.OrdinalIgnoreCase) ||
                code.Equals(l.BibliographicCode, StringComparison.OrdinalIgnoreCase));

        public static SubtitleFileNameLanguage Parse(string stem, bool includeEnglishNames = false) =>
            Parse(stem, includeEnglishNames, 0);

        /// <summary>Use a known video title length to anchor the tag, or zero to infer it.</summary>
        public static SubtitleFileNameLanguage Parse(string stem, bool includeEnglishNames, int baseNameLength)
        {
            var flags = Flags.Match(stem, baseNameLength).Value;
            var name = stem.Substring(0, stem.Length - flags.Length);
            // Save As can produce full names with any separator. Recognize German-HI
            // before the code parser can interpret its last two letters as Hindi.
            if (includeEnglishNames)
            {
                var hasHi = name.EndsWith("-HI", StringComparison.OrdinalIgnoreCase) ||
                            name.EndsWith("_HI", StringComparison.OrdinalIgnoreCase);
                var plain = hasHi ? name.Substring(0, name.Length - 3) : name;
                // A name can itself contain a hyphen (Luba-Katanga).
                for (var i = plain.Length - 1; i >= Math.Max(1, baseNameLength); i--)
                {
                    if (plain[i] != '.' && plain[i] != '-' && plain[i] != '_')
                    {
                        continue;
                    }

                    if ((baseNameLength == 0 || i == baseNameLength) &&
                        Iso639Dash2LanguageCode.GetTwoLetterCodeFromEnglishName(plain.Substring(i + 1)).Length > 0)
                    {
                        return new SubtitleFileNameLanguage(plain.Substring(0, i), plain.Substring(i, 1),
                            plain.Substring(i + 1), name.Substring(plain.Length) + flags);
                    }

                    if (plain[i] == '.')
                    {
                        break;
                    }
                }
            }

            // Try the complete tag before interpreting a region like CA as a language.
            for (var match = Tag.Match(name, baseNameLength); match.Success; match = Tag.Match(name, match.Index + 1))
            {
                // A video-derived suggestion gives the exact boundary, even for
                // ambiguous titles and mixed-case tags like This.Is.It-EN or Fr-ca.
                if (baseNameLength > 0 && match.Index != baseNameLength)
                {
                    break;
                }

                var code = match.Groups["code"].Value;
                var hi = match.Groups["hi"].Value;
                var region = match.Groups["region"].Value;
                // A title word followed by a lowercase language (This.Is.It-en) can look
                // like a regional tag. Retry at the next separator, keeping fr-CA and fr-ca.
                if (baseNameLength == 0 && char.IsUpper(code[0]) && char.IsLower(code[1]) &&
                    ((region.Length == 2 && char.IsLower(region[0]) && FindLanguage(region) != null) ||
                     (region.Length == 0 && (hi == "-hi" || hi == "_hi"))))
                {
                    continue;
                }

                if (match.Index > 0 && FindLanguage(code) != null)
                {
                    return new SubtitleFileNameLanguage(name.Substring(0, match.Index), name.Substring(match.Index, 1),
                        name.Substring(match.Index + 1, match.Length - 1 - hi.Length), hi + flags);
                }
            }

            return new SubtitleFileNameLanguage(name, ".", string.Empty, flags);
        }

        /// <summary>Read the language at the boundary of a known video title and retain further labels.</summary>
        public static SubtitleFileNameLanguage ParseForVideoTitle(string stem, string videoTitle)
        {
            if (string.IsNullOrEmpty(videoTitle) || string.IsNullOrEmpty(stem) ||
                stem.Length <= videoTitle.Length || !stem.StartsWith(videoTitle, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var labelStart = stem.IndexOf('.', videoTitle.Length + 1);
            var firstTag = labelStart < 0 ? stem : stem.Substring(0, labelStart);
            var parsed = Parse(firstTag, includeEnglishNames: true, baseNameLength: videoTitle.Length);
            if (parsed.Language.Length == 0 || !parsed.BaseName.Equals(videoTitle, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var labels = labelStart < 0 ? string.Empty : stem.Substring(labelStart);
            return new SubtitleFileNameLanguage(parsed.BaseName, parsed.Separator, parsed.Language, parsed.TrailingFlags + labels);
        }

        public static string ApplySaveAsLanguage(string stem, string detectedLanguage, SaveAsLanguageAppendType mode, string videoStem = null)
        {
            if (mode == SaveAsLanguageAppendType.None || string.IsNullOrEmpty(detectedLanguage)) return stem;
            var language = FindLanguage(detectedLanguage.Split('-', '_')[0]);
            if (language == null) return stem;

            var token = mode switch
            {
                SaveAsLanguageAppendType.TwoLetterLanguageCode => language.TwoLetterCode,
                SaveAsLanguageAppendType.ThreeLetterLanguageCode => language.ThreeLetterCode,
                SaveAsLanguageAppendType.ThreeLetterLanguageCodeBibliographic => language.BibliographicCode,
                SaveAsLanguageAppendType.FullLanguageName => language.EnglishName,
                _ => string.Empty,
            };
            if (string.IsNullOrEmpty(token)) return stem;

            var fromVideo = !string.IsNullOrEmpty(videoStem) &&
                (stem.Equals(videoStem, StringComparison.OrdinalIgnoreCase) ||
                 (stem.Length > videoStem.Length && stem.StartsWith(videoStem, StringComparison.OrdinalIgnoreCase) &&
                  (stem[videoStem.Length] == '.' || stem[videoStem.Length] == '-' || stem[videoStem.Length] == '_')));
            var parsed = fromVideo ? ParseForVideoTitle(stem, videoStem) : Parse(stem, includeEnglishNames: true);
            return parsed != null
                ? parsed.BaseName + parsed.Separator + token + parsed.TrailingFlags
                : videoStem + "." + token + stem.Substring(videoStem.Length);
        }

        /// <summary>Keep an explicit target region or script. Infer the ISO form only for plain codes.</summary>
        public string ForTranslation(string target) => BaseName + TranslationSuffix(target);

        public string TranslationSuffix(string target)
        {
            var source = Language.Split('-', '_')[0];
            if (source.Length > 0 && (target.Length == 2 || target.Length == 3))
            {
                var language = FindLanguage(target);
                if (language != null)
                {
                    if (source.Length == 2 && language.TwoLetterCode.Length > 0)
                    {
                        target = language.TwoLetterCode;
                    }
                    else if (source.Length == 3)
                    {
                        // Shared codes (e.g. eng) give no hint, so default to terminology.
                        var bibliographic = Iso639Dash2LanguageCode.List.Any(l =>
                            l.BibliographicCode != l.ThreeLetterCode &&
                            source.Equals(l.BibliographicCode, StringComparison.OrdinalIgnoreCase));
                        target = bibliographic ? language.BibliographicCode : language.ThreeLetterCode;
                    }
                }
            }

            return Separator + target + TrailingFlags;
        }
    }
}
