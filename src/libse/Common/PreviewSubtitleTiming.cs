using System;
namespace Nikse.SubtitleEdit.Core.Common
{
    public static class PreviewSubtitleTiming
    {
        // Only apply to temporary copies: ASS precision is one centisecond.
        public static void Normalize(Subtitle subtitle, double offsetMilliseconds = 0, double factor = 1, double endMilliseconds = double.MaxValue)
        {
            for (var i = subtitle.Paragraphs.Count - 1; i >= 0; i--)
            {
                var p = subtitle.Paragraphs[i];
                if (!p.EndTime.IsMaxTime && (p.EndTime.TotalMilliseconds <= p.StartTime.TotalMilliseconds || p.EndTime.TotalMilliseconds <= offsetMilliseconds) || p.StartTime.TotalMilliseconds >= endMilliseconds)
                { subtitle.Paragraphs.RemoveAt(i); continue; }
                var start = Math.Floor(Math.Max(0, (p.StartTime.TotalMilliseconds - offsetMilliseconds) * factor) / 10 + .000001) * 10;
                var end = p.EndTime.IsMaxTime ? p.EndTime.TotalMilliseconds : Math.Max(start + 10, Math.Ceiling((Math.Min(p.EndTime.TotalMilliseconds, endMilliseconds) - offsetMilliseconds) * factor / 10 - .000001) * 10);
                if (start == p.StartTime.TotalMilliseconds && end == p.EndTime.TotalMilliseconds) continue;
                var copy = new Paragraph(p, false);
                copy.StartTime.TotalMilliseconds = start;
                copy.EndTime.TotalMilliseconds = end;
                subtitle.Paragraphs[i] = copy;
            }
        }
    }
}
