using System;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic
{
    public static class ClassicQualityFix
    {
        // Work on a proposal. The editor owns history, committing and re-running QC.
        public static Paragraph Propose(Subtitle subtitle, ClassicLineError issue)
        {
            var index = subtitle.Paragraphs.FindIndex(p => p.Id == issue.Cue.Id);
            if (index < 0) return null;
            var current = subtitle.Paragraphs[index];
            var proposal = new Paragraph(current, false);
            var general = Configuration.Settings.General;
            var next = subtitle.GetParagraphOrDefault(index + 1);
            var previous = subtitle.GetParagraphOrDefault(index - 1);
            var limit = next == null ? TimeCode.MaxTimeTotalMilliseconds : next.StartTime.TotalMilliseconds - general.MinimumMillisecondsBetweenLines;
            switch (issue.Type)
            {
                case ClassicLineErrorType.TooManyLines:
                case ClassicLineErrorType.LineTooLong:
                case ClassicLineErrorType.LineTooWide:
                    proposal.Text = Utilities.AutoBreakLine(current.Text);
                    break;
                case ClassicLineErrorType.TooShort:
                case ClassicLineErrorType.ReadingSpeed:
                case ClassicLineErrorType.WordsPerMinute:
                    var duration = (double)general.SubtitleMinimumDisplayMilliseconds;
                    if (issue.Type == ClassicLineErrorType.ReadingSpeed)
                        duration = (double)current.Text.CountCharacters(true) * 1000 / general.SubtitleMaximumCharactersPerSeconds;
                    else if (issue.Type == ClassicLineErrorType.WordsPerMinute)
                        duration = current.DurationTotalMilliseconds * current.WordsPerMinute / general.SubtitleMaximumWordsPerMinute;
                    proposal.EndTime.TotalMilliseconds = Math.Round(Math.Min(limit, current.StartTime.TotalMilliseconds + Math.Max(current.DurationTotalMilliseconds, duration)));
                    break;
                case ClassicLineErrorType.TooLong:
                    proposal.EndTime.TotalMilliseconds = Math.Round(Math.Min(current.EndTime.TotalMilliseconds, current.StartTime.TotalMilliseconds + general.SubtitleMaximumDisplayMilliseconds));
                    break;
                case ClassicLineErrorType.Overlap:
                case ClassicLineErrorType.GapTooShort:
                    if (previous != null && previous.EndTime.TotalMilliseconds + general.MinimumMillisecondsBetweenLines > current.StartTime.TotalMilliseconds)
                        proposal.StartTime.TotalMilliseconds = Math.Round(previous.EndTime.TotalMilliseconds + general.MinimumMillisecondsBetweenLines);
                    if (next != null && current.EndTime.TotalMilliseconds > limit) proposal.EndTime.TotalMilliseconds = Math.Round(limit);
                    break;
                default: return null;
            }
            if (proposal.StartTime.TotalMilliseconds < 0 || proposal.EndTime.TotalMilliseconds <= proposal.StartTime.TotalMilliseconds ||
                proposal.EndTime.TotalMilliseconds > TimeCode.MaxTimeTotalMilliseconds) return null;
            if (proposal.Text == current.Text && proposal.StartTime.TotalMilliseconds == current.StartTime.TotalMilliseconds &&
                proposal.EndTime.TotalMilliseconds == current.EndTime.TotalMilliseconds) return null;
            // An extension must never shorten a cue to make space for an unrelated neighbour.
            if ((issue.Type == ClassicLineErrorType.TooShort || issue.Type == ClassicLineErrorType.ReadingSpeed || issue.Type == ClassicLineErrorType.WordsPerMinute) &&
                proposal.DurationTotalMilliseconds <= current.DurationTotalMilliseconds) return null;
            return proposal;
        }
    }
}
