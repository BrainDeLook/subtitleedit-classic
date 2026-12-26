using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class Main
    {
        private bool ConfirmClassicFormatLimitsBeforeSave(Subtitle subtitle, SubtitleFormat format, List<string> autoSaveWarnings)
        {
            if (format == null) return true;
            var warning = ClassicFormatSaveValidation.TimeCodeError(subtitle, format);
            var limits = SubtitleFormatLimits.ForFormat(format);
            var rows = limits?.GetViolatingParagraphNumbers(subtitle);
            if (rows?.Count > 0 && string.IsNullOrEmpty(warning))
                warning = string.Format(ClassicLocalization.Text("Формат {0} изменит или обрежет текст в репликах: {1}.", "The {0} format will rewrap or truncate text in cues: {1}."), format.FriendlyName, string.Join(", ", rows.Take(30)) + (rows.Count > 30 ? "…" : ""));
            if (string.IsNullOrEmpty(warning)) return true;
            if (autoSaveWarnings != null)
            {
                autoSaveWarnings.Add(ClassicLocalization.Text("Автосохранение приостановлено. ", "Auto-save paused. ") + warning);
                return false;
            }

            return MessageBox.Show(this, warning + Environment.NewLine + Environment.NewLine +
                ClassicLocalization.Text("Всё равно сохранить в этом формате?", "Save in this format anyway?"), Title,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }
}
