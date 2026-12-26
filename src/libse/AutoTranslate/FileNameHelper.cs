using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using System;
using System.IO;

namespace Nikse.SubtitleEdit.Core.AutoTranslate
{
    public static class FileNameHelper
    {
        public static string GetFileNameWithTargetLanguage(string oldFileName, string videoFileName, Subtitle oldSubtitle, SubtitleFormat subtitleFormat, string sourceIsoCode, string targetIsoCode)
        {
            if (string.IsNullOrEmpty(targetIsoCode))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(oldFileName))
            {
                var parsed = SubtitleFileNameLanguage.Parse(Path.GetFileNameWithoutExtension(oldFileName), includeEnglishNames: true);
                return parsed.ForTranslation(targetIsoCode) + subtitleFormat.Extension;
            }

            if (!string.IsNullOrEmpty(videoFileName))
            {
                return Path.GetFileNameWithoutExtension(videoFileName) + "." + targetIsoCode + subtitleFormat.Extension;
            }

            return null;
        }
    }
}
