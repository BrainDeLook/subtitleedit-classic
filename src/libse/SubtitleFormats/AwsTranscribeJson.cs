using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Nikse.SubtitleEdit.Core.SubtitleFormats
{
    public class AwsTranscribeJson : SubtitleFormat
    {
        public override string Extension => ".json";

        public override string Name => "AWS Transcribe";

        public override string ToText(Subtitle subtitle, string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                title = "untitled";
            }
            var sb = new StringBuilder("{ \"jobName\": \"" + Json.EncodeJsonText(title) + "\", \"accountId\": \"0\", \"results\": { \"items\": [ ");
            for (var index = 0; index < subtitle.Paragraphs.Count; index++)
            {
                Paragraph p = subtitle.Paragraphs[index];
                if (index > 0)
                {
                    sb.Append(',');
                }

                sb.Append("{ \"start_time\":");
                sb.Append(p.StartTime.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.Append(", \"end_time\":");
                sb.Append(p.EndTime.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.Append(", \"alternatives\": [ { \"confidence\": \"1\", \"content\": \"");
                sb.Append(Json.EncodeJsonText(p.Text) + "\" } ]");
                sb.Append(",\"type\": \"pronunciation\"");
                sb.Append('}');
            }

            sb.Append("]}}");
            return sb.ToString().Trim();
        }

        public override void LoadSubtitle(Subtitle subtitle, List<string> lines, string fileName)
        {
            _errorCount = 0;

            var sb = new StringBuilder();
            foreach (string s in lines)
            {
                sb.Append(s);
            }

            var text = sb.ToString();
            if (!text.Contains("\"items\"") || !text.Contains("\"alternatives\"", StringComparison.Ordinal))
            {
                return;
            }

            var parser = new SeJsonParser();
            // Segment alternatives can also contain "items" arrays, with different words and timings.
            var results = ReadRootContainer(text, "results", '{');
            var primary = results == null ? null : ReadRootContainer(results, "items", '[');
            var items = primary == null ? null : parser.GetArrayElements(primary).Where(item => item.TrimStart().StartsWith('{')).ToList();
            if (items == null || items.Count == 0)
            {
                // No primary "results.items" (or no "results" object) - fall back to any "items" array.
                items = parser.GetArrayElementsByName(text, "items");
            }

            foreach (string json in items)
            {
                var start = parser.GetAllTagsByNameAsStrings(json, "start_time").FirstOrDefault();
                var end = parser.GetAllTagsByNameAsStrings(json, "end_time").FirstOrDefault();
                var content = parser.GetAllTagsByNameAsStrings(json, "content").FirstOrDefault();
                if (start != null && end != null && !string.IsNullOrEmpty(content))
                {
                    if (double.TryParse(start, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var startSeconds) &&
                        double.TryParse(end, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var endSeconds))
                    {
                        subtitle.Paragraphs.Add(new Paragraph(Json.DecodeJsonText(content), startSeconds * TimeCode.BaseUnit, endSeconds * TimeCode.BaseUnit));
                    }
                    else
                    {
                        _errorCount++;
                    }
                }
            }
            subtitle.Renumber();
        }

        private static string ReadRootContainer(string json, string name, char opening)
        {
            var depth = 0;
            var valueStart = -1;
            for (var index = 0; index < json.Length; index++)
            {
                var character = json[index];
                if (character == '"')
                {
                    var start = index + 1;
                    while (++index < json.Length && json[index] != '"')
                    {
                        if (json[index] == '\\')
                        {
                            index++;
                        }
                    }

                    if (index >= json.Length)
                    {
                        return null;
                    }

                    if (depth == 1 && valueStart < 0 && index - start == name.Length &&
                        string.CompareOrdinal(json, start, name, 0, name.Length) == 0)
                    {
                        var next = index + 1;
                        while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                        if (next < json.Length && json[next] == ':')
                        {
                            next++;
                            while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                            if (next < json.Length && json[next] == opening)
                            {
                                valueStart = next;
                            }
                        }
                    }
                }
                else if (character == '{' || character == '[')
                {
                    depth++;
                }
                else if (character == '}' || character == ']')
                {
                    depth--;
                    if (valueStart >= 0 && depth == 1)
                    {
                        return json.Substring(valueStart, index - valueStart + 1);
                    }
                }
            }

            return null;
        }
    }
}
