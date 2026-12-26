using System.Collections.Generic;
using Nikse.SubtitleEdit.Forms.Ocr;

namespace Nikse.SubtitleEdit.Logic.Ocr
{
    public static class MatchesToItalicStringConverter
    {
        public static string GetStringWithItalicTags(List<VobSubOcr.CompareMatch> matches, string language = null) =>
            ItalicTextMerger.MergeWithItalicTags(matches, ItalicTextMerger.Abbreviations(language));
    }
}
