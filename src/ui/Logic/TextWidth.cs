using Nikse.SubtitleEdit.Core.Common;
using System;
using System.Drawing;
using System.Linq;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Logic
{
    public static class TextWidth
    {
        public static int WidestLine(string text, string header, string styleName)
        {
            if (!AssaFontScaleRuns.HasSizeTags(text))
            {
                return HtmlUtil.RemoveHtmlTags(text ?? string.Empty, true).SplitToLines().Select(CalcPixelWidth).DefaultIfEmpty().Max();
            }

            var style = string.IsNullOrEmpty(header) ? null : AdvancedSubStationAlpha.GetSsaStyle(styleName, header);
            var size = style?.FontSize > 0 ? (double)style.FontSize : Configuration.Settings.General.MeasureFontSize;
            var scaleX = style?.ScaleX > 0 ? (double)style.ScaleX : 100;
            var width = AssaFontScaleRuns.GetLines(text, size, scaleX)
                .Max(line => line.Sum(run => CalcPixelWidth(HtmlUtil.RemoveHtmlTags(run.Text, true).Replace("\\h", " ")) * run.Scale));
            return (int)Math.Min(int.MaxValue, Math.Round(width));
        }

        public static int CalcPixelWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            using (var measureFont = new Font(Configuration.Settings.General.MeasureFontName, Configuration.Settings.General.MeasureFontSize, Configuration.Settings.General.MeasureFontBold ? FontStyle.Bold : FontStyle.Regular))
            {
                // MeasureString adds padding, se we'll calculate the length of 2x the text + 
                // padding, and substract the length of 1x the text + padding.
                // I.e. [testtest] - [test] = length of 'test' without padding.
                int measuredWidth = TextRenderer.MeasureText(text, measureFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                int measuredDoubleWidth = TextRenderer.MeasureText(text + text, measureFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                return measuredDoubleWidth - measuredWidth;
            }
        }
    }
}
