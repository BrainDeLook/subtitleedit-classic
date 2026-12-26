// Adapted from Subtitle Edit v5.5.0-beta9 (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic.Ocr;

/// <summary>Only repairs image-matcher lookalikes confirmed by the spelling/name lists.</summary>
public sealed class OcrAccentMisreadFixer
{
    private readonly string _language;
    private readonly Func<string, bool> _known;
    public OcrAccentMisreadFixer(string threeLetterLanguage, Func<string, bool> known)
    {
        _language = Iso639Dash2LanguageCode.GetTwoLetterCodeFromThreeLetterCode(threeLetterLanguage);
        _known = known;
    }
    private static readonly string[] AccentLookalikeGroups =
    {
        "aàáâãäåā", "AÀÁÂÃÄÅĀ", "eèéêëēěęė", "EÈÉÊËĒĚĘĖ", "iìíîïī", "IÌÍÎÏĪ", "oòóôõöøō", "OÒÓÔÕÖØŌ",
        "uùúûüūů", "UÙÚÛÜŪŮ", "cçčć", "CÇČĆ", "sšśş", "SŠŚŞ", "zžźż", "ZŽŹŻ", "nñńň", "NÑŃŇ",
        "yýÿ", "YÝŸ", "rř", "RŘ", "dď", "DĎ", "tť", "TŤ", "lł", "LŁ", "gğ", "GĞ", "Bß",
    };

    // Lookalikes across different base letters (the hook of "č" vs the dots of "ë").
    private static readonly string[] AccentCrossGroups = { "čë", "ČË", "šë", "žä", "ŽÄ" };

    // Languages written without accented letters: an accented letter there is a loanword or name
    // ("café", "René", "résumé") that the dictionary usually lacks, so it must not be stripped.
    private static readonly HashSet<string> PlainLatinLanguages = new(StringComparer.Ordinal) { "en", "id", "ms" };

    // Letters whose accent sits where the dot is - nOCR's typical misread of a plain "i" ("ìs", "movíes").
    private const string DotPositionAccents = "ìíî";

    // Keep a visible accent on a dotless capital I or a traditional French î/û.
    // Other accented readings remain available, for example "oû" can still become "où".
    private const string AccentsWithNoPlainVariant = "ñÑÌÍÎÏĪ";
    private const string FrenchReformCircumflexes = "îûÎÛ";

    private string GetAccentLookalikesForLanguage(char c)
    {
        var lookalikes = GetAccentLookalikes(c);
        if (AccentsWithNoPlainVariant.Contains(c) ||
            _language == "fr" && FrenchReformCircumflexes.Contains(c) ||
            PlainLatinLanguages.Contains(_language) && !DotPositionAccents.Contains(c))
        {
            return new string(lookalikes.Where(ch => ch > 127).ToArray());
        }

        return lookalikes;
    }

    private static string GetAccentLookalikes(char c)
    {
        var sb = new StringBuilder();
        foreach (var group in AccentLookalikeGroups)
        {
            if (group.Contains(c))
            {
                sb.Append(group);
            }
        }

        foreach (var group in AccentCrossGroups)
        {
            if (group.Contains(c))
            {
                sb.Append(group);
            }
        }

        // The OCR did see a mark, so other accented letters come first and the plain letter last
        // (Danish "Màske" is "Måske", not "Maske"); "ìs" still reaches "is" when "ís" is no word.
        var lookalikes = sb.ToString().Where(ch => ch != c).Distinct().ToList();
        return new string(lookalikes.Where(ch => ch > 127).Concat(lookalikes.Where(ch => ch <= 127)).ToArray());
    }

    // Accented letters (lowercase) of the language's own alphabet. In these languages the marks are
    // phonemic letters, so a dictionary miss on such a letter is far more likely an unknown word
    // (mostly a name: "Hád", "Seléné") than a misread - and the plain or other-accent variant is
    // often a real, different word ("kuš" -> "kus", "Afrodíté" -> "Afroditě"), so these letters are
    // left alone (#16982). Letters foreign to the alphabet (Czech "ë" for "č", "à") are still fixed.
    private static readonly Dictionary<string, string> NativeAccentedLetters = new(StringComparer.Ordinal)
    {
        { "cs", "áčďéěíňóřšťúůýž" },
        { "sk", "áäčďéíĺľňóôŕšťúýž" },
        { "pl", "ąćęłńóśźż" },
        { "hu", "áéíóöőúüű" },
        { "ro", "ăâîșțşţ" },
        { "hr", "čćđšž" },
        { "bs", "čćđšž" },
        { "sr", "čćđšž" },
        { "sl", "čšž" },
        { "lt", "ąčęėįšųūž" },
        { "lv", "āčēģīķļņšūž" },
        { "et", "äöõüšž" },
        { "tr", "çğıöşü" },
    };

    private bool IsAccentCandidate(char c)
    {
        if (NativeAccentedLetters.TryGetValue(_language, out var native) &&
            native.IndexOf(char.ToLowerInvariant(c)) >= 0)
        {
            return false;
        }

        return c > 127 && char.IsLetter(c) && GetAccentLookalikesForLanguage(c).Length > 0;
    }

    /// <summary>
    /// Tries the lookalikes of every accented letter in <paramref name="word"/> (fewest changes
    /// first, other accented letters before the plain letter) and returns the first variant the
    /// dictionary or names list accepts.
    /// </summary>
    public bool TryFix(string word, out string fixedWord)
    {
        fixedWord = word;
        if (word.Length < 2 || _known(word))
        {
            return false;
        }

        if (_language == "da" && word.Length >= 5 && word.EndsWith("ér", StringComparison.Ordinal))
        {
            var plain = word.Substring(0, word.Length - 2) + "er";
            if (_known(plain) && (plain.Equals("registrer", StringComparison.OrdinalIgnoreCase) ||
                plain.Equals("generer", StringComparison.OrdinalIgnoreCase) ||
                _known(plain + "er") || _known(plain + "et"))) return false;
        }

        var positions = new List<int>();
        for (var i = 0; i < word.Length; i++)
        {
            var ch = word[i];
            if (IsAccentCandidate(ch))
            {
                positions.Add(i);
            }
            else if (!char.IsLetter(ch) && ch != '\'' && ch != '-')
            {
                return false;
            }
        }

        const int maxAccentPositions = 3;
        if (positions.Count == 0 || positions.Count > maxAccentPositions)
        {
            return false;
        }

        var alternatives = positions.Select(p => GetAccentLookalikesForLanguage(word[p])).ToList();
        var chars = word.ToCharArray();
        string? found = null;

        bool Accept()
        {
            var candidate = new string(chars);
            if (_known(candidate) || _known(candidate.Trim('\'', '-')))
            {
                found = candidate;
                return true;
            }

            return false;
        }

        // Change exactly `changes` of the positions (from index `from` on), recursively.
        bool Search(int from, int changes)
        {
            if (changes == 0)
            {
                return Accept();
            }

            for (var k = from; k < positions.Count; k++)
            {
                var pos = positions[k];
                foreach (var alt in alternatives[k])
                {
                    chars[pos] = alt;
                    if (Search(k + 1, changes - 1))
                    {
                        return true;
                    }
                }

                chars[pos] = word[pos];
            }

            return false;
        }

        for (var changes = 1; changes <= positions.Count; changes++)
        {
            if (Search(0, changes))
            {
                fixedWord = found!;
                return true;
            }
        }

        return false;
    }

}
