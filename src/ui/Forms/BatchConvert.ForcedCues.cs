using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using Nikse.SubtitleEdit.Logic.Ocr;
using System;
using System.IO;
using System.Linq;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BatchConvert
    {
        private static bool IsClassicOcrTextTarget(string format) =>
            format != BluRaySubtitle && format != VobSubSubtitle && format != DostImageSubtitle &&
            format != BdnXmlSubtitle && format != FcpImageSubtitle &&
            format != LanguageSettings.Current.VobSubOcr.ImagesWithTimeCodesInFileName.Trim('.');

        private bool SaveClassicForcedCuesOutputs(ThreadDoWorkParameter parameter, Func<Subtitle, bool, bool> save)
        {
            var mode = parameter.ForcedCues;
            if (mode == ForcedCuesMode.All)
            {
                return save(parameter.Subtitle, false);
            }

            _cancellationTokenSource.Token.ThrowIfCancellationRequested();
            var forced = ForcedCuesOutput.CreateForcedSubtitle(parameter.Subtitle);
            if (mode == ForcedCuesMode.Both && !save(parameter.Subtitle, false))
            {
                return false;
            }

            if (forced == null)
            {
                return mode == ForcedCuesMode.Both;
            }

            _cancellationTokenSource.Token.ThrowIfCancellationRequested();
            return save(forced, true);
        }

        private string ClassicForcedTargetName(ThreadDoWorkParameter parameter, string trackSuffix)
        {
            var name = parameter.TargetFileName;
            if (string.IsNullOrEmpty(name))
            {
                var extension = parameter.ToFormat == LanguageSettings.Current.ExportCustomText.Title
                    ? ExportCustomText.GetFileExtension(_customTextTemplate)
                    : parameter.Format.Extension;
                name = Path.GetFileNameWithoutExtension(parameter.FileName) + trackSuffix + extension;
            }

            return ForcedCuesOutput.AddFileSuffix(name, parameter.ForcedCues == ForcedCuesMode.Both);
        }

        private static string ClassicForcedCuesStatus(ThreadDoWorkParameter parameter)
        {
            if (parameter.ForcedCues == ForcedCuesMode.All)
            {
                return null;
            }

            var count = parameter.Subtitle.Paragraphs.Count(cue => cue.Forced);
            if (count == 0)
            {
                return parameter.ForcedCues == ForcedCuesMode.Only
                    ? ClassicAssistedText.L("Форсированных реплик нет", "No embedded forced cues detected")
                    : ClassicAssistedText.L("Сохранено. Форсированных реплик нет", "Converted. No embedded forced cues detected");
            }

            return string.Format(ClassicAssistedText.L("Сохранено. Форсированных: {0} из {1}", "Converted. Forced cues: {0} of {1}"),
                count, parameter.Subtitle.Paragraphs.Count);
        }
    }
}
