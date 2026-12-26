using Nikse.SubtitleEdit.Core.Common;
using System;
using System.IO;

namespace Nikse.SubtitleEdit.Logic.Ocr
{
    public enum ForcedCuesMode
    {
        All,
        Only,
        Both,
    }

    public static class ForcedCuesOutput
    {
        public static Subtitle CreateForcedSubtitle(Subtitle source)
        {
            if (!source.Paragraphs.Exists(cue => cue.Forced))
            {
                return null;
            }

            var result = new Subtitle(source);
            result.Paragraphs.RemoveAll(cue => !cue.Forced);
            result.Renumber();
            return result;
        }

        public static string AddFileSuffix(string fileName, bool appendEvenIfPresent = false)
        {
            var extension = Path.GetExtension(fileName);
            var stem = fileName.Substring(0, fileName.Length - extension.Length);
            return !appendEvenIfPresent && stem.EndsWith(".forced", StringComparison.OrdinalIgnoreCase) ? fileName : stem + ".forced" + extension;
        }
    }
}
