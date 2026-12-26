using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed partial class SubtitleListView
    {
        private static readonly char[] LineBreakCharacters = { '\r', '\n', '\u2028' };

        private ToolTip _syntaxCellToolTip;
        private ListViewItem.ListViewSubItem _hoveredSyntaxCell;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = HitTest(e.Location);
            SetHoverSelection(!Focused && hit.Item?.Selected == true ? hit.Item.Index : -1);
            if (hit.SubItem == _hoveredSyntaxCell)
            {
                return;
            }

            _hoveredSyntaxCell = hit.SubItem;
            _syntaxCellToolTip?.Hide(this);
            var column = hit.Item?.SubItems.IndexOf(hit.SubItem) ?? -1;
            var details = GetSyntaxCellDetails(hit.Item, column);
            if (details.Length > 0)
            {
                _syntaxCellToolTip ??= new ToolTip();
            }

            _syntaxCellToolTip?.SetToolTip(this, details);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoveredSyntaxCell = null;
            _syntaxCellToolTip?.Hide(this);
            _syntaxCellToolTip?.SetToolTip(this, string.Empty);
            SetHoverSelection(-1);
            base.OnMouseLeave(e);
        }

        internal string GetSyntaxCellDetails(ListViewItem item, int column)
        {
            if (_settings == null || !(item?.Tag is Paragraph cue) || column < 0 || column >= SubtitleColumns.Count || column >= item.SubItems.Count)
            {
                return string.Empty;
            }

            var cell = item.SubItems[column];
            var isWarning = cell.BackColor == _settings.Tools.ListViewSyntaxErrorColor && cell.BackColor != BackColor;
            var kind = SubtitleColumns[column];
            var rules = _settings.General;
            var switches = _settings.Tools;
            if (kind == SubtitleColumn.Start || kind == SubtitleColumn.End || kind == SubtitleColumn.Gap)
            {
                var previous = kind == SubtitleColumn.Start;
                var nextIndex = item.Index + (previous ? -1 : 1);
                if ((!isWarning && cell.BackColor != Color.Khaki) || !IsValidIndex(nextIndex) || !(Items[nextIndex].Tag is Paragraph neighbour))
                {
                    return string.Empty;
                }

                var before = previous ? neighbour : cue;
                var after = previous ? cue : neighbour;
                if (GetGapSyntaxColor(before, after, kind == SubtitleColumn.Gap) != cell.BackColor)
                {
                    return string.Empty;
                }

                var gap = after.StartTime.TotalMilliseconds - before.EndTime.TotalMilliseconds;
                var direction = previous ? ClassicLocalization.Text("С предыдущей репликой", "With the previous cue")
                    : ClassicLocalization.Text("Со следующей репликой", "With the next cue");
                if (cell.BackColor == Color.Khaki && !isWarning)
                {
                    return string.Format(ClassicLocalization.Text("Зазор в выбранном диапазоне ({0:0.###} мс)", "Gap in the configured range ({0:0.###} ms)"), gap);
                }

                return gap < 0
                    ? Detail(ClassicLineErrorType.Overlap, $"{direction}, {-gap:0.###} ms")
                    : Detail(ClassicLineErrorType.GapTooShort, $"{gap:0.###} < {rules.MinimumMillisecondsBetweenLines} ms");
            }

            if (!isWarning)
            {
                return string.Empty;
            }

            var details = new List<string>();
            if (kind == SubtitleColumn.Duration || kind == SubtitleColumn.CharactersPerSeconds)
            {
                var duration = cue.DurationTotalMilliseconds;
                var cps = cue.GetCharactersPerSecond();
                if ((kind == SubtitleColumn.CharactersPerSeconds || ColumnIndexCps < 0) && switches.ListViewSyntaxColorDurationSmall &&
                    !cue.StartTime.IsMaxTime && cps > rules.SubtitleMaximumCharactersPerSeconds)
                {
                    details.Add(Detail(ClassicLineErrorType.ReadingSpeed, $"{cps:0.##} > {rules.SubtitleMaximumCharactersPerSeconds}"));
                }

                if (kind == SubtitleColumn.Duration)
                {
                    if (ClassicErrorReport.HasZeroDuration(cue))
                    {
                        details.Add(Detail(ClassicLineErrorType.ZeroDuration, $"{duration:0.###} ms"));
                    }
                    else if (switches.ListViewSyntaxColorDurationSmall && !cue.StartTime.IsMaxTime && duration < rules.SubtitleMinimumDisplayMilliseconds)
                    {
                        details.Add(Detail(ClassicLineErrorType.TooShort, $"{duration:0.###} < {rules.SubtitleMinimumDisplayMilliseconds} ms"));
                    }

                    if (switches.ListViewSyntaxColorDurationBig && duration > rules.SubtitleMaximumDisplayMilliseconds)
                    {
                        details.Add(Detail(ClassicLineErrorType.TooLong, $"{duration:0.###} > {rules.SubtitleMaximumDisplayMilliseconds} ms"));
                    }
                }
            }
            else if (kind == SubtitleColumn.WordsPerMinute && cue.WordsPerMinute > rules.SubtitleMaximumWordsPerMinute)
            {
                details.Add(Detail(ClassicLineErrorType.WordsPerMinute, $"{cue.WordsPerMinute:0.##} > {rules.SubtitleMaximumWordsPerMinute}"));
            }
            else if (kind == SubtitleColumn.Text)
            {
                var custom = ClassicCustomErrorRules.Match(cue.Text);
                if (custom != null)
                {
                    details.Add(Detail(ClassicLineErrorType.CustomRule, custom));
                }

                if (switches.ListViewSyntaxMoreThanXLines && cue.NumberOfLines > rules.MaxNumberOfLines)
                {
                    details.Add(Detail(ClassicLineErrorType.TooManyLines, $"{cue.NumberOfLines} > {rules.MaxNumberOfLines}"));
                }

                var plainText = HtmlUtil.RemoveHtmlTags(cue.Text, true);
                foreach (var (type, detail) in ClassicErrorReport.TextQuality(plainText, FlagAsterisk))
                {
                    details.Add(Detail(type, detail));
                }

                if (switches.ListViewSyntaxColorLongLines)
                {
                    var longest = plainText.IndexOfAny(LineBreakCharacters) < 0
                        ? plainText.CountCharacters(false)
                        : plainText.SplitToLines().Max(line => line.CountCharacters(false));
                    if (longest > rules.SubtitleLineMaximumLength)
                    {
                        details.Add(Detail(ClassicLineErrorType.LineTooLong, $"{longest} > {rules.SubtitleLineMaximumLength}"));
                    }
                }

                if (switches.ListViewSyntaxColorWideLines)
                {
                    var widest = TextWidth.WidestLine(cue.Text, _assFilterDocument?.Header, cue.Extra);
                    if (widest > rules.SubtitleLineMaximumPixelWidth)
                    {
                        details.Add(Detail(ClassicLineErrorType.LineTooWide, $"{widest} > {rules.SubtitleLineMaximumPixelWidth} px"));
                    }
                }
            }
            else if ((kind == SubtitleColumn.ShotIn || kind == SubtitleColumn.ShotOut) && cell.Text.Length > 0)
            {
                var title = kind == SubtitleColumn.ShotIn
                    ? ClassicLocalization.Text("Начало слишком близко к смене плана", "Start too close to a shot change")
                    : ClassicLocalization.Text("Конец слишком близко к смене плана", "End too close to a shot change");
                var unit = _gridShotFrames ? ClassicLocalization.Text("кадр.", "frames") : ClassicLocalization.Text("мс", "ms");
                details.Add($"{title} ({cell.Text} {unit})");
            }

            return string.Join(Environment.NewLine, details);

            string Detail(ClassicLineErrorType type, string value) => $"{ClassicErrorReport.Label(type)} ({value})";
        }
    }
}
