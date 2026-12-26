using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Common
{
    public class UnknownFormatImporterCsv
    {
        public class CsvLine
        {
            public string Start { get; set; }
            public string End { get; set; }
            public string Duration { get; set; }
            public string Text { get; set; }
            public string Character { get; set; }
            public bool Play { get; set; }
        }

        private readonly List<string> _startNames = new List<string> { "start", "start time", "in", "begin", "starttime", "start_time", "starttime", "startmillis", "start_millis", "startms", "start_ms", "startms", "startmilliseconds", "start_millisesonds", "startmilliseconds", "from", "fromtime", "from_ms", "fromms", "frommilliseconds", "from_milliseconds", "tc-in", "tc in", "show", "timecode", "timecode in", "start time (hh:mm:ss:ff)", "start time in milliseconds", "start tc", "start-tc", "tc start", "tc-start" };
        private readonly List<string> _endNames = new List<string> { "end", "end time", "out", "stop", "endtime", "end_time", "endtime", "endmillis", "end_millis", "endms", "end_ms", "endmilliseconds", "end_millisesonds", "endmilliseconds", "to", "totime", "to_ms", "toms", "tomilliseconds", "to_milliseconds", "tc-out", "tc out", "hide", "timecode out", "end time (hh:mm:ss:ff)", "end time in milliseconds", "end tc", "end-tc", "tc end", "tc-end" };
        private readonly List<string> _durationNames = new List<string> { "duration", "durationms", "dur" };
        private readonly List<string> _textNames = new List<string> { "text", "content", "value", "caption", "sentence", "dialog", "dialogue" };
        private readonly List<string> _characterNames = new List<string> { "speaker", "voice", "character", "role", "name", "actor", "rolle", "character name", "sprecher" };

        public Subtitle AutoGuessImport(List<string> lines)
        {
            if (lines == null || lines.Count < 2)
            {
                return new Subtitle();
            }

            if (string.IsNullOrWhiteSpace(lines[0]) || lines[0].Trim() == "Dialogue List,,")
            {
                // On a copy: the caller (UnknownFormatImporter) keeps using the list it passed in
                // for the other parsers when this one finds nothing, and dropping a line from
                // under it lost a subtitle.
                lines = new List<string>(lines);
                lines.RemoveAt(0);
            }

            if (lines.Count < 2)
            {
                return new Subtitle();
            }

            var commentHeaderIndex = FindCommentHeader(lines);
            if (commentHeaderIndex >= 0)
            {
                lines = lines.GetRange(commentHeaderIndex, lines.Count - commentHeaderIndex);
                lines[0] = lines[0].TrimStart().Substring(1);
            }

            var separator = commentHeaderIndex >= 0 ? ',' : DetectSeparator(lines);

            // Split the header exactly like the data rows (quote-aware) and trim each cell:
            // a naive Split broke on a quoted separator inside a header name - skewing every
            // column index - and an unpadded "Start, End, Text" failed to match at all.
            var headers = CsvUtil.CsvSplitLines(new List<string> { lines[0] }, separator)
                .FirstOrDefault()?
                .Select(p => p.Trim().Trim('"').ToLowerInvariant())
                .ToList() ?? new List<string>();
            if (commentHeaderIndex >= 0 && headers.Contains("position") && headers.Contains("comment"))
            {
                headers[headers.IndexOf("position")] = "start";
                headers[headers.IndexOf("comment")] = "text";
            }

            if (!HasValidHeader(headers))
            {
                return new Subtitle();
            }

            var csvLines = ReadCsvLines(headers, lines, separator);
            ConvertPlainNumberTimes(csvLines);

            var subtitle = MakeSubtitle(csvLines);

            return subtitle;
        }

        internal static Subtitle ImportUnlabelledRows(IEnumerable<string> lines, bool integerTimes, bool useFrames)
        {
            var subtitle = new Subtitle();
            foreach (var fields in CsvUtil.CsvSplitLinesLazy(lines, ','))
            {
                if (fields.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                Paragraph cue;
                if (integerTimes && fields.Count == 3 &&
                    int.TryParse(fields[0], out var first) && int.TryParse(fields[1], out var last) &&
                    first >= 0 && last > first)
                {
                    var start = useFrames ? SubtitleFormat.FramesToMilliseconds(first) : first;
                    var end = useFrames ? SubtitleFormat.FramesToMilliseconds(last) : last;
                    cue = new Paragraph(fields[2].Replace("|", Environment.NewLine).Trim(), start, end);
                }
                else if (!integerTimes && fields.Count == 6 && int.TryParse(fields[0], out _) &&
                         bool.TryParse(fields[5], out var play) && fields[1].Contains(':') && fields[2].Contains(':'))
                {
                    var start = UnknownFormatImporterXml.TryParseTime(fields[1]);
                    var end = UnknownFormatImporterXml.TryParseTime(fields[2]);
                    if (!start.HasValue || !end.HasValue || end <= start)
                    {
                        return null;
                    }

                    cue = new Paragraph(fields[4].Trim(), start.Value, end.Value)
                    {
                        Actor = fields[3],
                        Effect = play ? "True" : "False",
                    };
                }
                else
                {
                    return null;
                }

                subtitle.Paragraphs.Add(cue);
            }

            if (subtitle.Paragraphs.Count < 2)
            {
                return null;
            }

            subtitle.Renumber();
            return subtitle;
        }

        private static readonly Regex NumberedLineHeader = new Regex(@"^line [1-9][0-9]*$", RegexOptions.Compiled);
        private static readonly Regex PlainNumberRegex = new Regex(@"^\d+([.,]\d+)?$", RegexOptions.Compiled);
        private static readonly Regex NumberSyntaxRegex = new Regex(@"\A[+-]?(?:[0-9]+(?:[.,][0-9]*)?|[.,][0-9]+)(?:[eE][+-]?[0-9]+)?\z", RegexOptions.Compiled);
        private static readonly string[] StartMillisecondNames = { "startmillis", "start_millis", "startms", "start_ms", "startmilliseconds", "start_millisesonds", "start time in milliseconds", "from_ms", "fromms", "frommilliseconds", "from_milliseconds" };
        private static readonly string[] EndMillisecondNames = { "endmillis", "end_millis", "endms", "end_ms", "endmilliseconds", "end_millisesonds", "end time in milliseconds", "to_ms", "toms", "tomilliseconds", "to_milliseconds" };
        private static readonly string[] DurationMillisecondNames = { "durationms" };

        /// <summary>
        /// Start/end/duration given as plain numbers ("1.5", "1,5", "1500") instead of time codes.
        /// Decimals are seconds; whole numbers are milliseconds when they would make cues last
        /// over 100 seconds on average, otherwise seconds. Columns already converted from an
        /// "_ms" header are time codes and leave this alone.
        /// </summary>
        private static void ConvertPlainNumberTimes(List<CsvLine> csvLines)
        {
            var values = csvLines.SelectMany(l => new[] { l.Start, l.End, l.Duration }).Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
            if (values.Count == 0 || !values.All(v => PlainNumberRegex.IsMatch(v.Trim())))
            {
                return;
            }

            var factor = 1000.0;
            if (!values.Any(v => v.IndexOf('.') >= 0 || v.IndexOf(',') >= 0))
            {
                var durations = new List<double>();
                foreach (var l in csvLines)
                {
                    if (TryParseNumber(l.Duration, out var d))
                    {
                        durations.Add(d);
                    }
                    else if (TryParseNumber(l.Start, out var s) && TryParseNumber(l.End, out var e))
                    {
                        durations.Add(e - s);
                    }
                }

                if (durations.Count > 0 && durations.Average() > 100)
                {
                    factor = 1;
                }
            }

            csvLines.RemoveAll(line => ExceedsTimeLimit(line.Start, factor) ||
                                       ExceedsTimeLimit(line.End, factor) ||
                                       ExceedsTimeLimit(line.Duration, factor));
            foreach (var l in csvLines)
            {
                l.Start = ConvertNumber(l.Start, factor);
                l.End = ConvertNumber(l.End, factor);
                l.Duration = ConvertNumber(l.Duration, factor);
            }
        }

        private static bool ExceedsTimeLimit(string value, double factor)
        {
            return TryParseNumber(value, out var number) && Math.Abs(number * factor) > TimeCode.MaxSupportedTotalMilliseconds;
        }

        private static bool TryParseNumber(string value, out double number)
        {
            number = 0;
            return !string.IsNullOrWhiteSpace(value) &&
                   double.TryParse(value.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        }

        private static string ConvertNumber(string value, double factor)
        {
            return TryParseNumber(value, out var number) ? new TimeCode(number * factor).ToString(false) : value;
        }

        private Subtitle MakeSubtitle(List<CsvLine> csvLines)
        {
            var isStartTimeFrames = DetectIsFrames(csvLines.Select(p => p.Start).ToList());
            var isEndTimeFrames = DetectIsFrames(csvLines.Select(p => p.End).ToList());
            var isDurationFrames = DetectIsFrames(csvLines.Select(p => p.Duration).ToList());
            FixStartTimeWithoutMs(csvLines, isStartTimeFrames);

            var subtitle = new Subtitle();
            foreach (var csvLine in csvLines)
            {
                double start;
                double end;
                double duration;
                var text = csvLine.Text ?? string.Empty;
                var character = csvLine.Character ?? string.Empty;
                var startText = csvLine.Start ?? string.Empty;
                var endText = csvLine.End ?? string.Empty;
                var durationText = csvLine.Duration ?? string.Empty;

                if (isStartTimeFrames)
                {
                    start = TimeCode.ParseHHMMSSFFToMilliseconds(startText);
                }
                else
                {
                    start = TimeCode.ParseToMilliseconds(startText);
                }

                if (isEndTimeFrames)
                {
                    end = TimeCode.ParseHHMMSSFFToMilliseconds(endText);
                }
                else
                {
                    end = TimeCode.ParseToMilliseconds(endText);
                }

                if (isDurationFrames)
                {
                    duration = TimeCode.ParseHHMMSSFFToMilliseconds(durationText);
                }
                else
                {
                    duration = TimeCode.ParseToMilliseconds(durationText);
                }

                if (duration > 0 && end == 0)
                {
                    end = start + duration;
                    if (end > TimeCode.MaxSupportedTotalMilliseconds)
                    {
                        continue;
                    }
                }

                var paragraph = new Paragraph(text.Trim(), start, end)
                {
                    Actor = character.Trim(),
                };

                subtitle.Paragraphs.Add(paragraph);
            }

            subtitle.RemoveEmptyLines();
            subtitle.Renumber();

            var isAllEndTimesZero = subtitle.Paragraphs.All(p => Math.Abs(p.EndTime.TotalMilliseconds) < 0.01);
            if (isAllEndTimesZero)
            {
                subtitle.RecalculateDisplayTimes(Configuration.Settings.General.SubtitleMaximumCharactersPerSeconds, null, Configuration.Settings.General.SubtitleOptimalCharactersPerSeconds);
            }

            return subtitle;
        }

        private void FixStartTimeWithoutMs(List<CsvLine> csvLines, bool isStartTimeFrames)
        {
            var isEndTimeNull = csvLines.All(p => string.IsNullOrEmpty(p.End));
            if (isStartTimeFrames || !isEndTimeNull)
            {
                return;
            }

            var isStartTimeThreePart = csvLines.All(p => p.Start != null && p.Start.Split(TimeCode.TimeSplitChars, StringSplitOptions.RemoveEmptyEntries).Length == 3);
            if (!isStartTimeThreePart)
            {
                return;
            }

            var lengthsOfLastTimePart = csvLines.Select(p => p.Start.Split(TimeCode.TimeSplitChars, StringSplitOptions.RemoveEmptyEntries).Last().Length).ToList();
            if (!lengthsOfLastTimePart.All(p => p == 2))
            {
                return;
            }

            var startGaps = GetGaps(csvLines.Select(p => p.Start).ToArray());
            var avarageStartGap = startGaps.Sum() / startGaps.Length;
            var avarageTextLength = csvLines.Select(p => p.Text.Length).Sum() / csvLines.Count;
            if (avarageStartGap >= 500 || avarageTextLength <= 90)
            {
                return;
            }

            foreach (var line in csvLines)
            {
                line.Start += ":000";
            }
        }

        private double[] GetGaps(string[] strings)
        {
            var gaps = new List<double>();
            for (var i = 1; i < strings.Length; i++)
            {
                var start = TimeCode.ParseToMilliseconds(strings[i - 1]);
                var end = TimeCode.ParseToMilliseconds(strings[i]);
                gaps.Add(end - start);
            }

            return gaps.ToArray();
        }

        private bool DetectIsFrames(List<string> toList)
        {
            foreach (var s in toList)
            {
                if (s == null)
                {
                    return false;
                }

                var parts = s.Split(TimeCode.TimeSplitChars, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 4 || parts[3].Trim().Length != 2)
                {
                    return false;
                }
            }

            return true;
        }

        private List<CsvLine> ReadCsvLines(List<string> headers, List<string> lines, char separator)
        {
            var startIndex = headers.IndexOf(_startNames.FirstOrDefault(headers.Contains));
            var endIndex = headers.IndexOf(_endNames.FirstOrDefault(headers.Contains));
            var durationIndex = headers.IndexOf(_durationNames.FirstOrDefault(headers.Contains));
            var textIndex = headers.IndexOf(_textNames.FirstOrDefault(headers.Contains));
            var lineIndexes = textIndex < 0 && headers.Contains("line 1")
                ? headers.Select((header, index) => (header, index))
                    .Where(column => NumberedLineHeader.IsMatch(column.header))
                    .Select(column => column.index)
                    .ToList()
                : new List<int>();
            var characterIndex = headers.IndexOf(_characterNames.FirstOrDefault(headers.Contains));
            var isHeader = true;
            var csvLines = new List<CsvLine>();
            var linesArray = CsvUtil.CsvSplitLines(lines, separator);
            var startIsMilliseconds = startIndex >= 0 && StartMillisecondNames.Contains(headers[startIndex]);
            var endIsMilliseconds = endIndex >= 0 && EndMillisecondNames.Contains(headers[endIndex]);
            var durationIsMilliseconds = durationIndex >= 0 && DurationMillisecondNames.Contains(headers[durationIndex]);

            foreach (var fields in linesArray)
            {
                if (isHeader)
                {
                    isHeader = false;
                    continue;
                }

                if (!TryReadTimeField(fields, startIndex, startIsMilliseconds, out var start) ||
                    !TryReadTimeField(fields, endIndex, endIsMilliseconds, out var end) ||
                    !TryReadTimeField(fields, durationIndex, durationIsMilliseconds, out var duration))
                {
                    continue;
                }

                var csvLine = new CsvLine { Start = start, End = end, Duration = duration };
                if (textIndex >= 0 && textIndex < fields.Count)
                {
                    csvLine.Text = fields[textIndex];
                }

                if (lineIndexes.Count > 0)
                {
                    csvLine.Text = string.Join(Environment.NewLine, lineIndexes
                        .Where(index => index < fields.Count && !string.IsNullOrWhiteSpace(fields[index]))
                        .Select(index => fields[index]));
                }

                if (characterIndex >= 0 && characterIndex < fields.Count)
                {
                    csvLine.Character = fields[characterIndex];
                }

                csvLines.Add(csvLine);
            }

            return csvLines;
        }

        private static bool TryReadTimeField(List<string> fields, int index, bool isMilliseconds, out string value)
        {
            value = index >= 0 && index < fields.Count ? fields[index] : null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return true;
            }

            if (!TryParseNumber(value, out var number))
            {
                // .NET Framework reports overflowing numbers as a parse failure. Preserve
                // unrecognized time formats so the caller can still import their text.
                return !NumberSyntaxRegex.IsMatch(value.Trim()) && !TimeCode.IsOutOfRangeTimeCode(value);
            }

            if (!(Math.Abs(number) <= TimeCode.MaxSupportedTotalMilliseconds))
            {
                return false;
            }

            if (isMilliseconds && !value.Contains(',') && !value.Contains('.'))
            {
                value = new TimeCode(number).ToString(false);
            }

            return true;
        }

        private bool HasValidHeader(List<string> headers)
        {
            var hits = 0;
            foreach (var header in headers)
            {
                if (_startNames.Contains(header))
                {
                    hits++;
                }
                else if (_endNames.Contains(header))
                {
                    hits++;
                }
                else if (_durationNames.Contains(header))
                {
                    hits++;
                }
                else if (_textNames.Contains(header))
                {
                    hits++;
                }
                else if (_characterNames.Contains(header))
                {
                    hits++;
                }
            }

            return hits >= 2;
        }

        private static int FindCommentHeader(List<string> lines)
        {
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index].TrimStart();
                if (line.Length == 0)
                {
                    continue;
                }

                if (!line.StartsWith('#'))
                {
                    break;
                }

                // Position and duration columns identify marker lists whose CSV header
                // is part of the introductory comment block.
                var fields = CsvUtil.CsvSplitLinesLazy(new[] { line.Substring(1) }, ',').FirstOrDefault();
                if (fields != null && HasField("Position") && HasField("Duration") && HasField("Comment"))
                {
                    return index;
                }

                bool HasField(string name) => fields.Any(field => field.Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
            }

            return -1;
        }

        private static char DetectSeparator(List<string> lines)
        {
            const char defaultSeparator = ',';
            char[] potentialSeparators = { defaultSeparator, ';', '\t' };

            if (lines == null || lines.Count < 2)
            {
                return defaultSeparator;
            }

            var noSpaceLines = lines.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            foreach (var separator in potentialSeparators)
            {
                var rows = CsvUtil.CsvSplitLinesLazy(noSpaceLines, separator).Take(2).ToList();
                if (rows.Count == 2 && rows[0].Count > 1 && rows[1].Count == rows[0].Count)
                {
                    return separator;
                }
            }

            return defaultSeparator;
        }
    }
}
