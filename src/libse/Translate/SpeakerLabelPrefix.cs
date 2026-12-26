using System;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Translate
{
    public static class SpeakerLabelPrefix
    {
        private static readonly Regex Label = new Regex(
            @"\A[\p{Zs}\t]*(?:\([\p{Zs}\t]*(?<number>speaker[ _-]*[0-9]+)[\p{Zs}\t]*\)(?:[\p{Zs}\t]*:)?|\[[\p{Zs}\t]*(?<number>speaker[ _-]*[0-9]+)[\p{Zs}\t]*\](?:[\p{Zs}\t]*:)?|(?<number>speaker[ _-]*[0-9]+)[\p{Zs}\t]*:)[\p{Zs}\t]*",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool TrySplit(string text, out string label, out string dialogue)
        {
            var match = Label.Match(text ?? string.Empty);
            label = match.Value;
            dialogue = match.Success ? text.Substring(match.Length) : text ?? string.Empty;
            return match.Success;
        }

        internal static string SpeakerNumber(string text, out bool startsDialogue)
        {
            var match = Label.Match(text);
            var number = match.Success ? match.Groups["number"].Value.Substring("speaker".Length).TrimStart(' ', '_', '-', '0') : null;
            var offset = match.Length;
            startsDialogue = offset < text.Length && "-–—−".IndexOf(text[offset]) >= 0 &&
                (offset + 1 == text.Length || char.IsWhiteSpace(text[offset + 1]) || text[offset] is '–' or '—');
            return number == string.Empty ? "0" : number;
        }
    }
}
