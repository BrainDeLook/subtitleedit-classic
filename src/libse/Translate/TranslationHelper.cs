using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Translate
{
    public static class TranslationHelper
    {
        public static string PostTranslate(string input, string target)
        {
            var s = input;
            if (target == "da")
            {
                s = s.Replace("Jeg ved.", "Jeg ved det.");
                s = s.Replace(", jeg ved.", ", jeg ved det.");

                s = s.Replace("Jeg er ked af.", "Jeg er ked af det.");
                s = s.Replace(", jeg er ked af.", ", jeg er ked af det.");

                s = s.Replace("Come on.", "Kom nu.");
                s = s.Replace(", come on.", ", kom nu.");
                s = s.Replace("Come on,", "Kom nu,");

                s = s.Replace("Hey ", "Hej ");
                s = s.Replace("Hey,", "Hej,");

                s = s.Replace(" gonna ", " ville ");
                s = s.Replace("Gonna ", "Vil ");

                s = s.Replace("Ked af.", "Undskyld.");

                s = s.Replace("Vente.", "Vent.");
                s = s.Replace("Vente,", "Vent,");
            }

            return FixTags(s);
        }

        private static string FixTags(string s)
        {
            return s.Replace("< font ", "<font ")
            .Replace(" color = ", " color=")
            .Replace(" color =", " color=")
            .Replace("color= \"# ", " color=\"#")
            .Replace("color= \"#", " color=\"#")
            .Replace("</ font >", "</font>")
            .Replace("</ font>", "</font>")

            .Replace("< i >", "<i>")
            .Replace("< / i >", "</i>")
            .Replace("</ i>", "</i>");
        }

        // English idioms that translation engines render word for word (e.g. "you also give me lip"
        // became Danish "du giver mig også læber"). Each is rephrased into plain English before it is
        // sent, which helps every engine and every target language. Rules are deliberately narrow:
        // literal uses ("lip balm", "pulled his leg out", "a piece of cake for dessert") stay as is.
        // Keyword is a cheap IndexOf prefilter so most lines never touch the regexes.

        // Start of a sentence/line, allowing a dialog dash and leading tags: "- <i>Break a leg!"
        private const string SentenceStart = @"(?<=(?:^|[.!?…]\s+)(?:-\s*)?(?:<[^>]+>|\{[^}]*\})*)";

        // Followed by sentence punctuation or end of line, so "cut it out of the paper" is left alone.
        private const string ClauseEnd = @"(?=\s*(?:[.!?,…]|<|$))";

        private const RegexOptions IdiomOptions = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline;

        private static readonly Dictionary<string, string> PossessiveToObject = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "my", "me" }, { "your", "you" }, { "his", "him" }, { "her", "her" }, { "our", "us" }, { "their", "them" },
        };

        private static readonly (string Keyword, Regex Regex, MatchEvaluator Evaluator)[] EnglishIdioms =
        {
            // give someone lip = talk back / be cheeky
            ("lip", new Regex(@"\b(give|gives|giving|gave|given)\s+(me|us|him|her|them)\s+(?:(?:some|any|more)\s+)?lip\b(?!['\-]|\s+(?:balm|gloss|liner|service|sync|reading)\b)", IdiomOptions),
                m => Verb(m.Groups[1].Value, "talk", "talks", "talking", "talked") + " back to " + m.Groups[2].Value),

            // pull someone's leg = kid / joke with
            ("leg", new Regex(@"\b(pull|pulls|pulling|pulled)\s+(my|your|his|her|our|their)\s+leg\b(?!\s+(?:out|free|up|back|from|off|away|loose|over|in|through)\b)", IdiomOptions),
                m => Verb(m.Groups[1].Value, "joke", "jokes", "joking", "joked") + " with " + PossessiveToObject[m.Groups[2].Value]),

            // break a leg = good luck (only as a wish at sentence start, not "he might break a leg")
            ("leg", new Regex(SentenceStart + @"break\s+a\s+leg" + ClauseEnd, IdiomOptions),
                m => Case(m.Value, "good luck")),

            // hit the sack / hit the hay = go to bed
            ("hit", new Regex(@"\b(hit|hits|hitting)\s+the\s+(?:sack|hay)\b", IdiomOptions),
                m => Verb(m.Groups[1].Value, "go", "goes", "going", "went") + " to bed"),

            // call it a day / night = stop for today / tonight
            ("call", new Regex(@"\b(call|calls|calling|called)\s+it\s+a\s+(day|night)\b", IdiomOptions),
                m => Verb(m.Groups[1].Value, "stop", "stops", "stopping", "stopped") +
                     (m.Groups[2].Value.Equals("day", StringComparison.OrdinalIgnoreCase) ? " for today" : " for tonight")),

            // spill the beans = reveal the secret
            ("beans", new Regex(@"\b(spill|spills|spilling|spilled|spilt)\s+the\s+beans\b", IdiomOptions),
                m => Verb(m.Groups[1].Value, "reveal", "reveals", "revealing", "revealed") + " the secret"),

            // kick the bucket = die
            ("bucket", new Regex(@"\b(kick|kicks|kicking|kicked)\s+the\s+bucket\b(?!\s+(?:over|across|away|down)\b)", IdiomOptions),
                m => Verb(m.Groups[1].Value, "die", "dies", "dying", "died")),

            // under the weather = sick
            ("weather", new Regex(@"\b(feel|feels|feeling|felt|be|is|am|are|was|were|been|seem|seems|seemed|look|looks|looked)\s+(a\s+(?:bit|little)\s+)?under\s+the\s+weather\b", IdiomOptions),
                m => m.Groups[1].Value + " " + m.Groups[2].Value + "sick"),

            // an arm and a leg = a fortune
            ("arm", new Regex(@"\ban\s+arm\s+and\s+a\s+leg\b", IdiomOptions),
                m => Case(m.Value, "a fortune")),

            // a piece of cake = very easy (only as a predicate: "it is a piece of cake")
            ("cake", new Regex(@"\b(is|was|be|been|are|were)\s+a\s+piece\s+of\s+cake\b(?!\s+(?:with|for|from|on|in|left)\b)", IdiomOptions),
                m => m.Groups[1].Value + " very easy"),

            // hang in there = don't give up
            ("hang", new Regex(@"\bhang\s+in\s+there\b", IdiomOptions),
                m => Case(m.Value, "do not give up")),

            // hold your horses = wait a moment
            ("horses", new Regex(@"\bhold\s+your\s+horses\b", IdiomOptions),
                m => Case(m.Value, "wait a moment")),

            // cut it out / knock it off = stop it (only as a command ending the clause)
            ("cut", new Regex(@"\bcut\s+it\s+out" + ClauseEnd, IdiomOptions),
                m => Case(m.Value, "stop it")),
            ("knock", new Regex(@"\bknock\s+it\s+off" + ClauseEnd, IdiomOptions),
                m => Case(m.Value, "stop it")),

            // beats me = I have no idea (sentence start only: "he beats me" is literal)
            ("beats", new Regex(SentenceStart + @"beats\s+me" + ClauseEnd, IdiomOptions),
                m => "I have no idea"),

            // my bad = my mistake
            ("bad", new Regex(@"\bmy\s+bad" + ClauseEnd, IdiomOptions),
                m => Case(m.Value, "my mistake")),
        };

        private static readonly HashSet<string> PastForms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gave", "given", "pulled", "called", "spilled", "spilt", "kicked",
        };

        private static readonly HashSet<string> ThirdPersonForms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gives", "pulls", "hits", "calls", "spills", "kicks",
        };

        private static string Verb(string original, string baseForm, string thirdPerson, string ing, string past)
        {
            string result;
            if (original.EndsWith("ing", StringComparison.OrdinalIgnoreCase))
            {
                result = ing;
            }
            else if (PastForms.Contains(original))
            {
                result = past;
            }
            else if (ThirdPersonForms.Contains(original))
            {
                result = thirdPerson;
            }
            else
            {
                result = baseForm; // includes "hit", which is also its own past tense
            }

            return Case(original, result);
        }

        private static string Case(string original, string replacement)
        {
            var first = original.TrimStart();
            return first.Length > 0 && char.IsUpper(first[0])
                ? char.ToUpperInvariant(replacement[0]) + replacement.Substring(1)
                : replacement;
        }

        private static string FixEnglishIdioms(string s)
        {
            foreach (var (keyword, regex, evaluator) in EnglishIdioms)
            {
                if (s.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    s = regex.Replace(s, evaluator);
                }
            }

            return s;
        }

        public static string PreTranslate(string input, string source)
        {
            string s = FixInvalidCarriageReturnLineFeedCharacters(input);

            if (source == "en")
            {
                s = Regex.Replace(s, @"\bI'm ", "I am ");
                s = Regex.Replace(s, @"\bI've ", "I have ");
                s = Regex.Replace(s, @"\bI'll ", "I will ");
                s = Regex.Replace(s, @"\b(I|i)t's ", "$1t is ");
                s = Regex.Replace(s, @"\b(Y|y)ou're ", "$1ou are ");
                s = Regex.Replace(s, @"\b(Y|y)ou've ", "$1ou have ");
                s = Regex.Replace(s, @"\b(Y|y)ou'll ", "$1ou will ");
                s = Regex.Replace(s, @"\b(H|h)e's ", "$1e is ");
                s = Regex.Replace(s, @"\b(S|s)he's ", "$1he is ");
                s = Regex.Replace(s, @"\b(W|w)e're ", "$1e are ");
                s = Regex.Replace(s, @"\bwon't ", "will not ");
                s = Regex.Replace(s, @"\bdon't ", "do not ");
                s = Regex.Replace(s, @"\bDon't ", "Do not ");
                s = Regex.Replace(s, @"\b(W|w)e're ", "$1e are ");
                s = Regex.Replace(s, @"\b(T|t)hey're ", "$1hey are ");
                s = Regex.Replace(s, @"\b(W|w)ho's ", "$1ho is ");
                s = Regex.Replace(s, @"\b(T|t)hat's ", "$1hat is ");
                s = Regex.Replace(s, @"\b(W|w)hat's ", "$1hat is ");
                s = Regex.Replace(s, @"\b(W|w)here's ", "$1here is ");
                s = Regex.Replace(s, @"\b(W|w)ho's ", "$1ho is ");
                s = Regex.Replace(s, @"\B'(C|c)ause ", "$1ecause "); // \b (word boundry) does not work with '

                s = FixEnglishIdioms(s);
            }
            return s;
        }

        private static string FixInvalidCarriageReturnLineFeedCharacters(string input)
        {
            // Fix new line chars (avoid "Specified value has invalid CRLF characters")
            // See https://github.com/SubtitleEdit/subtitleedit/issues/4589
            return string.Join(Environment.NewLine, input.SplitToLines()).Trim();
        }
    }
}
