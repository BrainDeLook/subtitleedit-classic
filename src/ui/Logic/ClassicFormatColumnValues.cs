using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic
{
    // Stable 5.3 display semantics, without changing SE4's core/settings binary.
    public static class ClassicFormatColumnValues
    {
        private static readonly Regex Classes = new Regex(@"<c\.[\.a-zA-Z\d#_-]+>", RegexOptions.Compiled);
        private static readonly Regex Voices = new Regex(@"<v ([^<>\r\n]+)>", RegexOptions.Compiled);

        public static string WebVttClasses(string text)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in Classes.Matches(text ?? string.Empty))
                foreach (var name in match.Value.Substring(3, match.Length - 4).Split('.'))
                    if (name.Length > 0 && seen.Add(name)) names.Add(name);
            return string.Join(", ", names);
        }

        public static string WebVttVoice(string text)
        {
            return Voices.Match(text ?? string.Empty).Groups[1].Value.Trim();
        }

        public static IEnumerable<string> WebVttVoices(string text)
        {
            foreach (Match match in Voices.Matches(text ?? string.Empty))
            {
                var name = match.Groups[1].Value.Trim();
                if (name.Length > 0)
                {
                    yield return name;
                }
            }
        }

        public static string RenameWebVttVoice(string text, string from, string to) =>
            Voices.Replace(text ?? string.Empty, match => match.Groups[1].Value.Trim() == from ? $"<v {to}>" : match.Value);

        public static string Teletext(Paragraph paragraph, string text = null)
        {
            text = text ?? paragraph.Text ?? string.Empty;
            var alignment = string.Empty;
            if (text.StartsWith(@"{\an1}") || text.StartsWith(@"{\an4}") || text.StartsWith(@"{\an7}")) alignment = "L";
            else if (text.StartsWith(@"{\an3}") || text.StartsWith(@"{\an6}") || text.StartsWith(@"{\an9}")) alignment = "R";
            else if (text.StartsWith(@"{\an2}") || text.StartsWith(@"{\an5}") || text.StartsWith(@"{\an8}")) alignment = "C";
            return int.TryParse(paragraph.MarginV, out var row) && row >= 1 && row <= 23
                ? row.ToString(CultureInfo.InvariantCulture) + " " + (alignment.Length == 0 ? "C" : alignment)
                : alignment;
        }
    }
}
