using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Nikse.SubtitleEdit.Logic
{
    public enum ClassicTeletextHorizontalAlignment { Left = 1, Center = 2, Right = 3 }

    // An accepted dialog edit: validate numeric input here, then apply the same typed operation
    // to every selected cue. Row changes and the ASS anchor must travel together.
    public sealed class ClassicTeletextAlignment
    {
        private static readonly Regex Alignment = new Regex(@"\\an([1-9])(?!\d)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        public bool SetRow { get; }
        public int Row { get; }
        public bool ShiftRows { get; }
        public int Shift { get; }
        public bool ReplaceRows { get; }
        public int ReplaceFrom { get; }
        public int ReplaceTo { get; }
        public bool SetHorizontalAlignment { get; }
        public ClassicTeletextHorizontalAlignment HorizontalAlignment { get; }

        public ClassicTeletextAlignment(bool setRow, int row, bool shiftRows, int shift,
            bool replaceRows, int replaceFrom, int replaceTo,
            bool setHorizontalAlignment, ClassicTeletextHorizontalAlignment horizontalAlignment)
        {
            if (row < 1 || row > 23) throw new ArgumentOutOfRangeException(nameof(row));
            if (shift < -22 || shift > 22) throw new ArgumentOutOfRangeException(nameof(shift));
            if (replaceFrom < 1 || replaceFrom > 23) throw new ArgumentOutOfRangeException(nameof(replaceFrom));
            if (replaceTo < 1 || replaceTo > 23) throw new ArgumentOutOfRangeException(nameof(replaceTo));
            if (!Enum.IsDefined(typeof(ClassicTeletextHorizontalAlignment), horizontalAlignment)) throw new ArgumentOutOfRangeException(nameof(horizontalAlignment));
            SetRow = setRow; Row = row; ShiftRows = shiftRows; Shift = shift;
            ReplaceRows = replaceRows; ReplaceFrom = replaceFrom; ReplaceTo = replaceTo;
            SetHorizontalAlignment = setHorizontalAlignment; HorizontalAlignment = horizontalAlignment;
        }

        public static ClassicTeletextHorizontalAlignment GetHorizontalAlignment(string text)
        {
            var match = Alignment.Match(text ?? string.Empty);
            return match.Success
                ? (ClassicTeletextHorizontalAlignment)(((match.Groups[1].Value[0] - '1') % 3) + 1)
                : ClassicTeletextHorizontalAlignment.Center;
        }

        public bool Apply(Paragraph paragraph)
        {
            var oldText = paragraph.Text;
            var oldMargin = paragraph.MarginV;
            var text = oldText ?? string.Empty;
            var hasRow = int.TryParse(oldMargin, NumberStyles.Integer, CultureInfo.InvariantCulture, out var row) && row >= 1 && row <= 23;
            var rowChanged = false;
            if (SetRow) { row = Row; hasRow = true; rowChanged = true; }
            if (ShiftRows && Shift != 0 && hasRow) { row = Math.Max(1, Math.Min(23, row + Shift)); rowChanged = true; }
            if (ReplaceRows && ReplaceFrom != ReplaceTo && hasRow && row == ReplaceFrom) { row = ReplaceTo; rowChanged = true; }

            var match = Alignment.Match(text);
            var alignment = match.Success ? match.Groups[1].Value[0] - '0' : 2;
            var column = SetHorizontalAlignment ? (int)HorizontalAlignment : (alignment - 1) % 3 + 1;
            var band = rowChanged ? Ebu.GetVerticalAlignmentBand(row, 23) : (alignment - 1) / 3;
            if (rowChanged || SetHorizontalAlignment)
            {
                text = HtmlUtil.RemoveAssAlignmentTags(text);
                if (text.Length > 0)
                {
                    var tag = "\\an" + (band * 3 + column).ToString(CultureInfo.InvariantCulture);
                    text = text.StartsWith("{\\", StringComparison.Ordinal)
                        ? text.Insert(1, tag)
                        : "{" + tag + "}" + text;
                }
            }
            if (rowChanged) paragraph.MarginV = row.ToString(CultureInfo.InvariantCulture);
            if (rowChanged || SetHorizontalAlignment) paragraph.Text = text;
            return paragraph.Text != oldText || paragraph.MarginV != oldMargin;
        }
    }
}
