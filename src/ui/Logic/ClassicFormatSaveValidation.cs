using System;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;

namespace Nikse.SubtitleEdit.Logic
{
    public static class ClassicFormatSaveValidation
    {
        public static string TimeCodeError(Subtitle subtitle, SubtitleFormat format)
        {
            var maximum = Math.Min(format.MaxTimeCodeTotalMilliseconds, TimeCode.MaxSupportedTotalMilliseconds);
            var rows = subtitle.Paragraphs.Select((p, i) => new { Cue = p, Number = i + 1 }).Where(x =>
                double.IsNaN(x.Cue.StartTime.TotalMilliseconds) || double.IsNaN(x.Cue.EndTime.TotalMilliseconds) ||
                Math.Abs(x.Cue.StartTime.TotalMilliseconds) > maximum + 0.01 || Math.Abs(x.Cue.EndTime.TotalMilliseconds) > maximum + 0.01)
                .Select(x => x.Number).ToArray();
            if (rows.Length == 0) return string.Empty;
            return string.Format(ClassicLocalization.Text("{0}: время выходит за пределы {1}. Реплики: {2}.", "{0}: time codes exceed {1}. Cues: {2}."),
                format.FriendlyName, new TimeCode(maximum).ToString(), string.Join(", ", rows.Take(30)) + (rows.Length > 30 ? "…" : ""));
        }
    }
}
