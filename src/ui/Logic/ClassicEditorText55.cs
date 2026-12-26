using System;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Logic
{
    public static class ClassicEditorText55
    {
        // Attribute scanning is bounded to the opening font tag. Quotes in cue text cannot
        // accidentally become an attribute delimiter.
        public static string SetFontColor(string text, string color)
        {
            var tag = Regex.Match(text, @"^<font\b[^>]*>", RegexOptions.IgnoreCase);
            if (!tag.Success) return "<font color=\"" + color + "\">" + text + "</font>";
            var attribute = Regex.Match(tag.Value, @"\scolor\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+)", RegexOptions.IgnoreCase);
            if (attribute.Success)
            {
                var value = attribute.Value.Substring(attribute.Value.IndexOf('=') + 1).Trim().Trim('"', '\'');
                if (value.Equals(color, StringComparison.OrdinalIgnoreCase) && text.EndsWith("</font>", StringComparison.OrdinalIgnoreCase) && tag.Value.Remove(attribute.Index, attribute.Length).Equals("<font>", StringComparison.OrdinalIgnoreCase))
                    return text.Substring(tag.Length, text.Length - tag.Length - 7);
                return text.Remove(attribute.Index, attribute.Length).Insert(attribute.Index, " color=\"" + color + "\"");
            }
            return text.Insert(tag.Length - 1, " color=\"" + color + "\"");
        }
    }
}
