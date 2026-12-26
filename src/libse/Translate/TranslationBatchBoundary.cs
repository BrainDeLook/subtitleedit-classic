using System;
using System.Collections.Generic;
using System.Linq;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Core.Translate
{
    public static class TranslationBatchBoundary
    {
        private const double PreferredMinShare = 0.9;
        private const double PreferredPauseMs = 30000;

        public static int ChooseCount(IReadOnlyList<Paragraph> paragraphs, int start, int maximumCount)
        {
            var count = Math.Min(maximumCount, paragraphs.Count - start);
            if (count < 2 || start + count >= paragraphs.Count) return count;

            var cut = FindPreferredCut(paragraphs, start, count);
            if (cut == 0) return count;

            var sizes = paragraphs.Skip(start).Take(count).Select(p => Utilities.UrlEncodeLength(p.Text)).ToArray();
            return KeepsContext(sizes.Take(cut).Sum(), sizes.Sum()) ? cut : count;
        }

        public static bool KeepsContext(int shortenedSize, int initialSize) => shortenedSize >= initialSize * PreferredMinShare;

        public static int FindPreferredCut(IReadOnlyList<Paragraph> paragraphs, int start, int count, ISet<int> completedItems = null)
        {
            if (count < 2 || start + count >= paragraphs.Count) return 0;

            var lastEnd = paragraphs[start].EndTime.TotalMilliseconds;
            var speaker = GetSpeaker(paragraphs[start], out _);
            var cut = 0;
            for (var offset = 1; offset <= count; offset++)
            {
                var next = paragraphs[start + offset];
                var nextSpeaker = GetSpeaker(next, out var startsDialogue);
                if (next.StartTime.TotalMilliseconds - lastEnd > PreferredPauseMs || startsDialogue || nextSpeaker != null && nextSpeaker != speaker)
                {
                    // Keep the original count if it already ends at a natural boundary.
                    if (offset == count) return 0;
                    if (completedItems == null || completedItems.Contains(offset)) cut = offset;
                }

                lastEnd = Math.Max(lastEnd, next.EndTime.TotalMilliseconds);
                if (nextSpeaker != null || startsDialogue) speaker = nextSpeaker;
            }

            return cut;
        }

        private static string GetSpeaker(Paragraph paragraph, out bool startsDialogue) =>
            SpeakerLabelPrefix.SpeakerNumber(HtmlUtil.RemoveHtmlTags(paragraph.Text, true).TrimStart(), out startsDialogue);
    }
}
